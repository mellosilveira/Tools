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
using MelloSilveiraTools.Legal.Finance.Constants;
using MelloSilveiraTools.Legal.Finance.Entities;
using MelloSilveiraTools.Legal.Finance.Filters;
using Microsoft.Extensions.Logging;
using Moq;
using Npgsql;
using Polly;
using Testcontainers.PostgreSql;

namespace AcceptanceTests.Legal;

/// <summary>
/// PostgreSQL integration tests validating Fase 6 migration <c>0006_create_banking_and_reconciliation.sql</c>,
/// all 5 banking tables, <c>enqueue_webhook_event</c> idempotency, and strict RLS blocking for <c>cliente</c>.
/// </summary>
public sealed class LegalBankingIntegrationTests
{
    private const string FallbackLocalConnectionString = "Host=localhost;Port=5432;Database=tools_db;Username=postgres;Password=postgres;";

    private static readonly string[] ExpectedBankingTables =
    [
        "bank_accounts",
        "bank_connections",
        "bank_transactions",
        "financial_reconciliations",
        "webhook_events"
    ];

    private static readonly string[] ExpectedChargeColumns =
    [
        "external_charge_id",
        "payment_provider",
        "payment_link_url",
        "pix_qr_code",
        "pix_copy_paste",
        "boleto_barcode",
        "boleto_url"
    ];

    [PostgresIntegrationTests.PostgresIntegrationFact]
    public async Task MigrationLegal0006_CreatesBankingTables_EnforcesWebhookIdempotency_AndBlocksClienteRoleViaRls()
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

            // 1. Run MigrationContext.Legal (includes 0006_create_banking_and_reconciliation.sql)
            Result migrationResult = MigratorEngine.UpgradeDatabase(
                Mock.Of<ILogger>(),
                new MigratorOptions(adminConnectionString, MigrationContext.Legal, 60));
            Assert.True(migrationResult.Success, $"Legal migration failed: {migrationResult.JoinedMessages}");

            // 2. Verify all 5 banking tables and financial_transactions charge metadata columns exist
            await using (NpgsqlConnection adminConn = new(adminConnectionString))
            {
                await adminConn.OpenAsync();
                await using (NpgsqlCommand tableCmd = new(
                    "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE';",
                    adminConn))
                {
                    HashSet<string> existingTables = new(StringComparer.Ordinal);
                    await using NpgsqlDataReader reader = await tableCmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                        existingTables.Add(reader.GetString(0));

                    foreach (string expectedTable in ExpectedBankingTables)
                        Assert.Contains(expectedTable, existingTables);
                }

                await using (NpgsqlCommand colCmd = new(
                    "SELECT column_name FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'financial_transactions';",
                    adminConn))
                {
                    HashSet<string> existingCols = new(StringComparer.Ordinal);
                    await using NpgsqlDataReader reader = await colCmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                        existingCols.Add(reader.GetString(0));

                    foreach (string expectedCol in ExpectedChargeColumns)
                        Assert.Contains(expectedCol, existingCols);
                }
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

            // 4. Verify enqueue_webhook_event SECURITY DEFINER idempotency
            string suffix = Guid.NewGuid().ToString("N")[..8];
            string eventExternalId = $"evt_{suffix}";
            DateTimeOffset receivedAt = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);

            (long firstId, bool firstInserted) = await CallEnqueueWebhookEventAsync(
                dataSource,
                "pagarme",
                eventExternalId,
                "charge.paid",
                "sha256=deadbeef",
                "{\"id\":\"evt\",\"type\":\"charge.paid\"}",
                receivedAt);

            (long secondId, bool secondInserted) = await CallEnqueueWebhookEventAsync(
                dataSource,
                "pagarme",
                eventExternalId,
                "charge.paid",
                "sha256=deadbeef",
                "{\"id\":\"evt\",\"type\":\"charge.paid\"}",
                receivedAt);

            (long thirdId, bool thirdInserted) = await CallEnqueueWebhookEventAsync(
                dataSource,
                "pagarme",
                $"evt_other_{suffix}",
                "charge.paid",
                "sha256=cafebabe",
                "{\"id\":\"evt2\",\"type\":\"charge.paid\"}",
                receivedAt);

            Assert.True(firstId > 0);
            Assert.True(firstInserted);
            Assert.Equal(firstId, secondId);
            Assert.False(secondInserted);
            Assert.True(thirdInserted);
            Assert.NotEqual(firstId, thirdId);

            // 5. Seed banking rows as tenant admin and verify RLS blocks 'cliente' role
            long adminId = await repository.InsertAsync(new UserEntity { Username = $"badm_{suffix}", PasswordHash = null, Email = $"badm_{suffix}@test.local", IsActive = true, IsSuperuser = false, Status = UserStatuses.Active });
            long clientUserId = await repository.InsertAsync(new UserEntity { Username = $"bcli_{suffix}", PasswordHash = null, Email = $"bcli_{suffix}@test.local", IsActive = true, IsSuperuser = false, Status = UserStatuses.Active });
            long companyId = await CallCreateCompanyWithAdminAsync(dataSource, adminId, $"BankFirm_{suffix}");

            long bankAccountId;
            long bankConnectionId;
            long bankTransactionId;
            long reconciliationId;
            long webhookEventId;

