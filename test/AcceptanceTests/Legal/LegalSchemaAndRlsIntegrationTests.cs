using AcceptanceTests.Database;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.ResiliencePipelines;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database;
using MelloSilveiraTools.Database.Migrator;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Repositories;
using MelloSilveiraTools.Database.RelationalDatabase.Settings;
using MelloSilveiraTools.Database.RelationalDatabase.Sql.Provider;
using MelloSilveiraTools.Database.ResiliencePipelines;
using MelloSilveiraTools.Legal.Entities;
using MelloSilveiraTools.Legal.Filters;
using MelloSilveiraTools.Legal.Finance.Entities;
using MelloSilveiraTools.Legal.Finance.Filters;
using MelloSilveiraTools.Legal.Training.Entities;
using MelloSilveiraTools.Legal.Training.Filters;
using Microsoft.Extensions.Logging;
using Moq;
using Npgsql;
using Polly;
using Testcontainers.PostgreSql;

namespace AcceptanceTests.Legal;

/// <summary>
/// PostgreSQL integration tests validating <see cref="MigrationContext.Legal"/> schema creation,
/// soft deletion, and strict <c>ClientPortal</c> (<c>cliente</c> role) Row-Level Security isolation.
/// </summary>
public sealed class LegalSchemaAndRlsIntegrationTests
{
    private const string FallbackLocalConnectionString = "Host=localhost;Port=5432;Database=tools_db;Username=postgres;Password=postgres;";

    private static readonly string[] ExpectedLegalTables =
    [
        "clients", "legal_cases", "legal_leads", "case_movements", "case_tasks", "case_comments",
        "legal_deadlines", "court_holidays", "monitored_oabs", "official_publications",
        "document_templates", "documents", "contract_documents", "document_comments", "document_requests",
        "fee_agreements", "financial_transactions", "time_entries", "user_access_levels", "ai_provider_configs", "integration_settings",
        "exam_contests", "questions", "question_options", "question_answers", "study_trails", "user_progress"
    ];

    private static readonly string[] ExpectedCommonTables =
    [
        "users", "companies", "company_memberships"
    ];

    [PostgresIntegrationTests.PostgresIntegrationFact]
    public async Task MigrationLegal_CreatesAllTables_SupportsSoftDelete_AndEnforcesClientPortalRlsIsolation()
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

            // 1. Run MigrationContext.Legal via MigratorEngine
            Result migrationResult = MigratorEngine.UpgradeDatabase(
                Mock.Of<ILogger>(),
                new MigratorOptions(adminConnectionString, MigrationContext.Legal, 60));
            Assert.True(migrationResult.Success, $"Legal migration failed: {migrationResult.JoinedMessages}");

            // 2. Verify all 27 Legal + 3 core Common tables exist
            await using (NpgsqlConnection adminConn = new(adminConnectionString))
            {
                await adminConn.OpenAsync();
                await using NpgsqlCommand tableCmd = new(
                    "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE';",
                    adminConn);
                HashSet<string> existingTables = new(StringComparer.Ordinal);
                await using NpgsqlDataReader reader = await tableCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                    existingTables.Add(reader.GetString(0));

                foreach (string expected in ExpectedLegalTables.Concat(ExpectedCommonTables))
                    Assert.Contains(expected, existingTables);
            }

            // 3. Connect as non-superuser tools_app role to enforce FORCE RLS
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
            long adminAId = await repository.InsertAsync(new UserEntity { Username = $"admA_{suffix}", PasswordHash = null, Email = $"adma_{suffix}@test.local", IsActive = true, IsSuperuser = false, Status = UserStatuses.Active });
            long clientUser1Id = await repository.InsertAsync(new UserEntity { Username = $"cli1_{suffix}", PasswordHash = null, Email = $"cli1_{suffix}@test.local", IsActive = true, IsSuperuser = false, Status = UserStatuses.Active });
            long clientUser2Id = await repository.InsertAsync(new UserEntity { Username = $"cli2_{suffix}", PasswordHash = null, Email = $"cli2_{suffix}@test.local", IsActive = true, IsSuperuser = false, Status = UserStatuses.Active });

            long companyAId = await CallCreateCompanyWithAdminAsync(dataSource, adminAId, $"LegalFirmA_{suffix}");

            long client1Id;
            long client2Id;
            long case1VisibleId;
            long case1HiddenId;
            long case2VisibleId;
            long deletedTxId;

