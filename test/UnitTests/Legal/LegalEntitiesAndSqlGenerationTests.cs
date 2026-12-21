using MelloSilveiraTools;
using MelloSilveiraTools.Core.ResiliencePipelines;
using MelloSilveiraTools.Database.ExtensionMethods;
using MelloSilveiraTools.Database.Migrator;
using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Sql.Provider;
using MelloSilveiraTools.Legal;
using MelloSilveiraTools.Legal.Entities;
using MelloSilveiraTools.Legal.Filters;
using MelloSilveiraTools.Legal.Finance.Entities;
using MelloSilveiraTools.Legal.Finance.Filters;
using MelloSilveiraTools.Legal.Integrations;
using MelloSilveiraTools.Legal.Training.Entities;
using MelloSilveiraTools.Legal.Training.Filters;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;
using Polly;
using System.Reflection;

namespace UnitTests.Legal;

public sealed class LegalEntitiesAndSqlGenerationTests
{
    private readonly ISqlProvider _provider = new PostgresSqlProvider();

    public static TheoryData<Type, string, bool, bool> AllLegalEntities => new()
    {
        // Core / CRM (10)
        { typeof(ClientEntity), "clients", true, true },
        { typeof(LegalCaseEntity), "legal_cases", true, true },
        { typeof(LegalLeadEntity), "legal_leads", true, false },
        { typeof(CaseMovementEntity), "case_movements", true, false },
        { typeof(CaseTaskEntity), "case_tasks", true, false },
        { typeof(CaseCommentEntity), "case_comments", true, false },
        { typeof(LegalDeadlineEntity), "legal_deadlines", true, false },
        { typeof(CourtHolidayEntity), "court_holidays", false, false },
        { typeof(MonitoredOabEntity), "monitored_oabs", true, false },
        { typeof(OfficialPublicationEntity), "official_publications", true, false },
        // Documents & Contracts (5)
        { typeof(DocumentTemplateEntity), "document_templates", true, false },
        { typeof(DocumentEntity), "documents", true, true },
        { typeof(ContractDocumentEntity), "contract_documents", true, true },
        { typeof(DocumentCommentEntity), "document_comments", true, false },
        { typeof(DocumentRequestEntity), "document_requests", true, false },
        // Finance & Settings (6) + Banking & Reconciliation (5)
        { typeof(FeeAgreementEntity), "fee_agreements", true, true },
        { typeof(FinancialTransactionEntity), "financial_transactions", true, true },
        { typeof(TimeEntryEntity), "time_entries", true, true },
        { typeof(UserAccessLevelEntity), "user_access_levels", true, false },
        { typeof(AiProviderConfigEntity), "ai_provider_configs", true, false },
        { typeof(IntegrationSettingEntity), "integration_settings", true, false },
        { typeof(BankAccountEntity), "bank_accounts", true, true },
        { typeof(BankConnectionEntity), "bank_connections", true, false },
        { typeof(BankTransactionEntity), "bank_transactions", true, false },
        { typeof(FinancialReconciliationEntity), "financial_reconciliations", true, false },
        { typeof(WebhookEventEntity), "webhook_events", false, false },
        // Training (6)
        { typeof(ExamContestEntity), "exam_contests", false, false },
        { typeof(QuestionEntity), "questions", false, false },
        { typeof(QuestionOptionEntity), "question_options", false, false },
        { typeof(QuestionAnswerEntity), "question_answers", false, false },
        { typeof(StudyTrailEntity), "study_trails", false, false },
        { typeof(UserProgressEntity), "user_progress", true, false }
    };

    [Fact]
    public void LegalAssembly_ContainsExactly32TableEntities()
    {
        Assembly legalAssembly = typeof(ClientEntity).Assembly;
        Type[] entityTypes = [.. legalAssembly.GetTypes().Where(t => t.IsClass && !t.IsAbstract && t.GetCustomAttribute<TableAttribute>() is not null)];

        Assert.Equal(32, entityTypes.Length);
        Assert.Equal(32, AllLegalEntities.Count());
    }

