using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents an official court publication (DJEN) persisted in the <c>official_publications</c> table.
/// </summary>
[Table("official_publications")]
public record OfficialPublicationEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="OfficialPublicationEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public OfficialPublicationEntity()
    {
        ExternalId = string.Empty;
    }

    /// <summary>
    /// Upstream provider unique publication identifier.
    /// </summary>
    [Column]
    public required string ExternalId { get; init; }

    /// <summary>
    /// Optional matched legal case identifier (<c>legal_cases.id</c>).
    /// </summary>
    [Column]
    public long? CaseId { get; init; }

    /// <summary>
    /// Optional formatted CNJ case number.
    /// </summary>
    [Column]
    public string? CnjNumber { get; init; }

    /// <summary>
    /// Optional digits-only normalized CNJ case number.
    /// </summary>
    [Column]
    public string? CnjDigits { get; init; }

    /// <summary>
    /// Optional court acronym.
    /// </summary>
    [Column]
    public string? CourtAcronym { get; init; }

    /// <summary>
    /// Optional communication category.
    /// </summary>
    [Column]
    public string? CommunicationType { get; init; }

    /// <summary>
    /// Optional publication availability date.
    /// </summary>
    [Column]
    public DateOnly? AvailableDate { get; init; }

    /// <summary>
    /// Optional full text content of the publication.
    /// </summary>
    [Column]
    public string? ContentText { get; init; }

    /// <summary>
    /// Optional URL to the raw official source.
    /// </summary>
    [Column]
    public string? RawSourceUrl { get; init; }

    /// <summary>
    /// Optional matched lawyer name.
    /// </summary>
    [Column]
    public string? LawyerName { get; init; }

    /// <summary>
    /// Optional OAB reference string extracted from the publication.
    /// </summary>
    [Column]
    public string? OabReference { get; init; }

    /// <summary>
    /// Triage workflow status (<c>nova</c>, <c>lida</c>, <c>prazo_criado</c>, or <c>descartada</c>).
    /// </summary>
    [Column]
    public string TriageStatus { get; init; } = "nova";
}