            using (currentUserProvider.BeginScope(adminId, isSuperuser: false, companyId: companyId, companyRole: MembershipRoles.Admin))
            {
                await repository.InsertAsync(new CompanyMembershipEntity { CompanyId = companyId, UserId = clientUserId, Role = MembershipRoles.Cliente, AccessLevel = "portal", Status = MembershipStatuses.Active, IsActive = true });
                long clientId = await repository.InsertAsync(new ClientEntity { CompanyId = companyId, PortalUserId = clientUserId, Name = $"BankClient_{suffix}" });
                long ftId = await repository.InsertAsync(new FinancialTransactionEntity { CompanyId = companyId, ClientId = clientId, TransactionType = "receita_honorario", Description = "Honorario Banco", Amount = 1500.00m, DueDate = new DateOnly(2026, 12, 30) });

                bankAccountId = await repository.InsertAsync(new BankAccountEntity
                {
                    CompanyId = companyId,
                    InstitutionName = "Stone",
                    Provider = BankProviders.Stone,
                    ExternalAccountId = $"stone_{suffix}",
                    AccountLabel = "Conta Principal",
                    CurrentBalance = 14850.75m
                });

                bankConnectionId = await repository.InsertAsync(new BankConnectionEntity
                {
                    CompanyId = companyId,
                    BankAccountId = bankAccountId,
                    Provider = BankProviders.Stone,
                    CredentialsEncrypted = "encrypted-payload-mock",
                    Status = BankConnectionStatuses.Active,
                    UpdatedAt = receivedAt
                });

                bankTransactionId = await repository.InsertAsync(new BankTransactionEntity
                {
                    CompanyId = companyId,
                    BankAccountId = bankAccountId,
                    ExternalTransactionId = $"fit_{suffix}",
                    OccurredAt = receivedAt,
                    Amount = 1500.00m,
                    Direction = BankTransactionDirections.Credit,
                    PaymentRail = PaymentRails.Pix,
                    ReconciliationStatus = ReconciliationStatuses.Pending
                });

                reconciliationId = await repository.InsertAsync(new FinancialReconciliationEntity
                {
                    CompanyId = companyId,
                    BankTransactionId = bankTransactionId,
                    FinancialTransactionId = ftId,
                    AllocatedAmount = 1500.00m,
                    AdjustmentAmount = 0m,
                    MatchType = ReconciliationMatchTypes.Manual,
                    ReconciledByUserId = adminId,
                    ReconciledAt = receivedAt
                });

                webhookEventId = await repository.InsertAsync(new WebhookEventEntity
                {
                    CompanyId = companyId,
                    Provider = "pagarme",
                    ExternalEventId = $"evt_tenant_{suffix}",
                    EventType = "charge.paid",
                    PayloadJson = "{\"id\":\"evt_tenant\",\"type\":\"charge.paid\"}",
                    Status = WebhookStatuses.Pending,
                    Attempts = 0,
                    ReceivedAt = receivedAt
                });
            }

            // Assert 'cliente' role sees 0 rows on all 5 banking tables and cannot insert
            using (currentUserProvider.BeginScope(clientUserId, isSuperuser: false, companyId: companyId, companyRole: MembershipRoles.Cliente))
            {
                Assert.Equal(0L, await repository.CountAsync<BankAccountEntity, BankAccountFilter>(new BankAccountFilter { CompanyId = companyId }));
                Assert.Null(await repository.GetAsync<BankAccountEntity>(bankAccountId));

                Assert.Equal(0L, await repository.CountAsync<BankConnectionEntity, BankConnectionFilter>(new BankConnectionFilter { CompanyId = companyId }));
                Assert.Null(await repository.GetAsync<BankConnectionEntity>(bankConnectionId));

                Assert.Equal(0L, await repository.CountAsync<BankTransactionEntity, BankTransactionFilter>(new BankTransactionFilter { CompanyId = companyId }));
                Assert.Null(await repository.GetAsync<BankTransactionEntity>(bankTransactionId));

                Assert.Equal(0L, await repository.CountAsync<FinancialReconciliationEntity, FinancialReconciliationFilter>(new FinancialReconciliationFilter { CompanyId = companyId }));
                Assert.Null(await repository.GetAsync<FinancialReconciliationEntity>(reconciliationId));

                Assert.Equal(0L, await repository.CountAsync<WebhookEventEntity, WebhookEventFilter>(new WebhookEventFilter { CompanyId = companyId }));
                Assert.Null(await repository.GetAsync<WebhookEventEntity>(webhookEventId));

                await Assert.ThrowsAsync<PostgresException>(async () =>
                    await repository.InsertAsync(new BankAccountEntity
                    {
                        CompanyId = companyId,
                        InstitutionName = "Unauthorized",
                        Provider = BankProviders.Manual,
                        AccountLabel = "Blocked"
                    }));
            }
        }
        finally
        {
            if (container is not null)
                await container.DisposeAsync();
        }
    }

    private static async Task<(long EventId, bool Inserted)> CallEnqueueWebhookEventAsync(
        NpgsqlDataSource dataSource,
        string provider,
        string externalEventId,
        string eventType,
        string signatureHeader,
        string payloadJson,
        DateTimeOffset receivedAt)
    {
        await using NpgsqlConnection conn = await dataSource.OpenConnectionAsync();
        await using NpgsqlCommand cmd = new(
            "SELECT event_id, inserted FROM public.enqueue_webhook_event(@Provider, @ExternalEventId, @EventType, @SignatureHeader, @PayloadJson, @ReceivedAt);",
            conn);
        cmd.Parameters.AddWithValue("Provider", provider);
        cmd.Parameters.AddWithValue("ExternalEventId", externalEventId);
        cmd.Parameters.AddWithValue("EventType", eventType);
        cmd.Parameters.AddWithValue("SignatureHeader", signatureHeader);
        cmd.Parameters.AddWithValue("PayloadJson", payloadJson);
        cmd.Parameters.AddWithValue("ReceivedAt", receivedAt);

        await using NpgsqlDataReader reader = await cmd.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return (reader.GetInt64(0), reader.GetBoolean(1));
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
