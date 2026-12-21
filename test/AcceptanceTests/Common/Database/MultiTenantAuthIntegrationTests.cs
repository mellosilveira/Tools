using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.ResiliencePipelines;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database;
using MelloSilveiraTools.Database.Migrator;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.RelationalDatabase.Repositories;
using MelloSilveiraTools.Database.RelationalDatabase.Settings;
using MelloSilveiraTools.Database.RelationalDatabase.Sql.Provider;
using MelloSilveiraTools.Database.ResiliencePipelines;
using Microsoft.Extensions.Logging;
using Moq;
using Npgsql;
using Polly;
using Testcontainers.PostgreSql;

namespace AcceptanceTests.Database;

/// <summary>
/// PostgreSQL integration tests validating migration <c>0004_add_external_auth_and_tenancy.sql</c>,
/// <c>create_company_with_admin</c>, multi-tenant Row-Level Security isolation, and
/// <c>find_user_id_by_external_login</c> under <c>FORCE RLS</c>.
/// </summary>
public sealed class MultiTenantAuthIntegrationTests
{
    private const string FallbackLocalConnectionString = "Host=localhost;Port=5432;Database=tools_db;Username=postgres;Password=postgres;";

    /// <summary>
    /// Verifies migration 0004, atomic tenant provisioning via <c>create_company_with_admin</c>,
    /// cross-tenant RLS isolation, client-portal restriction, and anonymous
    /// <c>find_user_id_by_external_login</c> resolution using the non-superuser <c>tools_app</c> role.
    /// </summary>
    [PostgresIntegrationTests.PostgresIntegrationFact]
    public async Task Migration0004_CreateCompanyWithAdmin_MultiTenantIsolation_And_ExternalLoginLookup()
    {
        PostgreSqlContainer? container = null;
        string? adminConnectionString = null;

        try
        {
            try
            {
                container = new PostgreSqlBuilder("postgres:17-alpine")
                    .WithDatabase("tools_db")
                    .WithUsername("postgres")
                    .WithPassword("postgres")
                    .Build();

                await container.StartAsync();
                adminConnectionString = container.GetConnectionString();
            }
            catch
            {
                container = null;
            }

            if (string.IsNullOrWhiteSpace(adminConnectionString))
            {
                string? envConn = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING")
                    ?? Environment.GetEnvironmentVariable("CONNECTION_STRING");
                string candidate = !string.IsNullOrWhiteSpace(envConn) ? envConn : FallbackLocalConnectionString;

                await using NpgsqlConnection testConn = new(candidate);
                await testConn.OpenAsync();
                adminConnectionString = candidate;
            }

            ILogger migratorLogger = Mock.Of<ILogger>();
            MigratorOptions migratorOptions = new(adminConnectionString, MigrationContext.All, 60);
            Result migrationResult = MigratorEngine.UpgradeDatabase(migratorLogger, migratorOptions);
            Assert.True(migrationResult.Success, $"Migration failed: {migrationResult.JoinedMessages}");

            NpgsqlConnectionStringBuilder appConnBuilder = new(adminConnectionString)
            {
                Username = "tools_app",
                Password = "tools_app_pass",
                MaxPoolSize = 1
            };

            ISqlProvider sqlProvider = new PostgresSqlProvider();
            DatabaseSettings databaseSettings = new()
            {
                ConnectionString = appConnBuilder.ConnectionString,
                UnitOperationTimeoutInMilliseconds = 30_000,
                BulkOperationTimeoutInMilliseconds = 60_000
            };
            ResiliencePipelineSettings resilienceSettings = new()
            {
                BackoffType = DelayBackoffType.Constant,
                DelayInMilliseconds = 100,
                MaxRetryAttempts = 3,
                UseJitter = false
            };
            PostgresResiliencePipeline resiliencePipeline = new(Mock.Of<ILogger<PostgresResiliencePipeline>>(), resilienceSettings);
            CurrentUserProvider currentUserProvider = new();
            await using NpgsqlDataSource dataSource = DatabaseDependencyInjection.CreateDataSource(databaseSettings);
            PostgresRepository repository = new(sqlProvider, currentUserProvider, dataSource, resiliencePipeline, databaseSettings);

            string suffix = Guid.NewGuid().ToString("N")[..8];
            long userAId = await repository.InsertAsync(new UserEntity { Username = $"tA_{suffix}", PasswordHash = null, Email = $"ta_{suffix}@test.local", IsActive = true, IsSuperuser = false, Status = UserStatuses.Active });
            long userBId = await repository.InsertAsync(new UserEntity { Username = $"tB_{suffix}", PasswordHash = null, Email = $"tb_{suffix}@test.local", IsActive = true, IsSuperuser = false, Status = UserStatuses.Active });
            long clientUserId = await repository.InsertAsync(new UserEntity { Username = $"cli_{suffix}", PasswordHash = null, Email = $"cli_{suffix}@test.local", IsActive = true, IsSuperuser = false, Status = UserStatuses.Active });

            // 1. Anonymous create_company_with_admin must fail with insufficient_privilege (42501).
            await Assert.ThrowsAsync<PostgresException>(() => CallCreateCompanyWithAdminAsync(dataSource, userId: null, $"Anon_{suffix}"));

            // 2. User A and User B create isolated tenants atomically.
            long companyAId = await CallCreateCompanyWithAdminAsync(dataSource, userAId, $"FirmA_{suffix}");
            long companyBId = await CallCreateCompanyWithAdminAsync(dataSource, userBId, $"FirmB_{suffix}");
            Assert.True(companyAId > 0L);
            Assert.True(companyBId > 0L);
            Assert.NotEqual(companyAId, companyBId);

            // 3. Company A admin sees Company A + audit log + own admin membership, and CANNOT see Company B.
            using (currentUserProvider.BeginScope(userAId, isSuperuser: false, companyId: companyAId, companyRole: MembershipRoles.Admin))
            {
                Assert.NotNull(await repository.GetAsync<CompanyEntity>(companyAId));
                Assert.Null(await repository.GetAsync<CompanyEntity>(companyBId));

                long companyAMembers = await repository.CountAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                    new CompanyMembershipFilter { CompanyId = companyAId });
                long companyBMembers = await repository.CountAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                    new CompanyMembershipFilter { CompanyId = companyBId });
                Assert.Equal(1L, companyAMembers);
                Assert.Equal(0L, companyBMembers);

                long companyAAudits = await repository.CountAsync<AuditLogEntity, AuditLogFilter>(
                    new AuditLogFilter { CompanyId = companyAId });
                long companyBAudits = await repository.CountAsync<AuditLogEntity, AuditLogFilter>(
                    new AuditLogFilter { CompanyId = companyBId });
                Assert.True(companyAAudits >= 1L);
                Assert.Equal(0L, companyBAudits);

                // Add client-portal member to Company A.
                await repository.InsertAsync(new CompanyMembershipEntity
                {
                    CompanyId = companyAId,
                    UserId = clientUserId,
                    Role = MembershipRoles.Cliente,
                    AccessLevel = "portal",
                    Status = MembershipStatuses.Active,
                    IsActive = true
                });
            }

