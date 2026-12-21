using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Training.Entities;

namespace MelloSilveiraTools.Legal.Training.Filters;

/// <summary>
/// Filter model used to query <see cref="QuestionOptionEntity"/> records in the <c>question_options</c> table.
/// </summary>
[Filter(typeof(QuestionOptionEntity))]
public record QuestionOptionFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional owning question identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? QuestionId { get; init; }

    /// <summary>Optional choice letter filter (<c>A</c>–<c>E</c>).</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Letter { get; init; }

    /// <summary>Optional correctness flag filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsCorrect { get; init; }
}
