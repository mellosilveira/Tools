using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="LegalCaseEntity"/> records in the <c>legal_cases</c> table.
/// </summary>
[Filter(typeof(LegalCaseEntity))]
public record LegalCaseFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional owning client identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ClientId { get; init; }

    /// <summary>Optional case-insensitive title substring filter.</summary>
    [FilterColumn(FilterClause.ILike)]
    public string? Title { get; init; }

    /// <summary>Optional case type filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? CaseType { get; init; }

    /// <summary>Optional exact CNJ lawsuit number filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? CnjNumber { get; init; }

    /// <summary>Optional practice area filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? PracticeArea { get; init; }

    /// <summary>Optional lifecycle status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Status { get; init; }

    /// <summary>Optional risk level filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? RiskLevel { get; init; }

    /// <summary>Optional outcome status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? OutcomeStatus { get; init; }

    /// <summary>Optional confidentiality tier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? ConfidentialityLevel { get; init; }

    /// <summary>Optional responsible user identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ResponsibleUserId { get; init; }

    /// <summary>Optional client portal visibility filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? VisibleInPortal { get; init; }

    /// <summary>Optional soft-deletion filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsDeleted { get; init; }
}
