using MelloSilveiraTools.Legal.Finance.Entities;

namespace MelloSilveiraTools.Legal.Finance.Services;

/// <summary>
/// Request payload for atomically creating a <see cref="FeeAgreementEntity"/> together with its scheduled
/// <see cref="FinancialTransactionEntity"/> installments.
/// </summary>
public sealed record CreateAgreementWithInstallmentsRequest
{
    /// <summary>Owning client identifier (<c>clients.id</c>).</summary>
    public required long ClientId { get; init; }

    /// <summary>Optional associated legal case identifier (<c>legal_cases.id</c>).</summary>
    public long? CaseId { get; init; }

    /// <summary>Agreement display title.</summary>
    public required string Title { get; init; }

    /// <summary>Billing model (<c>fixo_parcelado</c>, <c>partido_mensal</c>, <c>exito_quota_litis</c>, <c>hora_timesheet</c>, or <c>hibrido</c>).</summary>
    public string BillingModel { get; init; } = "fixo_parcelado";

    /// <summary>Total contracted value (or monthly installment value for <c>partido_mensal</c>).</summary>
    public required decimal TotalValue { get; init; }

    /// <summary>Optional contingency/success fee percentage.</summary>
    public decimal? SuccessFeePercent { get; init; }

    /// <summary>Optional hourly billing rate.</summary>
    public decimal? HourlyRate { get; init; }

    /// <summary>Optional number of scheduled installments. Defaults to 12 for <c>partido_mensal</c> and 1 otherwise.</summary>
    public int? InstallmentsCount { get; init; }

    /// <summary>Optional due date for the first installment.</summary>
    public DateOnly? FirstDueDate { get; init; }

    /// <summary>Agreement status (<c>ativo</c>, <c>quitado</c>, <c>inadimplente</c>, or <c>encerrado</c>).</summary>
    public string Status { get; init; } = "ativo";

    /// <summary>Optional linked CLM contract document identifier.</summary>
    public long? ContractDocumentId { get; init; }

    /// <summary>Optional free-form notes.</summary>
    public string? Notes { get; init; }

    /// <summary>Optional accounting sub-category for generated installments.</summary>
    public string? Category { get; init; }

    /// <summary>Optional payment method applied to generated installments.</summary>
    public string? PaymentMethod { get; init; }
}

/// <summary>
/// Result returned after creating a fee agreement and its generated installment transactions.
/// </summary>
/// <param name="AgreementId">Identifier of the created fee agreement.</param>
/// <param name="InstallmentIds">Identifiers of generated installment transactions.</param>
/// <param name="InstallmentCount">Number of generated installments.</param>
/// <param name="TotalScheduledAmount">Sum of all scheduled installment amounts.</param>
public sealed record CreateAgreementWithInstallmentsResponse(
    long AgreementId,
    IReadOnlyList<long> InstallmentIds,
    int InstallmentCount,
    decimal TotalScheduledAmount);

/// <summary>
/// Request payload for settling (fully or partially) a <see cref="FinancialTransactionEntity"/>.
/// </summary>
public sealed record SettleTransactionRequest
{
    /// <summary>Optional UTC timestamp when payment was settled. Defaults to current UTC time.</summary>
    public DateTimeOffset? PaidAt { get; init; }

    /// <summary>Optional settlement amount. When less than the transaction amount, creates a pending balance entry.</summary>
    public decimal? PaidAmount { get; init; }

    /// <summary>Optional payment method (<c>pix</c>, <c>boleto</c>, <c>transferencia</c>, <c>cartao</c>, <c>dinheiro</c>, or <c>outro</c>).</summary>
    public string? PaymentMethod { get; init; }

    /// <summary>Optional storage entry metadata identifier holding the payment receipt.</summary>
    public long? ReceiptStorageEntryId { get; init; }

    /// <summary>Optional vault document identifier holding the payment receipt.</summary>
    public long? ReceiptDocumentId { get; init; }
}

/// <summary>
/// Result returned after settling a financial transaction.
/// </summary>
/// <param name="TransactionId">Identifier of the settled transaction.</param>
/// <param name="Status">Final status of the settled transaction.</param>
/// <param name="PaidAt">UTC settlement timestamp.</param>
/// <param name="PaidAmount">Amount settled.</param>
/// <param name="ReimbursementTransactionId">Identifier of the linked +30-day reimbursement receivable when <c>is_reimbursable</c> was <see langword="true"/>.</param>
/// <param name="RemainingTransactionId">Identifier of the remaining balance receivable/payable when partially settled.</param>
public sealed record SettleTransactionResponse(
    long TransactionId,
    string Status,
    DateTimeOffset PaidAt,
    decimal PaidAmount,
    long? ReimbursementTransactionId,
    long? RemainingTransactionId);

/// <summary>
/// Request payload for atomically billing one or more unbilled <see cref="TimeEntryEntity"/> rows.
/// </summary>
public sealed record BillTimeEntriesRequest
{
    /// <summary>Identifiers of timesheet entries to bill.</summary>
    public required IReadOnlyList<long> TimeEntryIds { get; init; }

    /// <summary>
    /// When <see langword="true"/>, groups entries by <c>(ClientId, CaseId)</c>.
    /// When <see langword="false"/>, groups entries by <c>ClientId</c> only (never mixing different clients).
    /// </summary>
    public bool GroupByCase { get; init; } = true;

    /// <summary>Optional due date for generated receivable transactions. Defaults to today + 15 days.</summary>
    public DateOnly? DueDate { get; init; }

    /// <summary>
    /// Optional description template supporting placeholders <c>{count}</c>, <c>{case}</c>, and <c>{client}</c>.
    /// </summary>
    public string? DescriptionTemplate { get; init; }

