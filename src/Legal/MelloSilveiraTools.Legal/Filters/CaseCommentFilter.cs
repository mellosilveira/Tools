using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="CaseCommentEntity"/> records in the <c>case_comments</c> table.
/// </summary>
[Filter(typeof(CaseCommentEntity))]
public record CaseCommentFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional legal case identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CaseId { get; init; }

    /// <summary>Optional author user identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? UserId { get; init; }
}