            // 4. Client portal user can only see their own membership row inside Company A (not admin's row).
            using (currentUserProvider.BeginScope(clientUserId, isSuperuser: false, companyId: companyAId, companyRole: MembershipRoles.Cliente))
            {
                long visibleMembers = await repository.CountAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                    new CompanyMembershipFilter { CompanyId = companyAId });
                Assert.Equal(1L, visibleMembers);
            }

            // 5. External login insertion under userA scope + SECURITY DEFINER lookup when anonymous (FORCE RLS).
            string subjectId = $"google-sub-{suffix}";
            using (currentUserProvider.BeginScope(userAId))
            {
                await repository.InsertAsync(new UserExternalLoginEntity
                {
                    UserId = userAId,
                    Provider = ExternalAuthProviders.Google,
                    ProviderSubjectId = subjectId,
                    ProviderEmail = $"ta_{suffix}@test.local"
                });
            }

            await using (NpgsqlConnection conn = await dataSource.OpenConnectionAsync())
            {
                await using NpgsqlCommand foundCmd = new("SELECT public.find_user_id_by_external_login(@Provider, @SubjectId);", conn);
                foundCmd.Parameters.AddWithValue("Provider", ExternalAuthProviders.Google);
                foundCmd.Parameters.AddWithValue("SubjectId", subjectId);
                object? found = await foundCmd.ExecuteScalarAsync();
                Assert.Equal(userAId, found);

                await using NpgsqlCommand missingCmd = new("SELECT public.find_user_id_by_external_login(@Provider, @SubjectId);", conn);
                missingCmd.Parameters.AddWithValue("Provider", ExternalAuthProviders.Google);
                missingCmd.Parameters.AddWithValue("SubjectId", "does-not-exist");
                object? missing = await missingCmd.ExecuteScalarAsync();
                Assert.True(missing is null or DBNull);
            }
        }
        finally
        {
            if (container is not null)
                await container.DisposeAsync();
        }
    }

    private static async Task<long> CallCreateCompanyWithAdminAsync(NpgsqlDataSource dataSource, long? userId, string companyName)
    {
        await using NpgsqlConnection conn = await dataSource.OpenConnectionAsync();
        await using NpgsqlBatch batch = conn.CreateBatch();

        NpgsqlBatchCommand setCtx = new("SELECT set_config('app.current_user_id', @UserId, true), set_config('app.current_company_id', '', true);");
        setCtx.Parameters.AddWithValue("UserId", userId.HasValue ? userId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty);
        batch.BatchCommands.Add(setCtx);

        NpgsqlBatchCommand createCmd = new("SELECT public.create_company_with_admin(@Name, NULL, 'escritorio_advocacia', NULL, NULL, NULL, NULL, NULL, NULL, NULL, 'standard', FALSE, '127.0.0.1');");
        createCmd.Parameters.AddWithValue("Name", companyName);
        batch.BatchCommands.Add(createCmd);

        await using NpgsqlDataReader reader = await batch.ExecuteReaderAsync();
        Assert.True(await reader.NextResultAsync());
        Assert.True(await reader.ReadAsync());
        return reader.GetInt64(0);
    }
}