    [Theory]
    [MemberData(nameof(AllLegalEntities))]
    public void AllLegalEntities_GenerateValidPostgresSqlAndCacheInstances(
        Type entityType,
        string expectedTableName,
        bool isCompanyScoped,
        bool isSoftDeletable)
    {
        TableAttribute? tableAttr = entityType.GetCustomAttribute<TableAttribute>();
        Assert.NotNull(tableAttr);
        Assert.Equal(expectedTableName, tableAttr.Name);
        Assert.Equal(isCompanyScoped, typeof(CompanyScopedEntityBase).IsAssignableFrom(entityType));
        Assert.Equal(isSoftDeletable, typeof(SoftDeletableCompanyScopedEntityBase).IsAssignableFrom(entityType));

        string insertSql = InvokeGenericSqlMethod(nameof(ISqlProvider.GetInsertSql), entityType);
        string insertSqlCached = InvokeGenericSqlMethod(nameof(ISqlProvider.GetInsertSql), entityType);
        string selectSql = InvokeGenericSqlMethod(nameof(ISqlProvider.GetSelectSql), entityType);
        string selectSqlCached = InvokeGenericSqlMethod(nameof(ISqlProvider.GetSelectSql), entityType);
        string updateSql = InvokeGenericSqlMethod(nameof(ISqlProvider.GetUpdateSql), entityType);
        string updateByPkSql = InvokeGenericSqlMethod(nameof(ISqlProvider.GetUpdateByPrimaryKeySql), entityType);
        string deleteSql = InvokeGenericSqlMethod(nameof(ISqlProvider.GetDeleteSql), entityType);
        string countSql = InvokeGenericSqlMethod(nameof(ISqlProvider.GetCountSql), entityType);

        Assert.Same(insertSql, insertSqlCached);
        Assert.Same(selectSql, selectSqlCached);

        Assert.StartsWith($"INSERT INTO {expectedTableName}\r\n", insertSql);
        Assert.EndsWith("RETURNING id;", insertSql);
        Assert.DoesNotContain("@Id", insertSql);
        Assert.DoesNotContain("@CreationTimestamp", insertSql);

        Assert.Contains($"FROM {expectedTableName} AS {tableAttr.Alias}", selectSql);
        Assert.Contains($"{tableAttr.Alias}.id AS \"Id\"", selectSql);
        Assert.Contains($"{tableAttr.Alias}.creation_timestamp AS \"CreationTimestamp\"", selectSql);
        Assert.Contains("#WHERE", selectSql);

        Assert.StartsWith($"UPDATE {expectedTableName}\r\nSET\r\n", updateSql);
        Assert.EndsWith("#WHERE", updateSql);
        Assert.EndsWith("WHERE id = @Id;", updateByPkSql);

        Assert.Contains($"FROM {expectedTableName}", deleteSql);
        Assert.StartsWith($"SELECT COUNT(1) FROM {expectedTableName} AS {tableAttr.Alias}\r\n#WHERE", countSql);

        if (isCompanyScoped)
        {
            Assert.Contains("company_id", insertSql);
            Assert.Contains("@CompanyId", insertSql);
            Assert.Contains("company_id = @CompanyId", updateSql);
            Assert.Contains($"{tableAttr.Alias}.company_id AS \"CompanyId\"", selectSql);
        }

        if (isSoftDeletable)
        {
            Assert.Contains("is_deleted", insertSql);
            Assert.Contains("@IsDeleted", insertSql);
            Assert.Contains("deleted_at", insertSql);
            Assert.Contains("@DeletedAt", insertSql);
            Assert.Contains("is_deleted = @IsDeleted", updateSql);
            Assert.Contains("deleted_at = @DeletedAt", updateSql);
            Assert.Contains($"{tableAttr.Alias}.is_deleted AS \"IsDeleted\"", selectSql);
            Assert.Contains($"{tableAttr.Alias}.deleted_at AS \"DeletedAt\"", selectSql);
        }
    }

