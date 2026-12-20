using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;

/// <summary>
/// Filter model used to query <see cref="CompanyEntity"/> records in the <c>companies</c> table.
/// </summary>
[Filter(typeof(CompanyEntity))]
public record CompanyFilter : FilterBase
{
    /// <summary>
    /// Optional case-insensitive partial match on company name.
    /// </summary>
    [FilterColumn(FilterClause.ILike)]
    public string? Name { get; init; }

    /// <summary>
    /// Optional exact company type filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Type { get; init; }

    /// <summary>
    /// Optional exact document identifier filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Document { get; init; }

    /// <summary>
    /// Optional exact active status filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsActive { get; init; }
}
