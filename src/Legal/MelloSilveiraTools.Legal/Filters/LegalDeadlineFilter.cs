using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="LegalDeadlineEntity"/> records in the <c>legal_deadlines</c> table.
/// </summary>
[Filter(typeof(LegalDeadlineEntity))]
public record LegalDeadlineFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional legal case identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CaseId { get; init; }

    /// <summary>Optional client identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ClientId { get; init; }

    /// <summary>Optional deadline type filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? DeadlineType { get; init; }

    /// <summary>Optional priority tier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Priority { get; init; }

    /// <summary>Optional lifecycle status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Status { get; init; }

    /// <summary>Optional confidentiality tier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? ConfidentialityLevel { get; init; }

    /// <summary>Optional responsible user identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ResponsibleUserId { get; init; }

    /// <summary>Optional reviewer user identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ReviewerUserId { get; init; }

    /// <summary>Optional client portal visibility filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? VisibleInPortal { get; init; }
}