    [Fact]
    public void RepresentativeLegalEntities_ExactInsertUpdateSelectSqlAndCache()
    {
        // Core/CRM: ClientEntity
        string expectedClientInsert =
            "INSERT INTO clients\r\n(\t\r\n\t" +
            "company_id, is_deleted, deleted_at, portal_user_id, person_type, name, trade_name, registration_status, document_number, email, phone, zip_code, street, address_number, neighborhood, city, state, status, responsible_user_id, notes\r\n)\r\n" +
            "VALUES\r\n(\r\n\t" +
            "@CompanyId, @IsDeleted, @DeletedAt, @PortalUserId, @PersonType, @Name, @TradeName, @RegistrationStatus, @DocumentNumber, @Email, @Phone, @ZipCode, @Street, @AddressNumber, @Neighborhood, @City, @State, @Status, @ResponsibleUserId, @Notes\r\n)\r\n" +
            "RETURNING id;";
        string actualClientInsert = _provider.GetInsertSql<ClientEntity>();
        Assert.Equal(expectedClientInsert, actualClientInsert);
        Assert.Same(actualClientInsert, _provider.GetInsertSql<ClientEntity>());

        // Core/CRM: LegalCaseEntity
        string expectedCaseInsert =
            "INSERT INTO legal_cases\r\n(\t\r\n\t" +
            "company_id, is_deleted, deleted_at, client_id, title, case_type, cnj_number, practice_area, court_or_organ, opposing_party, case_value, status, risk_level, provisioned_value, outcome_status, confidentiality_level, responsible_user_id, description, visible_in_portal, client_friendly_summary\r\n)\r\n" +
            "VALUES\r\n(\r\n\t" +
            "@CompanyId, @IsDeleted, @DeletedAt, @ClientId, @Title, @CaseType, @CnjNumber, @PracticeArea, @CourtOrOrgan, @OpposingParty, @CaseValue, @Status, @RiskLevel, @ProvisionedValue, @OutcomeStatus, @ConfidentialityLevel, @ResponsibleUserId, @Description, @VisibleInPortal, @ClientFriendlySummary\r\n)\r\n" +
            "RETURNING id;";
        string actualCaseInsert = _provider.GetInsertSql<LegalCaseEntity>();
        Assert.Equal(expectedCaseInsert, actualCaseInsert);
        Assert.Same(actualCaseInsert, _provider.GetInsertSql<LegalCaseEntity>());

        // Docs: DocumentEntity
        string expectedDocInsert =
            "INSERT INTO documents\r\n(\t\r\n\t" +
            "company_id, is_deleted, deleted_at, title, description, category, confidentiality, status, client_id, case_id, storage_entry_id, file_url, file_name, tags_json, expiry_date, responsible_user_id, created_by_user_id, visible_in_portal, uploaded_by_client\r\n)\r\n" +
            "VALUES\r\n(\r\n\t" +
            "@CompanyId, @IsDeleted, @DeletedAt, @Title, @Description, @Category, @Confidentiality, @Status, @ClientId, @CaseId, @StorageEntryId, @FileUrl, @FileName, @TagsJson, @ExpiryDate, @ResponsibleUserId, @CreatedByUserId, @VisibleInPortal, @UploadedByClient\r\n)\r\n" +
            "RETURNING id;";
        string actualDocInsert = _provider.GetInsertSql<DocumentEntity>();
        Assert.Equal(expectedDocInsert, actualDocInsert);
        Assert.Same(actualDocInsert, _provider.GetInsertSql<DocumentEntity>());

        // Finance: FinancialTransactionEntity
        string expectedFinInsert =
            "INSERT INTO financial_transactions\r\n(\t\r\n\t" +
            "company_id, is_deleted, deleted_at, client_id, case_id, fee_agreement_id, transaction_type, category, description, amount, due_date, paid_at, payment_method, status, is_reimbursable, receipt_document_id, receipt_storage_entry_id, created_by_user_id, external_charge_id, payment_provider, payment_link_url, pix_qr_code, pix_copy_paste, boleto_barcode, boleto_url\r\n)\r\n" +
            "VALUES\r\n(\r\n\t" +
            "@CompanyId, @IsDeleted, @DeletedAt, @ClientId, @CaseId, @FeeAgreementId, @TransactionType, @Category, @Description, @Amount, @DueDate, @PaidAt, @PaymentMethod, @Status, @IsReimbursable, @ReceiptDocumentId, @ReceiptStorageEntryId, @CreatedByUserId, @ExternalChargeId, @PaymentProvider, @PaymentLinkUrl, @PixQrCode, @PixCopyPaste, @BoletoBarcode, @BoletoUrl\r\n)\r\n" +
            "RETURNING id;";
        string actualFinInsert = _provider.GetInsertSql<FinancialTransactionEntity>();
        Assert.Equal(expectedFinInsert, actualFinInsert);
        Assert.Same(actualFinInsert, _provider.GetInsertSql<FinancialTransactionEntity>());

        // Finance: TimeEntryEntity (UPDATE by PK check for soft-delete inheritance)
        string expectedTimeUpdatePk =
            "UPDATE time_entries\r\nSET\r\n\t" +
            "creation_timestamp = @CreationTimestamp,\r\n\t" +
            "company_id = @CompanyId,\r\n\t" +
            "is_deleted = @IsDeleted,\r\n\t" +
            "deleted_at = @DeletedAt,\r\n\t" +
            "case_id = @CaseId,\r\n\t" +
            "client_id = @ClientId,\r\n\t" +
            "user_id = @UserId,\r\n\t" +
            "financial_transaction_id = @FinancialTransactionId,\r\n\t" +
            "entry_date = @EntryDate,\r\n\t" +
            "duration_minutes = @DurationMinutes,\r\n\t" +
            "hours = @Hours,\r\n\t" +
            "description = @Description,\r\n\t" +
            "is_billable = @IsBillable,\r\n\t" +
            "hourly_rate = @HourlyRate,\r\n\t" +
            "calculated_amount = @CalculatedAmount,\r\n\t" +
            "billing_status = @BillingStatus\r\n" +
            "WHERE id = @Id;";
        string actualTimeUpdatePk = _provider.GetUpdateByPrimaryKeySql<TimeEntryEntity>();
        Assert.Equal(expectedTimeUpdatePk, actualTimeUpdatePk);
        Assert.Same(actualTimeUpdatePk, _provider.GetUpdateByPrimaryKeySql<TimeEntryEntity>());

        // Training: QuestionEntity (SELECT exact check)
        string expectedQuestionSelect =
            "SELECT\r\n\t" +
            "questions.id AS \"Id\"\r\n\t," +
            "questions.creation_timestamp AS \"CreationTimestamp\"\r\n\t," +
            "questions.company_id AS \"CompanyId\"\r\n\t," +
            "questions.exam_contest_id AS \"ExamContestId\"\r\n\t," +
            "questions.banca AS \"Banca\"\r\n\t," +
            "questions.year AS \"Year\"\r\n\t," +
            "questions.subject AS \"Subject\"\r\n\t," +
            "questions.topic AS \"Topic\"\r\n\t," +
            "questions.question_type AS \"QuestionType\"\r\n\t," +
            "questions.statement AS \"Statement\"\r\n\t," +
            "questions.difficulty AS \"Difficulty\"\r\n\t," +
            "questions.explanation AS \"Explanation\"\r\n\t," +
            "questions.is_active AS \"IsActive\"\r\n" +
            "FROM questions AS questions\r\n\r\n#WHERE\r\n#ORDERBY\r\n#OFFSET\r\n#LIMIT";
        string actualQuestionSelect = _provider.GetSelectSql<QuestionEntity>();
        Assert.Equal(expectedQuestionSelect, actualQuestionSelect);
        Assert.Same(actualQuestionSelect, _provider.GetSelectSql<QuestionEntity>());
    }

