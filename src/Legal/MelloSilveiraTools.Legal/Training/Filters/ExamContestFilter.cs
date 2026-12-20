using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Training.Entities;

namespace MelloSilveiraTools.Legal.Training.Filters;

/// <summary>
/// Filter model used to query <see cref="ExamContestEntity"/> records in the <c>exam_contests</c> table.
/// </summary>
[Filter(typeof(ExamContestEntity))]
public record ExamContestFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional case-insensitive contest name substring filter.</summary>
    [FilterColumn(FilterClause.ILike)]
    public string? Name { get; init; }

    /// <summary>Optional exam category filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Type { get; init; }

    /// <summary>Optional examining board (banca) filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Banca { get; init; }

    /// <summary>Optional exam year filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public int? Year { get; init; }

    /// <summary>Optional active flag filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsActive { get; init; }
}
