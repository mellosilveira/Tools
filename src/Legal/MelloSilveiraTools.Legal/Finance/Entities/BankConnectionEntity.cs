using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Legal.Finance.Constants;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Finance.Entities;

/// <summary>
/// Represents encrypted credentials and certificate references for a tenant bank account
/// persisted in the <c>bank_connections</c> table.
/// </summary>
[Table("bank_connections")]
public record BankConnectionEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="BankConnectionEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public BankConnectionEntity()
    {
        Provider = string.Empty;
        CredentialsEncrypted = string.Empty;
    }

    /// <summary>
    /// Associated bank account identifier (<c>bank_accounts.id</c>). Unique per connection.
    /// </summary>
    [Column]
    public long BankAccountId { get; init; }

    /// <summary>
    /// Provider key matching the connected bank integration (e.g., <c>stone</c>).
    /// </summary>
    [Column]
    public required string Provider { get; init; }

    /// <summary>
    /// AES-256-GCM encrypted credentials envelope protected via <c>ILegalSecretProtector</c>.
    /// </summary>
    [Column]
    public required string CredentialsEncrypted { get; init; }

    /// <summary>
    /// Optional AES-256-GCM encrypted certificate reference envelope (e.g., mTLS key/thumbprint reference).
    /// </summary>
    [Column]
    public string? CertificateReferenceEncrypted { get; init; }

    /// <summary>
    /// Connection status (<c>active</c>, <c>error</c>, or <c>disconnected</c>).
    /// </summary>
    [Column]
    public string Status { get; init; } = BankConnectionStatuses.Active;

    /// <summary>
    /// Optional error message recorded during the most recent failed sync attempt.
    /// </summary>
    [Column]
    public string? LastError { get; init; }

    /// <summary>
    /// UTC timestamp when the connection record was last updated.
    /// </summary>
    [Column]
    public DateTimeOffset UpdatedAt { get; init; }
}