    [Fact]
    public void SoftDeletableCompanyScopedEntityBase_BuildParameters_IncludesInheritedColumnsWhenDeclaredOnly()
    {
        DateTimeOffset deletedAt = new(2026, 12, 1, 10, 30, 0, TimeSpan.Zero);
        TimeEntryEntity entity = new()
        {
            Id = 55L,
            CompanyId = 10L,
            IsDeleted = true,
            DeletedAt = deletedAt,
            CaseId = 20L,
            ClientId = null,
            UserId = 30L,
            EntryDate = new DateOnly(2026, 12, 1),
            DurationMinutes = 90,
            Hours = 1.50m,
            HourlyRate = 350.00m,
            CalculatedAmount = 525.00m,
            IsBillable = true
        };

        List<NpgsqlParameter> declaredParams = [.. entity.BuildParameters(useDeclaredProperties: true)];
        List<NpgsqlParameter> allParams = [.. entity.BuildParameters(useDeclaredProperties: false)];

        Assert.Equal(10L, declaredParams.Single(p => p.ParameterName == "CompanyId").Value);
        Assert.Equal(true, declaredParams.Single(p => p.ParameterName == "IsDeleted").Value);
        Assert.Equal(deletedAt, declaredParams.Single(p => p.ParameterName == "DeletedAt").Value);
        Assert.Equal(NpgsqlDbType.TimestampTz, declaredParams.Single(p => p.ParameterName == "DeletedAt").NpgsqlDbType);
        Assert.Equal(NpgsqlDbType.Date, declaredParams.Single(p => p.ParameterName == "EntryDate").NpgsqlDbType);
        Assert.Equal(NpgsqlDbType.Numeric, declaredParams.Single(p => p.ParameterName == "Hours").NpgsqlDbType);
        Assert.Equal(DBNull.Value, declaredParams.Single(p => p.ParameterName == "ClientId").Value);
        Assert.Equal(NpgsqlDbType.Bigint, declaredParams.Single(p => p.ParameterName == "ClientId").NpgsqlDbType);
        Assert.Equal(NpgsqlDbType.Boolean, declaredParams.Single(p => p.ParameterName == "IsBillable").NpgsqlDbType);
        Assert.DoesNotContain(declaredParams, p => p.ParameterName == "Id");
        Assert.Contains(allParams, p => p.ParameterName == "Id");
        Assert.Contains(allParams, p => p.ParameterName == "CreationTimestamp");
    }

