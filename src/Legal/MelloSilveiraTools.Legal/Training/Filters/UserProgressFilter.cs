using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Training.Entities;

namespace MelloSilveiraTools.Legal.Training.Filters;

/// <summary>
/// Filter model used to query <see cref="UserProgressEntity"/> records in the <c>user_progress</c> table.
/// </summary>
[Filter(typeof(UserProgressEntity))]
public record UserProgressFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional learner user identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? UserId { get; init; }

    /// <summary>Optional exam contest identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ExamContestId { get; init; }

    /// <summary>Optional subject focus filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Subject { get; init; }
}
