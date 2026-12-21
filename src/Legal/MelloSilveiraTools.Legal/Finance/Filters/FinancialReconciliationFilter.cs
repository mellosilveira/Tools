using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Finance.Entities;

namespace MelloSilveiraTools.Legal.Finance.Filters;

/// <summary>
/// Filter model used to query <see cref="FinancialReconciliationEntity"/> records in the <c>financial_reconciliations</c> table.
/// </summary>
[Filter(typeof(FinancialReconciliationEntity))]
public record FinancialReconciliationFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional bank transaction identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? BankTransactionId { get; init; }

    /// <summary>Optional financial transaction identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? FinancialTransactionId { get; init; }

    /// <summary>Optional match type filter (<c>auto</c> or <c>manual</c>).</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? MatchType { get; init; }

    /// <summary>Optional adjustment reason filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? AdjustmentReason { get; init; }
}