            using (currentUserProvider.BeginScope(adminAId, isSuperuser: false, companyId: companyAId, companyRole: MembershipRoles.Admin))
            {
                await repository.InsertAsync(new CompanyMembershipEntity { CompanyId = companyAId, UserId = clientUser1Id, Role = MembershipRoles.Cliente, AccessLevel = "portal", Status = MembershipStatuses.Active, IsActive = true });
                await repository.InsertAsync(new CompanyMembershipEntity { CompanyId = companyAId, UserId = clientUser2Id, Role = MembershipRoles.Cliente, AccessLevel = "portal", Status = MembershipStatuses.Active, IsActive = true });

                client1Id = await repository.InsertAsync(new ClientEntity { CompanyId = companyAId, PortalUserId = clientUser1Id, Name = $"Client1_{suffix}" });
                client2Id = await repository.InsertAsync(new ClientEntity { CompanyId = companyAId, PortalUserId = clientUser2Id, Name = $"Client2_{suffix}" });

                case1VisibleId = await repository.InsertAsync(new LegalCaseEntity { CompanyId = companyAId, ClientId = client1Id, Title = "Case 1 Visible", VisibleInPortal = true });
                case1HiddenId = await repository.InsertAsync(new LegalCaseEntity { CompanyId = companyAId, ClientId = client1Id, Title = "Case 1 Hidden", VisibleInPortal = false });
                case2VisibleId = await repository.InsertAsync(new LegalCaseEntity { CompanyId = companyAId, ClientId = client2Id, Title = "Case 2 Visible", VisibleInPortal = true });

                await repository.InsertAsync(new CaseMovementEntity { CompanyId = companyAId, CaseId = case1VisibleId, MovementName = "Mov 1 Visible", MovementDate = DateTimeOffset.UtcNow, VisibleInPortal = true });
                await repository.InsertAsync(new CaseMovementEntity { CompanyId = companyAId, CaseId = case1VisibleId, MovementName = "Mov 1 Internal", MovementDate = DateTimeOffset.UtcNow, VisibleInPortal = false });
                await repository.InsertAsync(new CaseMovementEntity { CompanyId = companyAId, CaseId = case2VisibleId, MovementName = "Mov 2 Visible", MovementDate = DateTimeOffset.UtcNow, VisibleInPortal = true });

                await repository.InsertAsync(new DocumentEntity { CompanyId = companyAId, ClientId = client1Id, CaseId = case1VisibleId, Title = "Doc 1 Portal Public", Category = "contrato", Confidentiality = "público", VisibleInPortal = true });
                await repository.InsertAsync(new DocumentEntity { CompanyId = companyAId, ClientId = client1Id, CaseId = case1VisibleId, Title = "Doc 1 Confidential", Category = "parecer", Confidentiality = "confidencial", VisibleInPortal = true });
                await repository.InsertAsync(new DocumentEntity { CompanyId = companyAId, ClientId = client2Id, CaseId = case2VisibleId, Title = "Doc 2 Portal Public", Category = "contrato", Confidentiality = "público", VisibleInPortal = true });

                await repository.InsertAsync(new FinancialTransactionEntity { CompanyId = companyAId, ClientId = client1Id, CaseId = case1VisibleId, TransactionType = "receita_honorario", Description = "Fee 1", Amount = 1500.00m, DueDate = new DateOnly(2026, 12, 30) });
                await repository.InsertAsync(new FinancialTransactionEntity { CompanyId = companyAId, ClientId = client1Id, CaseId = case1VisibleId, TransactionType = "despesa_operacional", Description = "Internal Cost", Amount = 200.00m });
                await repository.InsertAsync(new FinancialTransactionEntity { CompanyId = companyAId, ClientId = client2Id, CaseId = case2VisibleId, TransactionType = "receita_honorario", Description = "Fee 2", Amount = 2500.00m });

                // Soft delete check
                FinancialTransactionEntity txToDelete = new()
                {
                    CompanyId = companyAId,
                    ClientId = client1Id,
                    CaseId = case1VisibleId,
                    TransactionType = "receita_honorario",
                    Description = "Deleted Fee 1",
                    Amount = 900.00m
                };
                deletedTxId = await repository.InsertAsync(txToDelete);
                FinancialTransactionEntity? loadedTx = await repository.GetAsync<FinancialTransactionEntity>(deletedTxId);
                Assert.NotNull(loadedTx);
                loadedTx.IsDeleted = true;
                loadedTx.DeletedAt = DateTimeOffset.UtcNow;
                Assert.True(await repository.TryUpdateAsync(loadedTx));

                long activeTxCount = await repository.CountAsync<FinancialTransactionEntity, FinancialTransactionFilter>(
                    new FinancialTransactionFilter { CompanyId = companyAId, ClientId = client1Id, IsDeleted = false });
                long deletedTxCount = await repository.CountAsync<FinancialTransactionEntity, FinancialTransactionFilter>(
                    new FinancialTransactionFilter { CompanyId = companyAId, ClientId = client1Id, IsDeleted = true });
                Assert.Equal(2L, activeTxCount);
                Assert.Equal(1L, deletedTxCount);

                // Blocked-for-portal records
                await repository.InsertAsync(new LegalLeadEntity { CompanyId = companyAId, Name = $"Lead_{suffix}" });
                await repository.InsertAsync(new TimeEntryEntity { CompanyId = companyAId, CaseId = case1VisibleId, ClientId = client1Id, UserId = adminAId, EntryDate = new DateOnly(2026, 12, 1), DurationMinutes = 60, Hours = 1.00m });
                await repository.InsertAsync(new QuestionEntity { CompanyId = companyAId, Subject = "Direito Civil", QuestionType = "objetiva", Statement = "Enunciado teste" });
            }