    [Theory]
    [InlineData(typeof(DateOnly), NpgsqlDbType.Date)]
    [InlineData(typeof(DateOnly?), NpgsqlDbType.Date)]
    [InlineData(typeof(decimal), NpgsqlDbType.Numeric)]
    [InlineData(typeof(decimal?), NpgsqlDbType.Numeric)]
    [InlineData(typeof(long?), NpgsqlDbType.Bigint)]
    [InlineData(typeof(bool), NpgsqlDbType.Boolean)]
    [InlineData(typeof(bool?), NpgsqlDbType.Boolean)]
    public void TypeExtensions_MapsLegalColumnTypesAccurately(Type clrType, NpgsqlDbType expectedDbType)
    {
        NpgsqlDbType actual = clrType.GetDbTypeFromPropertyType();
        Assert.Equal(expectedDbType, actual);
    }

    [Fact]
    public void LegalFilters_ProduceExactWhereClausesAndTypedParameters()
    {
        // LegalCaseFilter
        LegalCaseFilter caseFilter = new()
        {
            CompanyId = 1L,
            ClientId = 2L,
            Title = "indenização",
            VisibleInPortal = true,
            IsDeleted = false
        };
        (string? caseWhere, List<NpgsqlParameter> caseParams) = caseFilter.BuildWhereClauseAndNpgsqlParameters();
        Assert.Equal(
            "WHERE lc.company_id = @CompanyId\r\n\tAND lc.client_id = @ClientId\r\n\tAND lc.title ILIKE @Title\r\n\tAND lc.visible_in_portal = @VisibleInPortal\r\n\tAND lc.is_deleted = @IsDeleted",
            caseWhere);
        Assert.Equal(5, caseParams.Count);
        Assert.Equal("%indenização%", caseParams.Single(p => p.ParameterName == "Title").Value);
        Assert.Equal(true, caseParams.Single(p => p.ParameterName == "VisibleInPortal").Value);
        Assert.Equal(false, caseParams.Single(p => p.ParameterName == "IsDeleted").Value);

        // FinancialTransactionFilter
        DateOnly dueDate = new(2026, 12, 31);
        FinancialTransactionFilter finFilter = new()
        {
            CompanyId = 1L,
            ClientId = 2L,
            TransactionType = "receita_honorario",
            DueDate = dueDate,
            IsReimbursable = false,
            IsDeleted = false
        };
        (string? finWhere, List<NpgsqlParameter> finParams) = finFilter.BuildWhereClauseAndNpgsqlParameters();
        Assert.Equal(
            "WHERE ft.company_id = @CompanyId\r\n\tAND ft.client_id = @ClientId\r\n\tAND ft.transaction_type = @TransactionType\r\n\tAND ft.due_date = @DueDate\r\n\tAND ft.is_reimbursable = @IsReimbursable\r\n\tAND ft.is_deleted = @IsDeleted",
            finWhere);
        Assert.Equal(6, finParams.Count);
        Assert.Equal(dueDate, finParams.Single(p => p.ParameterName == "DueDate").Value);
        Assert.Equal(NpgsqlDbType.Date, finParams.Single(p => p.ParameterName == "DueDate").NpgsqlDbType);

        // TimeEntryFilter
        DateOnly entryDate = new(2026, 11, 20);
        TimeEntryFilter timeFilter = new()
        {
            CompanyId = 1L,
            CaseId = 10L,
            UserId = 3L,
            EntryDate = entryDate,
            IsBillable = true,
            IsDeleted = false
        };
        (string? timeWhere, List<NpgsqlParameter> timeParams) = timeFilter.BuildWhereClauseAndNpgsqlParameters();
        Assert.Equal(
            "WHERE te.company_id = @CompanyId\r\n\tAND te.case_id = @CaseId\r\n\tAND te.user_id = @UserId\r\n\tAND te.entry_date = @EntryDate\r\n\tAND te.is_billable = @IsBillable\r\n\tAND te.is_deleted = @IsDeleted",
            timeWhere);
        Assert.Equal(6, timeParams.Count);
        Assert.Equal(entryDate, timeParams.Single(p => p.ParameterName == "EntryDate").Value);
        Assert.Equal(NpgsqlDbType.Date, timeParams.Single(p => p.ParameterName == "EntryDate").NpgsqlDbType);

        // DocumentFilter
        DocumentFilter docFilter = new()
        {
            CompanyId = 1L,
            Title = "procuração",
            Confidentiality = "público",
            VisibleInPortal = true,
            UploadedByClient = false,
            IsDeleted = false
        };
        (string? docWhere, List<NpgsqlParameter> docParams) = docFilter.BuildWhereClauseAndNpgsqlParameters();
        Assert.Equal(
            "WHERE documents.company_id = @CompanyId\r\n\tAND documents.title ILIKE @Title\r\n\tAND documents.confidentiality = @Confidentiality\r\n\tAND documents.visible_in_portal = @VisibleInPortal\r\n\tAND documents.uploaded_by_client = @UploadedByClient\r\n\tAND documents.is_deleted = @IsDeleted",
            docWhere);
        Assert.Equal(6, docParams.Count);
        Assert.Equal("%procuração%", docParams.Single(p => p.ParameterName == "Title").Value);

        // QuestionFilter
        QuestionFilter questionFilter = new()
        {
            CompanyId = 1L,
            ExamContestId = 7L,
            Banca = "FGV",
            Year = 2025,
            Subject = "Direito Civil",
            QuestionType = "objetiva",
            Difficulty = "difícil",
            IsActive = true
        };
        (string? qWhere, List<NpgsqlParameter> qParams) = questionFilter.BuildWhereClauseAndNpgsqlParameters();
        Assert.Equal(
            "WHERE questions.company_id = @CompanyId\r\n\tAND questions.exam_contest_id = @ExamContestId\r\n\tAND questions.banca = @Banca\r\n\tAND questions.year = @Year\r\n\tAND questions.subject = @Subject\r\n\tAND questions.question_type = @QuestionType\r\n\tAND questions.difficulty = @Difficulty\r\n\tAND questions.is_active = @IsActive",
            qWhere);
        Assert.Equal(8, qParams.Count);
        Assert.Equal(2025, qParams.Single(p => p.ParameterName == "Year").Value);
        Assert.Equal(NpgsqlDbType.Integer, qParams.Single(p => p.ParameterName == "Year").NpgsqlDbType);
    }

