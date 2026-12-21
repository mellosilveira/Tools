using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="CaseMovementEntity"/> records in the <c>case_movements</c> table.
/// </summary>
[Filter(typeof(CaseMovementEntity))]
public record CaseMovementFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional legal case identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CaseId { get; init; }

    /// <summary>Optional origin source filter (<c>datajud</c> or <c>manual</c>).</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Source { get; init; }

    /// <summary>Optional exact external deduplication hash filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? ExternalHash { get; init; }

    /// <summary>Optional client portal visibility filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? VisibleInPortal { get; init; }
}
