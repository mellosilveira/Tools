using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Finance.Entities;

namespace MelloSilveiraTools.Legal.Finance.Filters;

/// <summary>
/// Filter model used to query <see cref="BankTransactionEntity"/> records in the <c>bank_transactions</c> table.
/// </summary>
[Filter(typeof(BankTransactionEntity))]
public record BankTransactionFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional bank account identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? BankAccountId { get; init; }

    /// <summary>Optional external transaction identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? ExternalTransactionId { get; init; }

    /// <summary>Optional direction filter (<c>credit</c> or <c>debit</c>).</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Direction { get; init; }

    /// <summary>Optional payment rail filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? PaymentRail { get; init; }

    /// <summary>Optional external charge identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? ExternalChargeId { get; init; }

    /// <summary>Optional reconciliation status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? ReconciliationStatus { get; init; }
}
