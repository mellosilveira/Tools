using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents tenant-level external integration credentials persisted in the <c>integration_settings</c> table.
/// </summary>
[Table("integration_settings")]
public record IntegrationSettingEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Optional encrypted DataJud API key ciphertext.
    /// </summary>
    [Column]
    public string? DatajudApiKeyEncrypted { get; init; }

    /// <summary>
    /// UTC timestamp of the last update.
    /// </summary>
    [Column]
    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>
    /// Optional identifier of the user who last updated these settings.
    /// </summary>
    [Column]
    public long? UpdatedByUserId { get; init; }
}
