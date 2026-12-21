using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Training.Entities;

namespace MelloSilveiraTools.Legal.Training.Filters;

/// <summary>
/// Filter model used to query <see cref="QuestionAnswerEntity"/> records in the <c>question_answers</c> table.
/// </summary>
[Filter(typeof(QuestionAnswerEntity))]
public record QuestionAnswerFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional associated question identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? QuestionId { get; init; }

    /// <summary>Optional selected option identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? SelectedOptionId { get; init; }

    /// <summary>Optional responding user identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? UserId { get; init; }
}
