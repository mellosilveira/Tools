using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="LegalLeadEntity"/> records in the <c>legal_leads</c> table.
/// </summary>
[Filter(typeof(LegalLeadEntity))]
public record LegalLeadFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional case-insensitive lead name substring filter.</summary>
    [FilterColumn(FilterClause.ILike)]
    public string? Name { get; init; }

    /// <summary>Optional person type filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? PersonType { get; init; }

    /// <summary>Optional practice area filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? PracticeArea { get; init; }

    /// <summary>Optional origin channel filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Origin { get; init; }

    /// <summary>Optional CRM stage filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Stage { get; init; }

    /// <summary>Optional responsible user identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ResponsibleUserId { get; init; }

    /// <summary>Optional converted client identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ConvertedClientId { get; init; }

    /// <summary>Optional converted case identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ConvertedCaseId { get; init; }
}
