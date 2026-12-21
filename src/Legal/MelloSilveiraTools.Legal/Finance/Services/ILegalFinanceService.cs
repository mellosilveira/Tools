using MelloSilveiraTools.Core.Models;

namespace MelloSilveiraTools.Legal.Finance.Services;

/// <summary>
/// Transactional legal finance engine providing ACID fee agreement generation, settlement with automatic
/// reimbursement creation, client-safe timesheet billing, SQL aggregates, CSV export, and BI reports.
/// </summary>
public interface ILegalFinanceService
{
    /// <summary>
    /// Creates a fee agreement and all generated installment transactions inside a single ACID database transaction.
    /// </summary>
    /// <param name="request">Fee agreement and installment schedule parameters.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The created agreement identifier and generated installment identifiers.</returns>
    Task<Result<CreateAgreementWithInstallmentsResponse>> CreateAgreementWithInstallmentsAsync(
        CreateAgreementWithInstallmentsRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Settles a financial transaction inside a single ACID transaction, creating a linked +30-day receivable
    /// when the expense is reimbursable and optionally splitting partial payments.
    /// </summary>
    /// <param name="transactionId">Identifier of the transaction to settle.</param>
    /// <param name="request">Settlement parameters.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Settlement outcome including optional reimbursement and remaining-balance transaction IDs.</returns>
    Task<Result<SettleTransactionResponse>> SettleTransactionAsync(
        long transactionId,
        SettleTransactionRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically bills unbilled timesheet entries partitioned strictly by client (and optionally by case),
    /// ensuring entries belonging to different clients are never mixed into the same receivable transaction.
    /// </summary>
    /// <param name="request">Timesheet billing request.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Summary of generated transactions and billed entries.</returns>
    Task<Result<BillTimeEntriesResponse>> BillTimeEntriesAsync(
        BillTimeEntriesRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Computes aggregated financial KPIs and a 6-month cashflow series via SQL aggregates.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Aggregated finance summary snapshot.</returns>
    Task<Result<FinanceSummaryResponse>> GetFinanceSummaryAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Streams an RFC-4180 semicolon-delimited UTF-8 CSV export of non-deleted financial transactions directly to <paramref name="destination"/>.
    /// </summary>
    /// <param name="destination">Writable output stream.</param>
    /// <param name="status">Optional status filter.</param>
    /// <param name="transactionType">Optional transaction type filter.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    Task ExportTransactionsCsvAsync(
        Stream destination,
        string? status = null,
        string? transactionType = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Computes aggregated portfolio, productivity, and profitability BI report metrics via SQL.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Aggregated BI report payload.</returns>
    Task<Result<ReportsSummaryResponse>> GetReportsSummaryAsync(
        CancellationToken cancellationToken = default);
}