    [Fact]
    public void DependencyInjection_RegistersLegalAndLegalIntegrationsServicesProperly()
    {
        LegalSettings legalSettings = new() { EnableTraining = true };
        LegalIntegrationsSettings integrationsSettings = new()
        {
            UseMockIntegrations = true,
            DatajudBaseUrl = "https://mock.datajud.local"
        };

        ServiceCollection directServices = new();
        directServices.AddLegalServices(legalSettings);
        directServices.AddLegalIntegrationsServices(integrationsSettings);
        using ServiceProvider directProvider = directServices.BuildServiceProvider();

        Assert.Same(legalSettings, directProvider.GetRequiredService<LegalSettings>());
        Assert.Same(integrationsSettings, directProvider.GetRequiredService<LegalIntegrationsSettings>());

        ResiliencePipelineSettings resilience = new()
        {
            BackoffType = DelayBackoffType.Constant,
            DelayInMilliseconds = 10,
            MaxRetryAttempts = 1,
            UseJitter = false
        };

        ServiceCollection metaDefaultServices = new();
        metaDefaultServices.AddToolsServices(resilience);
        using ServiceProvider metaDefaultProvider = metaDefaultServices.BuildServiceProvider();

        Assert.Null(metaDefaultProvider.GetService<LegalSettings>());
        Assert.Null(metaDefaultProvider.GetService<LegalIntegrationsSettings>());

        ServiceCollection metaLegalServices = new();
        metaLegalServices.AddToolsServices(resilience, addLegal: true, legalIntegrationsSettings: integrationsSettings);
        using ServiceProvider metaLegalProvider = metaLegalServices.BuildServiceProvider();

        LegalSettings resolvedLegal = metaLegalProvider.GetRequiredService<LegalSettings>();
        Assert.False(resolvedLegal.EnableTraining);
        Assert.Same(integrationsSettings, metaLegalProvider.GetRequiredService<LegalIntegrationsSettings>());
    }

