using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

/// <summary>
/// Represents a single-use hashed action token persisted in the <c>user_action_tokens</c> table.
/// </summary>
[Table("user_action_tokens")]
public record UserActionTokenEntity : EntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="UserActionTokenEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public UserActionTokenEntity()
    {
        TokenHash = string.Empty;
        Purpose = string.Empty;
    }

    /// <summary>
    /// Identifier of the user associated with the token (<c>users.id</c>).
    /// </summary>
    [Column]
    public long UserId { get; init; }

    /// <summary>
    /// Optional identifier of the company tenant associated with the token (<c>companies.id</c>).
    /// </summary>
    [Column]
    public long? CompanyId { get; init; }

    /// <summary>
    /// Unique SHA-256 hash of the issued token (plaintext tokens are never persisted).
    /// </summary>
    [UniqueColumn]
    public required string TokenHash { get; init; }

    /// <summary>
    /// Token purpose matching <see cref="ActionTokenPurposes"/>.
    /// </summary>
    [Column]
    public required string Purpose { get; init; }

    /// <summary>
    /// Optional serialized JSON metadata bound to the token action.
    /// </summary>
    [Column]
    public string? MetadataJson { get; init; }

    /// <summary>
    /// UTC timestamp after which the token is expired and cannot be consumed.
    /// </summary>
    [Column]
    public DateTimeOffset ExpiresAt { get; init; }

    /// <summary>
    /// UTC timestamp when the token was consumed, or <see langword="null"/> if still unused.
    /// </summary>
    [Column]
    public DateTimeOffset? ConsumedAt { get; init; }
}