            // 4. ClientPortal RLS isolation checks as clientUser1 ('cliente' role)
            using (currentUserProvider.BeginScope(clientUser1Id, isSuperuser: false, companyId: companyAId, companyRole: MembershipRoles.Cliente))
            {
                long visibleClients = await repository.CountAsync<ClientEntity, ClientFilter>(new ClientFilter { CompanyId = companyAId });
                Assert.Equal(1L, visibleClients);
                Assert.NotNull(await repository.GetAsync<ClientEntity>(client1Id));
                Assert.Null(await repository.GetAsync<ClientEntity>(client2Id));

                long visibleCases = await repository.CountAsync<LegalCaseEntity, LegalCaseFilter>(new LegalCaseFilter { CompanyId = companyAId });
                Assert.Equal(1L, visibleCases);
                Assert.NotNull(await repository.GetAsync<LegalCaseEntity>(case1VisibleId));
                Assert.Null(await repository.GetAsync<LegalCaseEntity>(case1HiddenId));
                Assert.Null(await repository.GetAsync<LegalCaseEntity>(case2VisibleId));

                long visibleMovements = await repository.CountAsync<CaseMovementEntity, CaseMovementFilter>(new CaseMovementFilter { CompanyId = companyAId });
                Assert.Equal(1L, visibleMovements);

                long visibleDocs = await repository.CountAsync<DocumentEntity, DocumentFilter>(new DocumentFilter { CompanyId = companyAId });
                Assert.Equal(1L, visibleDocs);

                long visibleReceivables = await repository.CountAsync<FinancialTransactionEntity, FinancialTransactionFilter>(new FinancialTransactionFilter { CompanyId = companyAId });
                Assert.Equal(1L, visibleReceivables);
                Assert.Null(await repository.GetAsync<FinancialTransactionEntity>(deletedTxId));

                // Internal / training modules must return 0 rows for ClientPortal
                Assert.Equal(0L, await repository.CountAsync<LegalLeadEntity, LegalLeadFilter>(new LegalLeadFilter { CompanyId = companyAId }));
                Assert.Equal(0L, await repository.CountAsync<TimeEntryEntity, TimeEntryFilter>(new TimeEntryFilter { CompanyId = companyAId }));
                Assert.Equal(0L, await repository.CountAsync<QuestionEntity, QuestionFilter>(new QuestionFilter { CompanyId = companyAId }));
            }
        }
        finally
        {
            if (container is not null)
                await container.DisposeAsync();
        }
    }

    private static async Task<long> CallCreateCompanyWithAdminAsync(NpgsqlDataSource dataSource, long userId, string companyName)
    {
        await using NpgsqlConnection conn = await dataSource.OpenConnectionAsync();
        await using NpgsqlBatch batch = conn.CreateBatch();

        NpgsqlBatchCommand setCtx = new("SELECT set_config('app.current_user_id', @UserId, true), set_config('app.current_company_id', '', true);");
        setCtx.Parameters.AddWithValue("UserId", userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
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
