using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

/// <summary>
/// Represents an external OAuth/OIDC login identity linked to a user in the <c>user_external_logins</c> table.
/// </summary>
[Table("user_external_logins")]
public record UserExternalLoginEntity : EntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="UserExternalLoginEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public UserExternalLoginEntity()
    {
        Provider = string.Empty;
        ProviderSubjectId = string.Empty;
    }

    /// <summary>
    /// Identifier of the linked local user (<c>users.id</c>).
    /// </summary>
    [Column]
    public long UserId { get; init; }

    /// <summary>
    /// External identity provider name matching <see cref="ExternalAuthProviders"/>.
    /// </summary>
    [Column]
    public required string Provider { get; init; }

    /// <summary>
    /// Stable subject identifier issued by the external identity provider.
    /// </summary>
    [Column]
    public required string ProviderSubjectId { get; init; }

    /// <summary>
    /// Optional email claim returned by the external identity provider.
    /// </summary>
    [Column]
    public string? ProviderEmail { get; init; }
}
