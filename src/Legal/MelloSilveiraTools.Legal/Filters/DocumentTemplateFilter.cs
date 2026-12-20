using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="DocumentTemplateEntity"/> records in the <c>document_templates</c> table.
/// </summary>
[Filter(typeof(DocumentTemplateEntity))]
public record DocumentTemplateFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional case-insensitive title substring filter.</summary>
    [FilterColumn(FilterClause.ILike)]
    public string? Title { get; init; }

    /// <summary>Optional template category filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Category { get; init; }

    /// <summary>Optional practice area filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? PracticeArea { get; init; }

    /// <summary>Optional active flag filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? Active { get; init; }
}
