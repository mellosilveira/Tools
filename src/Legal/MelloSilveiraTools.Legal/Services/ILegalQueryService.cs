using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Finance.Models;
using MelloSilveiraTools.Legal.Models;

namespace MelloSilveiraTools.Legal.Services;

/// <summary>
/// Provides RLS-preserving parameterized SQL <c>JOIN</c> read queries, dashboard aggregates,
/// and transactional training session operations for <c>MelloSilveiraTools.Legal</c>.
/// </summary>
public interface ILegalQueryService
{
    /// <summary>Queries paginated <see cref="LegalCaseReadDto"/> rows with client and responsible user names.</summary>
    Task<PagedResult<LegalCaseReadDto>> GetCasesAsync(
        string? status = null,
        long? clientId = null,
        string? practiceArea = null,
        string? search = null,
        bool includeDeleted = false,
        Pagination? pagination = null,
        CancellationToken cancellationToken = default);

    /// <summary>Queries paginated <see cref="DocumentReadDto"/> rows with client name and case title.</summary>
    Task<PagedResult<DocumentReadDto>> GetDocumentsAsync(
        string? category = null,
        long? clientId = null,
        long? caseId = null,
        string? search = null,
        bool includeDeleted = false,
        Pagination? pagination = null,
        CancellationToken cancellationToken = default);

    /// <summary>Queries paginated <see cref="FinancialTransactionReadDto"/> rows with client, case, and agreement titles.</summary>
    Task<PagedResult<FinancialTransactionReadDto>> GetFinancialTransactionsAsync(
        string? status = null,
        string? transactionType = null,
        long? clientId = null,
        long? caseId = null,
        long? feeAgreementId = null,
        bool includeDeleted = false,
        Pagination? pagination = null,
        CancellationToken cancellationToken = default);

    /// <summary>Queries paginated <see cref="TimeEntryReadDto"/> rows with client, case, and user display names.</summary>
    Task<PagedResult<TimeEntryReadDto>> GetTimeEntriesAsync(
        string? billingStatus = null,
        long? clientId = null,
        long? caseId = null,
        long? userId = null,
        bool includeDeleted = false,
        Pagination? pagination = null,
        CancellationToken cancellationToken = default);

    /// <summary>Queries paginated <see cref="QuestionWithOptionsDto"/> rows joined with contest names and ordered options.</summary>
    Task<PagedResult<QuestionWithOptionsDto>> GetQuestionsAsync(
        string? subject = null,
        string? difficulty = null,
        long? examContestId = null,
        string? search = null,
        bool includeInactive = false,
        Pagination? pagination = null,
        CancellationToken cancellationToken = default);

    /// <summary>Returns aggregated dashboard KPIs for <c>Dashboard.jsx</c> in a single database transaction.</summary>
    Task<Result<LegalDashboardSummaryDto>> GetDashboardSummaryAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Returns the top training users ordered by XP descending.</summary>
    Task<Result<IReadOnlyList<TrainingLeaderboardEntryDto>>> GetTrainingLeaderboardAsync(
        int limit = 20,
        CancellationToken cancellationToken = default);

    /// <summary>Evaluates a training answer server-side and records <c>question_answers</c> + <c>user_progress</c> atomically.</summary>
    Task<Result<SubmitTrainingAnswerResponse>> SubmitTrainingAnswerAsync(
        SubmitTrainingAnswerRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Imports a batch of training questions, options, and optional rubrics inside a single transaction.</summary>
    Task<Result<BulkImportQuestionsResponse>> ImportQuestionsAsync(
        BulkImportQuestionsRequest request,
        CancellationToken cancellationToken = default);
}