    /// <summary>Optional payment method applied to generated receivable transactions.</summary>
    public string? PaymentMethod { get; init; }
}

/// <summary>
/// Summary of a single receivable transaction created by billing a homogeneous client partition of time entries.
/// </summary>
/// <param name="TransactionId">Created financial transaction identifier.</param>
/// <param name="ClientId">Partition client identifier.</param>
/// <param name="CaseId">Shared case identifier, or <see langword="null"/> when multiple cases of the same client were merged.</param>
/// <param name="Amount">Exact rounded monetary amount billed.</param>
/// <param name="EntryCount">Number of time entries linked to this transaction.</param>
/// <param name="TimeEntryIds">Identifiers of time entries billed into this transaction.</param>
public sealed record BilledTransactionSummary(
    long TransactionId,
    long ClientId,
    long? CaseId,
    decimal Amount,
    int EntryCount,
    IReadOnlyList<long> TimeEntryIds);

/// <summary>
/// Result returned after atomically billing time entries.
/// </summary>
/// <param name="Transactions">Generated receivable transactions partitioned by client (and optionally case).</param>
/// <param name="TotalAmount">Total billed amount across all generated transactions.</param>
/// <param name="TotalEntriesBilled">Total number of time entries marked as billed.</param>
public sealed record BillTimeEntriesResponse(
    IReadOnlyList<BilledTransactionSummary> Transactions,
    decimal TotalAmount,
    int TotalEntriesBilled);

/// <summary>
/// Monthly aggregated cashflow series point.
/// </summary>
/// <param name="MonthKey">Year-month key formatted as <c>yyyy-MM</c>.</param>
/// <param name="Revenue">Total settled or scheduled revenue for the month.</param>
/// <param name="Expense">Total settled or scheduled expense for the month.</param>
/// <param name="Net">Net balance (<paramref name="Revenue"/> minus <paramref name="Expense"/>).</param>
public readonly record struct MonthlyCashflowPoint(
    string MonthKey,
    decimal Revenue,
    decimal Expense,
    decimal Net);

/// <summary>
/// Aggregated KPI snapshot for the legal finance dashboard.
/// </summary>
/// <param name="TotalReceivable">Sum of open revenue transactions.</param>
/// <param name="TotalReceived">Sum of paid revenue transactions.</param>
/// <param name="TotalPayable">Sum of open expense transactions.</param>
/// <param name="TotalPaid">Sum of paid expense transactions.</param>
/// <param name="TotalOverdue">Sum of open transactions whose due date is before today.</param>
/// <param name="UnbilledHours">Sum of billable unbilled timesheet hours.</param>
/// <param name="UnbilledAmount">Estimated monetary amount of billable unbilled timesheet entries.</param>
/// <param name="OverdueCount">Count of open overdue transactions.</param>
/// <param name="MonthlyCashflow">Six-month cashflow series ordered oldest to newest.</param>
public sealed record FinanceSummaryResponse(
    decimal TotalReceivable,
    decimal TotalReceived,
    decimal TotalPayable,
    decimal TotalPaid,
    decimal TotalOverdue,
    decimal UnbilledHours,
    decimal UnbilledAmount,
    int OverdueCount,
    IReadOnlyList<MonthlyCashflowPoint> MonthlyCashflow);

/// <summary>
/// Generic label/count/amount breakdown bucket used in BI reports.
/// </summary>
/// <param name="Label">Grouping label (practice area, status, etc.).</param>
/// <param name="Count">Record count inside the bucket.</param>
/// <param name="TotalValue">Aggregated monetary value inside the bucket.</param>
public readonly record struct CategoryAmountStat(
    string Label,
    int Count,
    decimal TotalValue);

/// <summary>
/// User productivity metric aggregated from <c>time_entries</c>.
/// </summary>
/// <param name="UserId">Timekeeper user identifier.</param>
/// <param name="UserName">Display name of the user.</param>
/// <param name="TotalHours">Total logged hours.</param>
/// <param name="BillableHours">Billable logged hours.</param>
/// <param name="BilledAmount">Total monetary amount already billed.</param>
public readonly record struct UserProductivityStat(
    long UserId,
    string UserName,
    decimal TotalHours,
    decimal BillableHours,
    decimal BilledAmount);

/// <summary>
/// Client profitability metric aggregated from <c>financial_transactions</c> and <c>time_entries</c>.
/// </summary>
/// <param name="ClientId">Client identifier.</param>
/// <param name="ClientName">Display name of the client.</param>
/// <param name="Revenue">Total non-deleted revenue linked to the client.</param>
/// <param name="Expenses">Total non-deleted expenses linked to the client.</param>
/// <param name="Margin">Net margin (<paramref name="Revenue"/> minus <paramref name="Expenses"/>).</param>
/// <param name="LoggedHours">Total non-deleted hours logged for the client.</param>
public readonly record struct ClientProfitabilityStat(
    long ClientId,
    string ClientName,
    decimal Revenue,
    decimal Expenses,
    decimal Margin,
    decimal LoggedHours);

/// <summary>
/// Aggregated BI report payload for <c>RelatoriosBI</c>.
/// </summary>
/// <param name="PortfolioByArea">Active case portfolio grouped by practice area.</param>
/// <param name="PortfolioByStatus">Case portfolio grouped by status.</param>
/// <param name="ProductivityByUser">Logged and billed hours grouped by user.</param>
/// <param name="ProfitabilityByClient">Revenue, expenses, margin, and hours grouped by client.</param>
public sealed record ReportsSummaryResponse(
    IReadOnlyList<CategoryAmountStat> PortfolioByArea,
    IReadOnlyList<CategoryAmountStat> PortfolioByStatus,
    IReadOnlyList<UserProductivityStat> ProductivityByUser,
    IReadOnlyList<ClientProfitabilityStat> ProfitabilityByClient);
