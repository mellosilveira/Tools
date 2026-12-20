using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Training.Entities;

namespace MelloSilveiraTools.Legal.Training.Filters;

/// <summary>
/// Filter model used to query <see cref="QuestionEntity"/> records in the <c>questions</c> table.
/// </summary>
[Filter(typeof(QuestionEntity))]
public record QuestionFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional parent exam contest identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ExamContestId { get; init; }

    /// <summary>Optional examining board (banca) filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Banca { get; init; }

    /// <summary>Optional exam year filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public int? Year { get; init; }

    /// <summary>Optional primary subject filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Subject { get; init; }

    /// <summary>Optional question format filter (<c>objetiva</c> or <c>discursiva</c>).</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? QuestionType { get; init; }

    /// <summary>Optional difficulty tier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Difficulty { get; init; }

    /// <summary>Optional active flag filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsActive { get; init; }
}
