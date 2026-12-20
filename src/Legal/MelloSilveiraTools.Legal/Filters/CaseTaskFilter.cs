using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="CaseTaskEntity"/> records in the <c>case_tasks</c> table.
/// </summary>
[Filter(typeof(CaseTaskEntity))]
public record CaseTaskFilter : FilterBase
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

    /// <summary>Optional case-insensitive title substring filter.</summary>
    [FilterColumn(FilterClause.ILike)]
    public string? Title { get; init; }

    /// <summary>Optional task category filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? TaskType { get; init; }

    /// <summary>Optional priority tier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Priority { get; init; }

    /// <summary>Optional status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Status { get; init; }

    /// <summary>Optional exact due date filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public DateOnly? DueDate { get; init; }

    /// <summary>Optional assigned user identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? AssignedUserId { get; init; }

    /// <summary>Optional confidentiality tier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? ConfidentialityLevel { get; init; }
}