    [Fact]
    public void MigratorAssembly_ExposesLegalContextAndAllExpectedEmbeddedScripts()
    {
        Assert.Equal(4, (int)MigrationContext.Legal);

        Assembly migratorAssembly = typeof(MigratorEngine).Assembly;
        string[] resources = migratorAssembly.GetManifestResourceNames();

        string[] expectedResources =
        [
            "MelloSilveiraTools.Database.Migrator.Scripts.Common.0005_add_accept_company_invite_helper.sql",
            "MelloSilveiraTools.Database.Migrator.Scripts.Legal.0001_create_legal_core_and_crm.sql",
            "MelloSilveiraTools.Database.Migrator.Scripts.Legal.0002_create_legal_documents_and_contracts.sql",
            "MelloSilveiraTools.Database.Migrator.Scripts.Legal.0003_create_legal_finance_and_settings.sql",
            "MelloSilveiraTools.Database.Migrator.Scripts.Legal.0004_create_legal_training.sql",
            "MelloSilveiraTools.Database.Migrator.Scripts.Legal.0005_enable_legal_rls_policies.sql"
        ];

        foreach (string expected in expectedResources)
        {
            Assert.Contains(expected, resources);
            Assert.True(MigratorEngine.FilterScriptByContext(expected, MigrationContext.Legal));
            Assert.True(MigratorEngine.FilterScriptByContext(expected, MigrationContext.All));
        }

        Assert.False(MigratorEngine.FilterScriptByContext(expectedResources[1], MigrationContext.Common));
        Assert.False(MigratorEngine.FilterScriptByContext(expectedResources[1], MigrationContext.Optimizations));
        Assert.False(MigratorEngine.FilterScriptByContext(expectedResources[1], MigrationContext.Plugins));
    }

    private string InvokeGenericSqlMethod(string methodName, Type entityType)
    {
        MethodInfo? method = typeof(ISqlProvider).GetMethod(methodName);
        Assert.NotNull(method);
        MethodInfo closed = method.MakeGenericMethod(entityType);
        object? result = closed.Invoke(_provider, null);
        Assert.NotNull(result);
        return (string)result;
    }
}
