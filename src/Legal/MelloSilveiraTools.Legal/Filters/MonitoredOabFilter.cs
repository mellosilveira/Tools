using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="MonitoredOabEntity"/> records in the <c>monitored_oabs</c> table.
/// </summary>
[Filter(typeof(MonitoredOabEntity))]
public record MonitoredOabFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional exact OAB number filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? OabNumber { get; init; }

    /// <summary>Optional two-letter state code filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? OabUf { get; init; }

    /// <summary>Optional active monitoring flag filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? Active { get; init; }
}
