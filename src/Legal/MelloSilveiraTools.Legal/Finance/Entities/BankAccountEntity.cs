using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Legal.Finance.Constants;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Finance.Entities;

/// <summary>
/// Represents a logical tenant bank account persisted in the <c>bank_accounts</c> table.
/// </summary>
[Table("bank_accounts")]
public record BankAccountEntity : SoftDeletableCompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="BankAccountEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public BankAccountEntity()
    {
        InstitutionName = string.Empty;
        Provider = BankProviders.Ofx;
        AccountLabel = string.Empty;
    }

    /// <summary>
    /// Financial institution display name.
    /// </summary>
    [Column]
    public required string InstitutionName { get; init; }

    /// <summary>
    /// Banking provider identifier (<c>ofx</c>, <c>stone</c>, <c>open_finance</c>, or <c>manual</c>).
    /// </summary>
    [Column]
    public required string Provider { get; init; }

    /// <summary>
    /// Optional provider-assigned account identifier.
    /// </summary>
    [Column]
    public string? ExternalAccountId { get; init; }

    /// <summary>
    /// Human-readable label identifying the account inside the tenant workspace.
    /// </summary>
    [Column]
    public required string AccountLabel { get; init; }

    /// <summary>
    /// Latest known ledger balance (<c>NUMERIC(18,2)</c>).
    /// </summary>
    [Column]
    public decimal CurrentBalance { get; init; }

    /// <summary>
    /// Optional provider pagination or sync cursor from the last successful statement sync.
    /// </summary>
    [Column]
    public string? SyncCursor { get; init; }

    /// <summary>
    /// Optional UTC timestamp of the last successful balance or statement synchronization.
    /// </summary>
    [Column]
    public DateTimeOffset? LastSyncedAt { get; init; }

    /// <summary>
    /// Indicates whether the bank account is active for synchronization and selection.
    /// </summary>
    [Column]
    public bool IsActive { get; init; } = true;
}
