using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a monitored OAB registration persisted in the <c>monitored_oabs</c> table.
/// </summary>
[Table("monitored_oabs")]
public record MonitoredOabEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="MonitoredOabEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public MonitoredOabEntity()
    {
        OabNumber = string.Empty;
        OabUf = string.Empty;
    }

    /// <summary>
    /// Optional display name of the lawyer associated with the registration.
    /// </summary>
    [Column]
    public string? LawyerName { get; init; }

    /// <summary>
    /// OAB registration number.
    /// </summary>
    [Column]
    public required string OabNumber { get; init; }

    /// <summary>
    /// Two-letter Brazilian state code (UF) of the OAB section.
    /// </summary>
    [Column]
    public required string OabUf { get; init; }

    /// <summary>
    /// Indicates whether automated monitoring is active.
    /// </summary>
    [Column]
    public bool Active { get; init; } = true;

    /// <summary>
    /// Optional UTC timestamp of the most recent synchronization.
    /// </summary>
    [Column]
    public DateTimeOffset? LastSyncedAt { get; init; }
}
