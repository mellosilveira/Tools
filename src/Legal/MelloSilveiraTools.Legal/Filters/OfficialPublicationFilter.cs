using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="OfficialPublicationEntity"/> records in the <c>official_publications</c> table.
/// </summary>
[Filter(typeof(OfficialPublicationEntity))]
public record OfficialPublicationFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional exact external publication identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? ExternalId { get; init; }

    /// <summary>Optional matched legal case identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CaseId { get; init; }

    /// <summary>Optional digits-only CNJ case number filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? CnjDigits { get; init; }

    /// <summary>Optional court acronym filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? CourtAcronym { get; init; }

    /// <summary>Optional exact availability date filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public DateOnly? AvailableDate { get; init; }

    /// <summary>Optional triage workflow status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? TriageStatus { get; init; }
}
