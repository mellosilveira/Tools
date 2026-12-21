using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="DocumentEntity"/> records in the <c>documents</c> table.
/// </summary>
[Filter(typeof(DocumentEntity))]
public record DocumentFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional case-insensitive title substring filter.</summary>
    [FilterColumn(FilterClause.ILike)]
    public string? Title { get; init; }

    /// <summary>Optional document category filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Category { get; init; }

    /// <summary>Optional confidentiality tier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Confidentiality { get; init; }

    /// <summary>Optional review status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Status { get; init; }

    /// <summary>Optional client identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ClientId { get; init; }

    /// <summary>Optional legal case identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CaseId { get; init; }

    /// <summary>Optional storage entry metadata identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? StorageEntryId { get; init; }

    /// <summary>Optional client portal visibility filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? VisibleInPortal { get; init; }

    /// <summary>Optional client-uploaded flag filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? UploadedByClient { get; init; }

    /// <summary>Optional soft-deletion filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsDeleted { get; init; }
}
