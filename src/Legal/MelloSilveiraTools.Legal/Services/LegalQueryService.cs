using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Legal.Finance.Models;
using MelloSilveiraTools.Legal.Models;
using MelloSilveiraTools.Legal.Training.Models;
using Npgsql;
using NpgsqlTypes;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MelloSilveiraTools.Legal.Services;

/// <summary>
/// Thread-safe, Native AOT-compatible implementation of <see cref="ILegalQueryService"/> executing
/// parameterized SQL <c>JOIN</c> and aggregate queries inside RLS-scoped transactions.
/// </summary>
/// <param name="repository">Repository providing RLS-scoped transaction execution.</param>
/// <param name="currentUserProvider">Provider resolving the authenticated user and active company tenant.</param>
/// <param name="timeProvider">Mandatory clock abstraction for timestamps and overdue comparisons.</param>
public sealed class LegalQueryService(
    IRepository repository,
    ICurrentUserProvider currentUserProvider,
    TimeProvider timeProvider) : ILegalQueryService
{
    private const int DefaultLimit = 50;
    private const int MaxLimit = 500;

    /// <inheritdoc/>
    public async Task<PagedResult<LegalCaseReadDto>> GetCasesAsync(
        string? status = null,
        long? clientId = null,
        string? practiceArea = null,
        string? search = null,
        bool includeDeleted = false,
        Pagination? pagination = null,
        CancellationToken cancellationToken = default)
    {
        (int limit, int offset) = ResolvePagination(pagination);
        string? searchPattern = NormalizeSearchPattern(search);

        (List<LegalCaseReadDto> items, long totalCount) = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string countSql = """
                    SELECT COUNT(*)
                    FROM legal_cases lc
                    LEFT JOIN clients c ON c.id = lc.client_id
                    WHERE (@IncludeDeleted OR lc.is_deleted = FALSE)
                      AND (@Status IS NULL OR lc.status = @Status)
                      AND (@ClientId IS NULL OR lc.client_id = @ClientId)
                      AND (@PracticeArea IS NULL OR lc.practice_area = @PracticeArea)
                      AND (@Search IS NULL OR lc.title ILIKE @Search OR lc.cnj_number ILIKE @Search OR c.name ILIKE @Search);
                    """;

                long count;
                await using (NpgsqlCommand countCommand = new(countSql, connection, transaction))
                {
                    AddCaseFilterParameters(countCommand, includeDeleted, status, clientId, practiceArea, searchPattern);
                    object? scalar = await countCommand.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    count = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
                }

                const string selectSql = """
                    SELECT lc.id, lc.creation_timestamp, lc.company_id, lc.client_id, c.name,
                           lc.title, lc.case_type, lc.cnj_number, lc.practice_area, lc.court_or_organ,
                           lc.opposing_party, lc.case_value, lc.status, lc.risk_level, lc.provisioned_value,
                           lc.outcome_status, lc.confidentiality_level, lc.responsible_user_id,
                           COALESCE(NULLIF(u.name, ''), u.username),
                           lc.description, lc.visible_in_portal, lc.client_friendly_summary,
                           lc.is_deleted, lc.deleted_at
                    FROM legal_cases lc
                    LEFT JOIN clients c ON c.id = lc.client_id
                    LEFT JOIN users u ON u.id = lc.responsible_user_id
                    WHERE (@IncludeDeleted OR lc.is_deleted = FALSE)
                      AND (@Status IS NULL OR lc.status = @Status)
                      AND (@ClientId IS NULL OR lc.client_id = @ClientId)
                      AND (@PracticeArea IS NULL OR lc.practice_area = @PracticeArea)
                      AND (@Search IS NULL OR lc.title ILIKE @Search OR lc.cnj_number ILIKE @Search OR c.name ILIKE @Search)
                    ORDER BY lc.creation_timestamp DESC, lc.id DESC
                    LIMIT @Limit OFFSET @Offset;
                    """;

                List<LegalCaseReadDto> rows = [];
                await using (NpgsqlCommand selectCommand = new(selectSql, connection, transaction))
                {
                    AddCaseFilterParameters(selectCommand, includeDeleted, status, clientId, practiceArea, searchPattern);
                    selectCommand.Parameters.Add(new NpgsqlParameter("Limit", NpgsqlDbType.Integer) { Value = limit });
                    selectCommand.Parameters.Add(new NpgsqlParameter("Offset", NpgsqlDbType.Integer) { Value = offset });

                    await using NpgsqlDataReader reader = await selectCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        rows.Add(new LegalCaseReadDto
                        {
                            Id = reader.GetInt64(0),
                            CreationTimestamp = reader.GetFieldValue<DateTimeOffset>(1),
                            CompanyId = reader.GetInt64(2),
                            ClientId = reader.GetInt64(3),
                            ClientName = GetNullableString(reader, 4),
                            Title = reader.GetString(5),
                            CaseType = reader.GetString(6),
                            CnjNumber = GetNullableString(reader, 7),
                            PracticeArea = reader.GetString(8),
                            CourtOrOrgan = GetNullableString(reader, 9),
                            OpposingParty = GetNullableString(reader, 10),
                            CaseValue = GetNullableDecimal(reader, 11),
                            Status = reader.GetString(12),
                            RiskLevel = reader.GetString(13),
                            ProvisionedValue = GetNullableDecimal(reader, 14),
                            OutcomeStatus = reader.GetString(15),
                            ConfidentialityLevel = reader.GetString(16),
                            ResponsibleUserId = GetNullableInt64(reader, 17),
                            ResponsibleUserName = GetNullableString(reader, 18),
                            Description = GetNullableString(reader, 19),
                            VisibleInPortal = reader.GetBoolean(20),
                            ClientFriendlySummary = GetNullableString(reader, 21),
                            IsDeleted = reader.GetBoolean(22),
                            DeletedAt = GetNullableDateTimeOffset(reader, 23)
                        });
                    }
                }

                return (rows, count);
            },
            cancellationToken).ConfigureAwait(false);

        return BuildPagedResult(items, totalCount, limit, offset);
    }

    /// <inheritdoc/>
    public async Task<PagedResult<DocumentReadDto>> GetDocumentsAsync(
        string? category = null,
        long? clientId = null,
        long? caseId = null,
        string? search = null,
        bool includeDeleted = false,
        Pagination? pagination = null,
        CancellationToken cancellationToken = default)
    {
        (int limit, int offset) = ResolvePagination(pagination);
        string? searchPattern = NormalizeSearchPattern(search);

        (List<DocumentReadDto> items, long totalCount) = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string countSql = """
                    SELECT COUNT(*)
                    FROM documents d
                    WHERE (@IncludeDeleted OR d.is_deleted = FALSE)
                      AND (@Category IS NULL OR d.category = @Category)
                      AND (@ClientId IS NULL OR d.client_id = @ClientId)
                      AND (@CaseId IS NULL OR d.case_id = @CaseId)
                      AND (@Search IS NULL OR d.title ILIKE @Search OR d.file_name ILIKE @Search);
                    """;

                long count;
                await using (NpgsqlCommand countCommand = new(countSql, connection, transaction))
                {
                    AddDocumentFilterParameters(countCommand, includeDeleted, category, clientId, caseId, searchPattern);
                    object? scalar = await countCommand.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    count = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
                }

                const string selectSql = """
                    SELECT d.id, d.creation_timestamp, d.company_id, d.title, d.description,
                           d.category, d.confidentiality, d.status, d.client_id, c.name,
                           d.case_id, lc.title, d.storage_entry_id, d.file_url, d.file_name,
                           d.tags_json, d.expiry_date, d.responsible_user_id, d.created_by_user_id,
                           d.visible_in_portal, d.uploaded_by_client, d.is_deleted, d.deleted_at
                    FROM documents d
                    LEFT JOIN clients c ON c.id = d.client_id
                    LEFT JOIN legal_cases lc ON lc.id = d.case_id
                    WHERE (@IncludeDeleted OR d.is_deleted = FALSE)
                      AND (@Category IS NULL OR d.category = @Category)
                      AND (@ClientId IS NULL OR d.client_id = @ClientId)
                      AND (@CaseId IS NULL OR d.case_id = @CaseId)
                      AND (@Search IS NULL OR d.title ILIKE @Search OR d.file_name ILIKE @Search)
                    ORDER BY d.creation_timestamp DESC, d.id DESC
                    LIMIT @Limit OFFSET @Offset;
                    """;

                List<DocumentReadDto> rows = [];
                await using (NpgsqlCommand selectCommand = new(selectSql, connection, transaction))
                {
                    AddDocumentFilterParameters(selectCommand, includeDeleted, category, clientId, caseId, searchPattern);
                    selectCommand.Parameters.Add(new NpgsqlParameter("Limit", NpgsqlDbType.Integer) { Value = limit });
                    selectCommand.Parameters.Add(new NpgsqlParameter("Offset", NpgsqlDbType.Integer) { Value = offset });

                    await using NpgsqlDataReader reader = await selectCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        rows.Add(new DocumentReadDto
                        {
                            Id = reader.GetInt64(0),
                            CreationTimestamp = reader.GetFieldValue<DateTimeOffset>(1),
                            CompanyId = reader.GetInt64(2),
                            Title = reader.GetString(3),
                            Description = GetNullableString(reader, 4),
                            Category = reader.GetString(5),
                            Confidentiality = reader.GetString(6),
                            Status = reader.GetString(7),
                            ClientId = GetNullableInt64(reader, 8),
                            ClientName = GetNullableString(reader, 9),
                            CaseId = GetNullableInt64(reader, 10),
                            CaseTitle = GetNullableString(reader, 11),
                            StorageEntryId = GetNullableInt64(reader, 12),
                            FileUrl = GetNullableString(reader, 13),
                            FileName = GetNullableString(reader, 14),
                            TagsJson = GetNullableString(reader, 15),
                            ExpiryDate = GetNullableDateOnly(reader, 16),
                            ResponsibleUserId = GetNullableInt64(reader, 17),
                            CreatedByUserId = GetNullableInt64(reader, 18),
                            VisibleInPortal = reader.GetBoolean(19),
                            UploadedByClient = reader.GetBoolean(20),
                            IsDeleted = reader.GetBoolean(21),
                            DeletedAt = GetNullableDateTimeOffset(reader, 22)
                        });
                    }
                }

                return (rows, count);
            },
            cancellationToken).ConfigureAwait(false);

        return BuildPagedResult(items, totalCount, limit, offset);
    }

    /// <inheritdoc/>
    public async Task<PagedResult<FinancialTransactionReadDto>> GetFinancialTransactionsAsync(
        string? status = null,
        string? transactionType = null,
        long? clientId = null,
        long? caseId = null,
        long? feeAgreementId = null,
        bool includeDeleted = false,
        Pagination? pagination = null,
        CancellationToken cancellationToken = default)
    {
        (int limit, int offset) = ResolvePagination(pagination);

        (List<FinancialTransactionReadDto> items, long totalCount) = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string countSql = """
                    SELECT COUNT(*)
                    FROM financial_transactions ft
                    WHERE (@IncludeDeleted OR ft.is_deleted = FALSE)
                      AND (@Status IS NULL OR ft.status = @Status)
                      AND (@TransactionType IS NULL OR ft.transaction_type = @TransactionType)
                      AND (@ClientId IS NULL OR ft.client_id = @ClientId)
                      AND (@CaseId IS NULL OR ft.case_id = @CaseId)
                      AND (@FeeAgreementId IS NULL OR ft.fee_agreement_id = @FeeAgreementId);
                    """;

                long count;
                await using (NpgsqlCommand countCommand = new(countSql, connection, transaction))
                {
                    AddTransactionFilterParameters(countCommand, includeDeleted, status, transactionType, clientId, caseId, feeAgreementId);
                    object? scalar = await countCommand.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    count = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
                }

                const string selectSql = """
                    SELECT ft.id, ft.creation_timestamp, ft.company_id, ft.client_id, c.name,
                           ft.case_id, lc.title, ft.fee_agreement_id, fa.title,
                           ft.transaction_type, ft.category, ft.description, ft.amount,
                           ft.due_date, ft.paid_at, ft.payment_method, ft.status,
                           ft.is_reimbursable, ft.receipt_document_id, ft.receipt_storage_entry_id,
                           ft.created_by_user_id, ft.is_deleted, ft.deleted_at
                    FROM financial_transactions ft
                    LEFT JOIN clients c ON c.id = ft.client_id
                    LEFT JOIN legal_cases lc ON lc.id = ft.case_id
                    LEFT JOIN fee_agreements fa ON fa.id = ft.fee_agreement_id
                    WHERE (@IncludeDeleted OR ft.is_deleted = FALSE)
                      AND (@Status IS NULL OR ft.status = @Status)
                      AND (@TransactionType IS NULL OR ft.transaction_type = @TransactionType)
                      AND (@ClientId IS NULL OR ft.client_id = @ClientId)
                      AND (@CaseId IS NULL OR ft.case_id = @CaseId)
                      AND (@FeeAgreementId IS NULL OR ft.fee_agreement_id = @FeeAgreementId)
                    ORDER BY COALESCE(ft.due_date, ft.creation_timestamp::date) DESC, ft.id DESC
                    LIMIT @Limit OFFSET @Offset;
                    """;

                List<FinancialTransactionReadDto> rows = [];
                await using (NpgsqlCommand selectCommand = new(selectSql, connection, transaction))
                {
                    AddTransactionFilterParameters(selectCommand, includeDeleted, status, transactionType, clientId, caseId, feeAgreementId);
                    selectCommand.Parameters.Add(new NpgsqlParameter("Limit", NpgsqlDbType.Integer) { Value = limit });
                    selectCommand.Parameters.Add(new NpgsqlParameter("Offset", NpgsqlDbType.Integer) { Value = offset });

                    await using NpgsqlDataReader reader = await selectCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        rows.Add(new FinancialTransactionReadDto
                        {
                            Id = reader.GetInt64(0),
                            CreationTimestamp = reader.GetFieldValue<DateTimeOffset>(1),
                            CompanyId = reader.GetInt64(2),
                            ClientId = GetNullableInt64(reader, 3),
                            ClientName = GetNullableString(reader, 4),
                            CaseId = GetNullableInt64(reader, 5),
                            CaseTitle = GetNullableString(reader, 6),
                            FeeAgreementId = GetNullableInt64(reader, 7),
                            AgreementTitle = GetNullableString(reader, 8),
                            TransactionType = reader.GetString(9),
                            Category = GetNullableString(reader, 10),
                            Description = reader.GetString(11),
                            Amount = reader.GetDecimal(12),
                            DueDate = GetNullableDateOnly(reader, 13),
                            PaidAt = GetNullableDateTimeOffset(reader, 14),
                            PaymentMethod = GetNullableString(reader, 15),
                            Status = reader.GetString(16),
                            IsReimbursable = reader.GetBoolean(17),
                            ReceiptDocumentId = GetNullableInt64(reader, 18),
                            ReceiptStorageEntryId = GetNullableInt64(reader, 19),
                            CreatedByUserId = GetNullableInt64(reader, 20),
                            IsDeleted = reader.GetBoolean(21),
                            DeletedAt = GetNullableDateTimeOffset(reader, 22)
                        });
                    }
                }

                return (rows, count);
            },
            cancellationToken).ConfigureAwait(false);

        return BuildPagedResult(items, totalCount, limit, offset);
    }

    /// <inheritdoc/>
    public async Task<PagedResult<TimeEntryReadDto>> GetTimeEntriesAsync(
        string? billingStatus = null,
        long? clientId = null,
        long? caseId = null,
        long? userId = null,
        bool includeDeleted = false,
        Pagination? pagination = null,
        CancellationToken cancellationToken = default)
    {
        (int limit, int offset) = ResolvePagination(pagination);

        (List<TimeEntryReadDto> items, long totalCount) = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string countSql = """
                    SELECT COUNT(*)
                    FROM time_entries te
                    WHERE (@IncludeDeleted OR te.is_deleted = FALSE)
                      AND (@BillingStatus IS NULL OR te.billing_status = @BillingStatus)
                      AND (@ClientId IS NULL OR te.client_id = @ClientId)
                      AND (@CaseId IS NULL OR te.case_id = @CaseId)
                      AND (@UserId IS NULL OR te.user_id = @UserId);
                    """;

                long count;
                await using (NpgsqlCommand countCommand = new(countSql, connection, transaction))
                {
                    AddTimeEntryFilterParameters(countCommand, includeDeleted, billingStatus, clientId, caseId, userId);
                    object? scalar = await countCommand.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    count = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
                }

                const string selectSql = """
                    SELECT te.id, te.creation_timestamp, te.company_id, te.case_id, lc.title,
                           te.client_id, c.name, te.user_id, COALESCE(NULLIF(u.name, ''), u.username),
                           te.financial_transaction_id, te.entry_date, te.duration_minutes, te.hours,
                           te.description, te.is_billable, te.hourly_rate, te.calculated_amount,
                           te.billing_status, te.is_deleted, te.deleted_at
                    FROM time_entries te
                    LEFT JOIN legal_cases lc ON lc.id = te.case_id
                    LEFT JOIN clients c ON c.id = te.client_id
                    LEFT JOIN users u ON u.id = te.user_id
                    WHERE (@IncludeDeleted OR te.is_deleted = FALSE)
                      AND (@BillingStatus IS NULL OR te.billing_status = @BillingStatus)
                      AND (@ClientId IS NULL OR te.client_id = @ClientId)
                      AND (@CaseId IS NULL OR te.case_id = @CaseId)
                      AND (@UserId IS NULL OR te.user_id = @UserId)
                    ORDER BY te.entry_date DESC, te.id DESC
                    LIMIT @Limit OFFSET @Offset;
                    """;

                List<TimeEntryReadDto> rows = [];
                await using (NpgsqlCommand selectCommand = new(selectSql, connection, transaction))
                {
                    AddTimeEntryFilterParameters(selectCommand, includeDeleted, billingStatus, clientId, caseId, userId);
                    selectCommand.Parameters.Add(new NpgsqlParameter("Limit", NpgsqlDbType.Integer) { Value = limit });
                    selectCommand.Parameters.Add(new NpgsqlParameter("Offset", NpgsqlDbType.Integer) { Value = offset });

                    await using NpgsqlDataReader reader = await selectCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        rows.Add(new TimeEntryReadDto
                        {
                            Id = reader.GetInt64(0),
                            CreationTimestamp = reader.GetFieldValue<DateTimeOffset>(1),
                            CompanyId = reader.GetInt64(2),
                            CaseId = reader.GetInt64(3),
                            CaseTitle = GetNullableString(reader, 4),
                            ClientId = GetNullableInt64(reader, 5),
                            ClientName = GetNullableString(reader, 6),
                            UserId = reader.GetInt64(7),
                            UserName = GetNullableString(reader, 8),
                            FinancialTransactionId = GetNullableInt64(reader, 9),
                            EntryDate = reader.GetFieldValue<DateOnly>(10),
                            DurationMinutes = reader.GetInt32(11),
                            Hours = reader.GetDecimal(12),
                            Description = GetNullableString(reader, 13),
                            IsBillable = reader.GetBoolean(14),
                            HourlyRate = GetNullableDecimal(reader, 15),
                            CalculatedAmount = GetNullableDecimal(reader, 16),
                            BillingStatus = reader.GetString(17),
                            IsDeleted = reader.GetBoolean(18),
                            DeletedAt = GetNullableDateTimeOffset(reader, 19)
                        });
                    }
                }

                return (rows, count);
            },
            cancellationToken).ConfigureAwait(false);

        return BuildPagedResult(items, totalCount, limit, offset);
    }

    /// <inheritdoc/>
    public async Task<PagedResult<QuestionWithOptionsDto>> GetQuestionsAsync(
        string? subject = null,
        string? difficulty = null,
        long? examContestId = null,
        string? search = null,
        bool includeInactive = false,
        Pagination? pagination = null,
        CancellationToken cancellationToken = default)
    {
        (int limit, int offset) = ResolvePagination(pagination);
        string? searchPattern = NormalizeSearchPattern(search);

        (List<QuestionWithOptionsDto> items, long totalCount) = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string countSql = """
                    SELECT COUNT(*)
                    FROM questions q
                    WHERE (@IncludeInactive OR q.is_active = TRUE)
                      AND (@Subject IS NULL OR q.subject = @Subject)
                      AND (@Difficulty IS NULL OR q.difficulty = @Difficulty)
                      AND (@ExamContestId IS NULL OR q.exam_contest_id = @ExamContestId)
                      AND (@Search IS NULL OR q.statement ILIKE @Search OR q.topic ILIKE @Search);
                    """;

                long count;
                await using (NpgsqlCommand countCommand = new(countSql, connection, transaction))
                {
                    AddQuestionFilterParameters(countCommand, includeInactive, subject, difficulty, examContestId, searchPattern);
                    object? scalar = await countCommand.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    count = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
                }

                const string selectSql = """
                    SELECT q.id, q.company_id, q.exam_contest_id, ec.name,
                           q.banca, q.year, q.subject, q.topic, q.question_type,
                           q.statement, q.difficulty, q.explanation, q.is_active
                    FROM questions q
                    LEFT JOIN exam_contests ec ON ec.id = q.exam_contest_id
                    WHERE (@IncludeInactive OR q.is_active = TRUE)
                      AND (@Subject IS NULL OR q.subject = @Subject)
                      AND (@Difficulty IS NULL OR q.difficulty = @Difficulty)
                      AND (@ExamContestId IS NULL OR q.exam_contest_id = @ExamContestId)
                      AND (@Search IS NULL OR q.statement ILIKE @Search OR q.topic ILIKE @Search)
                    ORDER BY q.id DESC
                    LIMIT @Limit OFFSET @Offset;
                    """;

                List<QuestionReadDto> questions = [];
                await using (NpgsqlCommand selectCommand = new(selectSql, connection, transaction))
                {
                    AddQuestionFilterParameters(selectCommand, includeInactive, subject, difficulty, examContestId, searchPattern);
                    selectCommand.Parameters.Add(new NpgsqlParameter("Limit", NpgsqlDbType.Integer) { Value = limit });
                    selectCommand.Parameters.Add(new NpgsqlParameter("Offset", NpgsqlDbType.Integer) { Value = offset });

                    await using NpgsqlDataReader reader = await selectCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        questions.Add(new QuestionReadDto
                        {
                            Id = reader.GetInt64(0),
                            CompanyId = GetNullableInt64(reader, 1),
                            ExamContestId = GetNullableInt64(reader, 2),
                            ExamContestName = GetNullableString(reader, 3),
                            Banca = GetNullableString(reader, 4),
                            Year = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                            Subject = reader.GetString(6),
                            Topic = GetNullableString(reader, 7),
                            QuestionType = reader.GetString(8),
                            Statement = reader.GetString(9),
                            Difficulty = reader.GetString(10),
                            Explanation = GetNullableString(reader, 11),
                            IsActive = reader.GetBoolean(12)
                        });
                    }
                }

                Dictionary<long, List<QuestionOptionDto>> optionsByQuestion = [];
                if (questions.Count > 0)
                {
                    long[] questionIds = questions.Select(static q => q.Id).ToArray();
                    const string optionsSql = """
                        SELECT id, question_id, letter, text, is_correct
                        FROM question_options
                        WHERE question_id = ANY(@QuestionIds)
                        ORDER BY question_id, letter;
                        """;

                    await using NpgsqlCommand optCommand = new(optionsSql, connection, transaction);
                    optCommand.Parameters.Add(new NpgsqlParameter("QuestionIds", NpgsqlDbType.Array | NpgsqlDbType.Bigint) { Value = questionIds });
                    await using NpgsqlDataReader optReader = await optCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await optReader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        long qId = optReader.GetInt64(1);
                        if (!optionsByQuestion.TryGetValue(qId, out List<QuestionOptionDto>? list))
                        {
                            list = [];
                            optionsByQuestion[qId] = list;
                        }

                        list.Add(new QuestionOptionDto(
                            optReader.GetInt64(0),
                            qId,
                            optReader.GetString(2),
                            optReader.GetString(3),
                            optReader.GetBoolean(4)));
                    }
                }

                List<QuestionWithOptionsDto> result = new(questions.Count);
                foreach (QuestionReadDto question in questions)
                {
                    IReadOnlyList<QuestionOptionDto> opts = optionsByQuestion.TryGetValue(question.Id, out List<QuestionOptionDto>? found)
                        ? found
                        : [];
                    result.Add(new QuestionWithOptionsDto(question, opts));
                }

                return (result, count);
            },
            cancellationToken).ConfigureAwait(false);

        return BuildPagedResult(items, totalCount, limit, offset);
    }

    /// <inheritdoc/>
    public async Task<Result<LegalDashboardSummaryDto>> GetDashboardSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);

        LegalDashboardSummaryDto dto = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string sql = """
                    SELECT
                        (SELECT COUNT(*) FROM legal_cases WHERE is_deleted = FALSE AND status = 'ativo'),
                        (SELECT COUNT(*) FROM clients WHERE is_deleted = FALSE AND status = 'ativo'),
                        (SELECT COUNT(*) FROM legal_deadlines WHERE status IN ('pendente', 'em_andamento', 'aguardando_revisao')),
                        (SELECT COUNT(*) FROM legal_deadlines WHERE status IN ('pendente', 'em_andamento', 'aguardando_revisao') AND fatal_due_date < @Now),
                        (SELECT COUNT(*) FROM case_tasks WHERE status IN ('a_fazer', 'em_andamento', 'em_revisao')),
                        (SELECT COUNT(*) FROM official_publications WHERE triage_status = 'nova'),
                        (SELECT COUNT(*) FROM documents WHERE is_deleted = FALSE),
                        (SELECT COUNT(*) FROM legal_leads WHERE stage NOT IN ('fechado', 'arquivado')),
                        (SELECT COALESCE(SUM(amount), 0) FROM financial_transactions WHERE is_deleted = FALSE AND transaction_type IN ('receita_honorario', 'receita_exito', 'receita_sucumbencia', 'reembolso_custa') AND status IN ('pendente', 'atrasado')),
                        (SELECT COALESCE(SUM(amount), 0) FROM financial_transactions WHERE is_deleted = FALSE AND status IN ('pendente', 'atrasado') AND (status = 'atrasado' OR (due_date IS NOT NULL AND due_date < @Today)));
                    """;

                await using NpgsqlCommand command = new(sql, connection, transaction);
                command.Parameters.Add(new NpgsqlParameter("Now", NpgsqlDbType.TimestampTz) { Value = now });
                command.Parameters.Add(new NpgsqlParameter("Today", NpgsqlDbType.Date) { Value = today });

                await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                await reader.ReadAsync(ct).ConfigureAwait(false);

                return new LegalDashboardSummaryDto(
                    Convert.ToInt32(reader.GetInt64(0), CultureInfo.InvariantCulture),
                    Convert.ToInt32(reader.GetInt64(1), CultureInfo.InvariantCulture),
                    Convert.ToInt32(reader.GetInt64(2), CultureInfo.InvariantCulture),
                    Convert.ToInt32(reader.GetInt64(3), CultureInfo.InvariantCulture),
                    Convert.ToInt32(reader.GetInt64(4), CultureInfo.InvariantCulture),
                    Convert.ToInt32(reader.GetInt64(5), CultureInfo.InvariantCulture),
                    Convert.ToInt32(reader.GetInt64(6), CultureInfo.InvariantCulture),
                    Convert.ToInt32(reader.GetInt64(7), CultureInfo.InvariantCulture),
                    decimal.Round(reader.GetDecimal(8), 2, MidpointRounding.AwayFromZero),
                    decimal.Round(reader.GetDecimal(9), 2, MidpointRounding.AwayFromZero));
            },
            cancellationToken).ConfigureAwait(false);

        return Result.CreateSuccessOk(dto);
    }

    /// <inheritdoc/>
    public async Task<Result<IReadOnlyList<TrainingLeaderboardEntryDto>>> GetTrainingLeaderboardAsync(
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        int resolvedLimit = Math.Clamp(limit, 1, 100);

        List<TrainingLeaderboardEntryDto> entries = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string sql = """
                    SELECT
                        up.user_id,
                        COALESCE(NULLIF(u.name, ''), u.username, ''),
                        COALESCE(SUM(up.xp_earned), 0),
                        COALESCE(SUM(up.questions_answered), 0),
                        COALESCE(SUM(up.questions_correct), 0),
                        COALESCE(SUM(up.time_spent_seconds), 0)
                    FROM user_progress up
                    INNER JOIN users u ON u.id = up.user_id
                    GROUP BY up.user_id, u.name, u.username
                    ORDER BY 3 DESC, 5 DESC
                    LIMIT @Limit;
                    """;

                List<TrainingLeaderboardEntryDto> rows = [];
                await using NpgsqlCommand command = new(sql, connection, transaction);
                command.Parameters.Add(new NpgsqlParameter("Limit", NpgsqlDbType.Integer) { Value = resolvedLimit });
                await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    int xp = Convert.ToInt32(reader.GetInt64(2), CultureInfo.InvariantCulture);
                    int answered = Convert.ToInt32(reader.GetInt64(3), CultureInfo.InvariantCulture);
                    int correct = Convert.ToInt32(reader.GetInt64(4), CultureInfo.InvariantCulture);
                    int timeSeconds = Convert.ToInt32(reader.GetInt64(5), CultureInfo.InvariantCulture);
                    decimal accuracy = answered > 0
                        ? decimal.Round((decimal)correct * 100m / answered, 2, MidpointRounding.AwayFromZero)
                        : 0m;

                    rows.Add(new TrainingLeaderboardEntryDto(
                        reader.GetInt64(0),
                        reader.GetString(1),
                        xp,
                        answered,
                        correct,
                        accuracy,
                        timeSeconds));
                }

                return rows;
            },
            cancellationToken).ConfigureAwait(false);

        return Result.CreateSuccessOk<IReadOnlyList<TrainingLeaderboardEntryDto>>(entries);
    }

    /// <inheritdoc/>
    public async Task<Result<SubmitTrainingAnswerResponse>> SubmitTrainingAnswerAsync(
        SubmitTrainingAnswerRequest request,
        CancellationToken cancellationToken = default)
    {
        long? companyId = currentUserProvider.GetCurrentCompanyId();
        long? userId = currentUserProvider.GetCurrentUserId();
        if (!companyId.HasValue || companyId.Value <= 0 || !userId.HasValue || userId.Value <= 0)
            return Result.CreateBadRequest("Contexto de usuário e empresa é obrigatório.");

        if (request.QuestionId <= 0)
            return Result.CreateBadRequest("question_id é obrigatório.");

        DateTimeOffset now = timeProvider.GetUtcNow();
        int safeTimeSeconds = Math.Max(0, request.TimeSpentSeconds);

        return await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string questionSql = """
                    SELECT subject, question_type, explanation, exam_contest_id
                    FROM questions
                    WHERE id = @QuestionId;
                    """;

                string subject;
                string questionType;
                string? explanation;
                long? questionContestId;

                await using (NpgsqlCommand qCommand = new(questionSql, connection, transaction))
                {
                    qCommand.Parameters.Add(new NpgsqlParameter("QuestionId", NpgsqlDbType.Bigint) { Value = request.QuestionId });
                    await using NpgsqlDataReader reader = await qCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    bool found = await reader.ReadAsync(ct).ConfigureAwait(false);
                    if (!found)
                        return Result.CreateNotFound($"Questão '{request.QuestionId}' não encontrada.");

                    subject = reader.GetString(0);
                    questionType = reader.GetString(1);
                    explanation = GetNullableString(reader, 2);
                    questionContestId = GetNullableInt64(reader, 3);
                }

                bool isCorrect = false;
                long? correctOptionId = null;

                if (string.Equals(questionType, "objetiva", StringComparison.Ordinal))
                {
                    if (!request.SelectedOptionId.HasValue || request.SelectedOptionId.Value <= 0)
                        return Result.CreateBadRequest("selected_option_id é obrigatório para questões objetivas.");

                    const string optionsSql = """
                        SELECT id, is_correct
                        FROM question_options
                        WHERE question_id = @QuestionId;
                        """;

                    bool selectedBelongsToQuestion = false;
                    await using (NpgsqlCommand optCommand = new(optionsSql, connection, transaction))
                    {
                        optCommand.Parameters.Add(new NpgsqlParameter("QuestionId", NpgsqlDbType.Bigint) { Value = request.QuestionId });
                        await using NpgsqlDataReader optReader = await optCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                        while (await optReader.ReadAsync(ct).ConfigureAwait(false))
                        {
                            long optId = optReader.GetInt64(0);
                            bool optCorrect = optReader.GetBoolean(1);
                            if (optCorrect)
                                correctOptionId = optId;

                            if (optId == request.SelectedOptionId.Value)
                            {
                                selectedBelongsToQuestion = true;
                                isCorrect = optCorrect;
                            }
                        }
                    }

                    if (!selectedBelongsToQuestion)
                        return Result.CreateBadRequest("A alternativa selecionada não pertence a esta questão.");
                }

                int xpEarned = isCorrect ? LegalTrainingDefaults.CorrectAnswerXp : LegalTrainingDefaults.ParticipationXp;
                long? resolvedContestId = request.ExamContestId ?? questionContestId;

                const string insertAnswerSql = """
                    INSERT INTO question_answers (creation_timestamp, company_id, question_id, selected_option_id, user_id, expected_answer, max_score, notes)
                    VALUES (@CreationTimestamp, @CompanyId, @QuestionId, @SelectedOptionId, @UserId, @ExpectedAnswer, 10.00, NULL)
                    RETURNING id;
                    """;

                long answerId;
                await using (NpgsqlCommand ansCommand = new(insertAnswerSql, connection, transaction))
                {
                    ansCommand.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
                    ansCommand.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId.Value });
                    ansCommand.Parameters.Add(new NpgsqlParameter("QuestionId", NpgsqlDbType.Bigint) { Value = request.QuestionId });
                    ansCommand.Parameters.Add(new NpgsqlParameter("SelectedOptionId", NpgsqlDbType.Bigint) { Value = (object?)request.SelectedOptionId ?? DBNull.Value });
                    ansCommand.Parameters.Add(new NpgsqlParameter("UserId", NpgsqlDbType.Bigint) { Value = userId.Value });
                    ansCommand.Parameters.Add(new NpgsqlParameter("ExpectedAnswer", NpgsqlDbType.Text) { Value = (object?)request.TextAnswer ?? DBNull.Value });
                    object? scalar = await ansCommand.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    answerId = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
                }

                string questionIdsJson = BuildJsonArray([request.QuestionId]);
                string answersGivenJson = BuildAnswerRecordJson(request.QuestionId, request.SelectedOptionId, request.TextAnswer, isCorrect);

                const string insertProgressSql = """
                    INSERT INTO user_progress (
                        creation_timestamp, company_id, user_id, session_date, exam_contest_id,
                        questions_answered, questions_correct, xp_earned, time_spent_seconds,
                        subject, question_ids_json, answers_given_json
                    )
                    VALUES (
                        @CreationTimestamp, @CompanyId, @UserId, @SessionDate, @ExamContestId,
                        1, @CorrectCount, @XpEarned, @TimeSpentSeconds,
                        @Subject, @QuestionIdsJson, @AnswersGivenJson
                    )
                    RETURNING id;
                    """;

                long progressId;
                await using (NpgsqlCommand progCommand = new(insertProgressSql, connection, transaction))
                {
                    progCommand.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
                    progCommand.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId.Value });
                    progCommand.Parameters.Add(new NpgsqlParameter("UserId", NpgsqlDbType.Bigint) { Value = userId.Value });
                    progCommand.Parameters.Add(new NpgsqlParameter("SessionDate", NpgsqlDbType.TimestampTz) { Value = now });
                    progCommand.Parameters.Add(new NpgsqlParameter("ExamContestId", NpgsqlDbType.Bigint) { Value = (object?)resolvedContestId ?? DBNull.Value });
                    progCommand.Parameters.Add(new NpgsqlParameter("CorrectCount", NpgsqlDbType.Integer) { Value = isCorrect ? 1 : 0 });
                    progCommand.Parameters.Add(new NpgsqlParameter("XpEarned", NpgsqlDbType.Integer) { Value = xpEarned });
                    progCommand.Parameters.Add(new NpgsqlParameter("TimeSpentSeconds", NpgsqlDbType.Integer) { Value = safeTimeSeconds });
                    progCommand.Parameters.Add(new NpgsqlParameter("Subject", NpgsqlDbType.Text) { Value = subject });
                    progCommand.Parameters.Add(new NpgsqlParameter("QuestionIdsJson", NpgsqlDbType.Text) { Value = questionIdsJson });
                    progCommand.Parameters.Add(new NpgsqlParameter("AnswersGivenJson", NpgsqlDbType.Text) { Value = answersGivenJson });
                    object? scalar = await progCommand.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    progressId = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
                }

                return Result.CreateSuccessOk(new SubmitTrainingAnswerResponse(
                    answerId,
                    progressId,
                    request.QuestionId,
                    isCorrect,
                    correctOptionId,
                    explanation,
                    xpEarned));
            },
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<Result<BulkImportQuestionsResponse>> ImportQuestionsAsync(
        BulkImportQuestionsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Questions is null || request.Questions.Count == 0)
            return Result.CreateBadRequest("A lista de questões para importação não pode ser vazia.");

        bool isSuperuser = currentUserProvider.IsSuperuser();
        long? companyId = request.SharedCatalog && isSuperuser ? null : currentUserProvider.GetCurrentCompanyId();
        if (!companyId.HasValue && !isSuperuser)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        DateTimeOffset now = timeProvider.GetUtcNow();

        BulkImportQuestionsResponse outcome = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                List<long> questionIds = [];
                int optionsImported = 0;

                const string insertQuestionSql = """
                    INSERT INTO questions (
                        creation_timestamp, company_id, exam_contest_id, banca, year,
                        subject, topic, question_type, statement, difficulty, explanation, is_active
                    )
                    VALUES (
                        @CreationTimestamp, @CompanyId, @ExamContestId, @Banca, @Year,
                        @Subject, @Topic, @QuestionType, @Statement, @Difficulty, @Explanation, TRUE
                    )
                    RETURNING id;
                    """;

                const string insertOptionSql = """
                    INSERT INTO question_options (creation_timestamp, company_id, question_id, letter, text, is_correct)
                    VALUES (@CreationTimestamp, @CompanyId, @QuestionId, @Letter, @Text, @IsCorrect);
                    """;

                const string insertRubricSql = """
                    INSERT INTO question_answers (creation_timestamp, company_id, question_id, expected_answer, keywords_json, max_score)
                    VALUES (@CreationTimestamp, @CompanyId, @QuestionId, @ExpectedAnswer, @KeywordsJson, 10.00);
                    """;

                foreach (BulkImportQuestionItem item in request.Questions)
                {
                    long questionId;
                    await using (NpgsqlCommand qCommand = new(insertQuestionSql, connection, transaction))
                    {
                        qCommand.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
                        qCommand.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = (object?)companyId ?? DBNull.Value });
                        qCommand.Parameters.Add(new NpgsqlParameter("ExamContestId", NpgsqlDbType.Bigint) { Value = (object?)item.ExamContestId ?? DBNull.Value });
                        qCommand.Parameters.Add(new NpgsqlParameter("Banca", NpgsqlDbType.Text) { Value = (object?)item.Banca ?? DBNull.Value });
                        qCommand.Parameters.Add(new NpgsqlParameter("Year", NpgsqlDbType.Integer) { Value = (object?)item.Year ?? DBNull.Value });
                        qCommand.Parameters.Add(new NpgsqlParameter("Subject", NpgsqlDbType.Text) { Value = item.Subject.Trim() });
                        qCommand.Parameters.Add(new NpgsqlParameter("Topic", NpgsqlDbType.Text) { Value = (object?)item.Topic ?? DBNull.Value });
                        qCommand.Parameters.Add(new NpgsqlParameter("QuestionType", NpgsqlDbType.Text) { Value = item.QuestionType });
                        qCommand.Parameters.Add(new NpgsqlParameter("Statement", NpgsqlDbType.Text) { Value = item.Statement.Trim() });
                        qCommand.Parameters.Add(new NpgsqlParameter("Difficulty", NpgsqlDbType.Text) { Value = item.Difficulty });
                        qCommand.Parameters.Add(new NpgsqlParameter("Explanation", NpgsqlDbType.Text) { Value = (object?)item.Explanation ?? DBNull.Value });

                        object? scalar = await qCommand.ExecuteScalarAsync(ct).ConfigureAwait(false);
                        questionId = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
                    }

                    questionIds.Add(questionId);

                    if (item.Options is not null)
                    {
                        foreach (BulkImportOptionItem option in item.Options)
                        {
                            await using NpgsqlCommand optCommand = new(insertOptionSql, connection, transaction);
                            optCommand.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
                            optCommand.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = (object?)companyId ?? DBNull.Value });
                            optCommand.Parameters.Add(new NpgsqlParameter("QuestionId", NpgsqlDbType.Bigint) { Value = questionId });
                            optCommand.Parameters.Add(new NpgsqlParameter("Letter", NpgsqlDbType.Text) { Value = option.Letter.Trim().ToUpperInvariant() });
                            optCommand.Parameters.Add(new NpgsqlParameter("Text", NpgsqlDbType.Text) { Value = option.Text.Trim() });
                            optCommand.Parameters.Add(new NpgsqlParameter("IsCorrect", NpgsqlDbType.Boolean) { Value = option.IsCorrect });
                            await optCommand.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                            optionsImported++;
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(item.ExpectedAnswer) || !string.IsNullOrWhiteSpace(item.KeywordsJson))
                    {
                        await using NpgsqlCommand rubCommand = new(insertRubricSql, connection, transaction);
                        rubCommand.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
                        rubCommand.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = (object?)companyId ?? DBNull.Value });
                        rubCommand.Parameters.Add(new NpgsqlParameter("QuestionId", NpgsqlDbType.Bigint) { Value = questionId });
                        rubCommand.Parameters.Add(new NpgsqlParameter("ExpectedAnswer", NpgsqlDbType.Text) { Value = (object?)item.ExpectedAnswer ?? DBNull.Value });
                        rubCommand.Parameters.Add(new NpgsqlParameter("KeywordsJson", NpgsqlDbType.Text) { Value = (object?)item.KeywordsJson ?? DBNull.Value });
                        await rubCommand.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                    }
                }

                return new BulkImportQuestionsResponse(questionIds.Count, optionsImported, questionIds);
            },
            cancellationToken).ConfigureAwait(false);

        return Result.CreateSuccessCreated(outcome);
    }

    private static (int Limit, int Offset) ResolvePagination(Pagination? pagination)
    {
        int rawLimit = pagination?.Limit ?? DefaultLimit;
        int limit = rawLimit <= 0 ? DefaultLimit : Math.Min(rawLimit, MaxLimit);
        int offset = Math.Max(0, pagination?.Offset ?? 0);
        return (limit, offset);
    }

    private static string? NormalizeSearchPattern(string? search)
        => string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";

    private static PagedResult<T> BuildPagedResult<T>(List<T> items, long totalCount, int limit, int offset) => new()
    {
        StatusCode = StatusCode.OK,
        Success = true,
        Data = items,
        TotalCount = totalCount,
        PageNumber = limit > 0 ? (offset / limit) + 1 : 1
    };

    private static void AddCaseFilterParameters(NpgsqlCommand command, bool includeDeleted, string? status, long? clientId, string? practiceArea, string? searchPattern)
    {
        command.Parameters.Add(new NpgsqlParameter("IncludeDeleted", NpgsqlDbType.Boolean) { Value = includeDeleted });
        command.Parameters.Add(new NpgsqlParameter("Status", NpgsqlDbType.Text) { Value = DbText(status) });
        command.Parameters.Add(new NpgsqlParameter("ClientId", NpgsqlDbType.Bigint) { Value = (object?)clientId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("PracticeArea", NpgsqlDbType.Text) { Value = DbText(practiceArea) });
        command.Parameters.Add(new NpgsqlParameter("Search", NpgsqlDbType.Text) { Value = (object?)searchPattern ?? DBNull.Value });
    }

    private static void AddDocumentFilterParameters(NpgsqlCommand command, bool includeDeleted, string? category, long? clientId, long? caseId, string? searchPattern)
    {
        command.Parameters.Add(new NpgsqlParameter("IncludeDeleted", NpgsqlDbType.Boolean) { Value = includeDeleted });
        command.Parameters.Add(new NpgsqlParameter("Category", NpgsqlDbType.Text) { Value = DbText(category) });
        command.Parameters.Add(new NpgsqlParameter("ClientId", NpgsqlDbType.Bigint) { Value = (object?)clientId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("CaseId", NpgsqlDbType.Bigint) { Value = (object?)caseId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("Search", NpgsqlDbType.Text) { Value = (object?)searchPattern ?? DBNull.Value });
    }

    private static void AddTransactionFilterParameters(NpgsqlCommand command, bool includeDeleted, string? status, string? transactionType, long? clientId, long? caseId, long? feeAgreementId)
    {
        command.Parameters.Add(new NpgsqlParameter("IncludeDeleted", NpgsqlDbType.Boolean) { Value = includeDeleted });
        command.Parameters.Add(new NpgsqlParameter("Status", NpgsqlDbType.Text) { Value = DbText(status) });
        command.Parameters.Add(new NpgsqlParameter("TransactionType", NpgsqlDbType.Text) { Value = DbText(transactionType) });
        command.Parameters.Add(new NpgsqlParameter("ClientId", NpgsqlDbType.Bigint) { Value = (object?)clientId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("CaseId", NpgsqlDbType.Bigint) { Value = (object?)caseId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("FeeAgreementId", NpgsqlDbType.Bigint) { Value = (object?)feeAgreementId ?? DBNull.Value });
    }

    private static void AddTimeEntryFilterParameters(NpgsqlCommand command, bool includeDeleted, string? billingStatus, long? clientId, long? caseId, long? userId)
    {
        command.Parameters.Add(new NpgsqlParameter("IncludeDeleted", NpgsqlDbType.Boolean) { Value = includeDeleted });
        command.Parameters.Add(new NpgsqlParameter("BillingStatus", NpgsqlDbType.Text) { Value = DbText(billingStatus) });
        command.Parameters.Add(new NpgsqlParameter("ClientId", NpgsqlDbType.Bigint) { Value = (object?)clientId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("CaseId", NpgsqlDbType.Bigint) { Value = (object?)caseId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("UserId", NpgsqlDbType.Bigint) { Value = (object?)userId ?? DBNull.Value });
    }

    private static void AddQuestionFilterParameters(NpgsqlCommand command, bool includeInactive, string? subject, string? difficulty, long? examContestId, string? searchPattern)
    {
        command.Parameters.Add(new NpgsqlParameter("IncludeInactive", NpgsqlDbType.Boolean) { Value = includeInactive });
        command.Parameters.Add(new NpgsqlParameter("Subject", NpgsqlDbType.Text) { Value = DbText(subject) });
        command.Parameters.Add(new NpgsqlParameter("Difficulty", NpgsqlDbType.Text) { Value = DbText(difficulty) });
        command.Parameters.Add(new NpgsqlParameter("ExamContestId", NpgsqlDbType.Bigint) { Value = (object?)examContestId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("Search", NpgsqlDbType.Text) { Value = (object?)searchPattern ?? DBNull.Value });
    }

    private static object DbText(string? value) => string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();

    private static string? GetNullableString(NpgsqlDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    private static long? GetNullableInt64(NpgsqlDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
    private static decimal? GetNullableDecimal(NpgsqlDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetDecimal(ordinal);
    private static DateOnly? GetNullableDateOnly(NpgsqlDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<DateOnly>(ordinal);
    private static DateTimeOffset? GetNullableDateTimeOffset(NpgsqlDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<DateTimeOffset>(ordinal);

    private static string BuildJsonArray(IReadOnlyList<long> ids)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteStartArray();
            foreach (long id in ids)
                writer.WriteNumberValue(id);
            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string BuildAnswerRecordJson(long questionId, long? selectedOptionId, string? textAnswer, bool isCorrect)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteStartArray();
            writer.WriteStartObject();
            writer.WriteNumber("question_id", questionId);
            if (selectedOptionId.HasValue)
                writer.WriteNumber("selected_option_id", selectedOptionId.Value);
            if (textAnswer is not null)
                writer.WriteString("answer", textAnswer);
            writer.WriteBoolean("is_correct", isCorrect);
            writer.WriteEndObject();
            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
