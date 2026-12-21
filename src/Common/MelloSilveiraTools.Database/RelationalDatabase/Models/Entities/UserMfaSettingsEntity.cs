using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

/// <summary>
/// Represents a user's TOTP multi-factor authentication configuration persisted in the <c>user_mfa_settings</c> table.
/// </summary>
[Table("user_mfa_settings")]
public record UserMfaSettingsEntity : EntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="UserMfaSettingsEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public UserMfaSettingsEntity()
    {
        TotpSecretEncrypted = string.Empty;
        RecoveryCodesEncrypted = string.Empty;
    }

    /// <summary>
    /// Unique identifier of the owning user (<c>users.id</c>).
    /// </summary>
    [UniqueColumn]
    public long UserId { get; init; }

    /// <summary>
    /// Indicates whether MFA enforcement is enabled for the user account.
    /// </summary>
    [Column]
    public bool IsEnabled { get; init; }

    /// <summary>
    /// Encrypted TOTP shared secret (RFC 6238).
    /// </summary>
    [Column]
    public required string TotpSecretEncrypted { get; init; }

    /// <summary>
    /// Encrypted payload containing single-use MFA recovery codes.
    /// </summary>
    [Column]
    public required string RecoveryCodesEncrypted { get; init; }

    /// <summary>
    /// UTC timestamp when MFA enrollment was verified, or <see langword="null"/> if unverified.
    /// </summary>
    [Column]
    public DateTimeOffset? VerifiedAt { get; init; }

    /// <summary>
    /// UTC timestamp of the most recent update to this MFA configuration.
    /// </summary>
    [Column]
    public DateTimeOffset UpdatedAt { get; init; }
}
