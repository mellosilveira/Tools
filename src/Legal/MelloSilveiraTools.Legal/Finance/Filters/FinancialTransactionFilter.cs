using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Finance.Entities;

namespace MelloSilveiraTools.Legal.Finance.Filters;

/// <summary>
/// Filter model used to query <see cref="FinancialTransactionEntity"/> records in the <c>financial_transactions</c> table.
/// </summary>
[Filter(typeof(FinancialTransactionEntity))]
public record FinancialTransactionFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional client identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ClientId { get; init; }

    /// <summary>Optional legal case identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CaseId { get; init; }

    /// <summary>Optional fee agreement identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? FeeAgreementId { get; init; }

    /// <summary>Optional transaction type filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? TransactionType { get; init; }

    /// <summary>Optional payment method filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? PaymentMethod { get; init; }

    /// <summary>Optional settlement status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Status { get; init; }

    /// <summary>Optional exact due date filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public DateOnly? DueDate { get; init; }

    /// <summary>Optional reimbursable flag filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsReimbursable { get; init; }

    /// <summary>Optional soft-deletion filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsDeleted { get; init; }
}
