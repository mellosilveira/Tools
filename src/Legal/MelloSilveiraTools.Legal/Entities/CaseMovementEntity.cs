using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a timeline movement entry for a legal case persisted in the <c>case_movements</c> table.
/// </summary>
[Table("case_movements")]
public record CaseMovementEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="CaseMovementEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public CaseMovementEntity()
    {
        MovementName = string.Empty;
    }

    /// <summary>
    /// Associated legal case identifier (<c>legal_cases.id</c>).
    /// </summary>
    [Column]
    public long CaseId { get; init; }

    /// <summary>
    /// Optional court/CNJ movement code.
    /// </summary>
    [Column]
    public string? MovementCode { get; init; }

    /// <summary>
    /// Movement headline or description.
    /// </summary>
    [Column]
    public required string MovementName { get; init; }

    /// <summary>
    /// UTC timestamp when the court movement occurred.
    /// </summary>
    [Column]
    public DateTimeOffset MovementDate { get; init; }

    /// <summary>
    /// Optional complementary movement details.
    /// </summary>
    [Column]
    public string? ComplementsText { get; init; }

    /// <summary>
    /// Origin source (<c>datajud</c> or <c>manual</c>).
    /// </summary>
    [Column]
    public string Source { get; init; } = "datajud";

    /// <summary>
    /// Optional external deduplication hash.
    /// </summary>
    [Column]
    public string? ExternalHash { get; init; }

    /// <summary>
    /// Indicates whether the movement is visible in the client portal.
    /// </summary>
    [Column]
    public bool VisibleInPortal { get; init; }

    /// <summary>
    /// Optional plain-language text displayed in the client portal.
    /// </summary>
    [Column]
    public string? ClientFriendlyText { get; init; }
}
