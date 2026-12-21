using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Finance.Entities;

namespace MelloSilveiraTools.Legal.Finance.Filters;

/// <summary>
/// Filter model used to query <see cref="BankConnectionEntity"/> records in the <c>bank_connections</c> table.
/// </summary>
[Filter(typeof(BankConnectionEntity))]
public record BankConnectionFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional bank account identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? BankAccountId { get; init; }

    /// <summary>Optional banking provider filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Provider { get; init; }

    /// <summary>Optional connection status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Status { get; init; }
}
