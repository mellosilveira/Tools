using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="CourtHolidayEntity"/> records in the <c>court_holidays</c> table.
/// </summary>
[Filter(typeof(CourtHolidayEntity))]
public record CourtHolidayFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional exact holiday date filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public DateOnly? Date { get; init; }

    /// <summary>Optional scope filter (<c>nacional</c>, <c>estadual</c>, <c>municipal</c>, or <c>tribunal</c>).</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Scope { get; init; }

    /// <summary>Optional court or tribunal name filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? CourtName { get; init; }

    /// <summary>Optional recurring flag filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? Recurring { get; init; }
}
