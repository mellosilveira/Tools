using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents confidentiality access levels granted to a user within a company, persisted in <c>user_access_levels</c>.
/// </summary>
[Table("user_access_levels")]
public record UserAccessLevelEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="UserAccessLevelEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public UserAccessLevelEntity()
    {
        AccessLevelsJson = string.Empty;
    }

    /// <summary>
    /// Target user identifier (<c>users.id</c>).
    /// </summary>
    [Column]
    public long UserId { get; init; }

    /// <summary>
    /// JSON array of allowed confidentiality level strings.
    /// </summary>
    [Column]
    public required string AccessLevelsJson { get; init; }

    /// <summary>
    /// Optional identifier of the user who granted the levels.
    /// </summary>
    [Column]
    public long? GrantedByUserId { get; init; }

    /// <summary>
    /// Optional administrative notes.
    /// </summary>
    [Column]
    public string? Notes { get; init; }
}
