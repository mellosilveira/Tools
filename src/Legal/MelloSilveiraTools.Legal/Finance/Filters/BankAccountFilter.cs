using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Finance.Entities;

namespace MelloSilveiraTools.Legal.Finance.Filters;

/// <summary>
/// Filter model used to query <see cref="BankAccountEntity"/> records in the <c>bank_accounts</c> table.
/// </summary>
[Filter(typeof(BankAccountEntity))]
public record BankAccountFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional banking provider filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Provider { get; init; }

    /// <summary>Optional external account identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? ExternalAccountId { get; init; }

    /// <summary>Optional active flag filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsActive { get; init; }

    /// <summary>Optional soft-deletion filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsDeleted { get; init; }
}
