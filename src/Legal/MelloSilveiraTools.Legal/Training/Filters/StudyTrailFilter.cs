using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Training.Entities;

namespace MelloSilveiraTools.Legal.Training.Filters;

/// <summary>
/// Filter model used to query <see cref="StudyTrailEntity"/> records in the <c>study_trails</c> table.
/// </summary>
[Filter(typeof(StudyTrailEntity))]
public record StudyTrailFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional case-insensitive trail title substring filter.</summary>
    [FilterColumn(FilterClause.ILike)]
    public string? Title { get; init; }

    /// <summary>Optional trail category filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Category { get; init; }

    /// <summary>Optional active flag filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsActive { get; init; }

    /// <summary>Optional suggested flag filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsSuggested { get; init; }
}
