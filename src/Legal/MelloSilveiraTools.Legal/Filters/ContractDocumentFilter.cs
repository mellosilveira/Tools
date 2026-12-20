using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="ContractDocumentEntity"/> records in the <c>contract_documents</c> table.
/// </summary>
[Filter(typeof(ContractDocumentEntity))]
public record ContractDocumentFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional template identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? TemplateId { get; init; }

    /// <summary>Optional client identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ClientId { get; init; }

    /// <summary>Optional legal case identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CaseId { get; init; }

    /// <summary>Optional case-insensitive title substring filter.</summary>
    [FilterColumn(FilterClause.ILike)]
    public string? Title { get; init; }

    /// <summary>Optional document type filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? DocType { get; init; }

    /// <summary>Optional CLM lifecycle status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? LifecycleStatus { get; init; }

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
