using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="DocumentCommentEntity"/> records in the <c>document_comments</c> table.
/// </summary>
[Filter(typeof(DocumentCommentEntity))]
public record DocumentCommentFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional document identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? DocumentId { get; init; }

    /// <summary>Optional author user identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? UserId { get; init; }
}
