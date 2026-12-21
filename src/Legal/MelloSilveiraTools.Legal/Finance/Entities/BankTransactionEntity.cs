using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Legal.Finance.Constants;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Finance.Entities;

/// <summary>
/// Represents an immutable append-only bank statement entry persisted in the <c>bank_transactions</c> table.
/// </summary>
[Table("bank_transactions")]
public record BankTransactionEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="BankTransactionEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public BankTransactionEntity()
    {
        ExternalTransactionId = string.Empty;
        Direction = BankTransactionDirections.Credit;
    }

    /// <summary>
    /// Owning bank account identifier (<c>bank_accounts.id</c>).
    /// </summary>
    [Column]
    public long BankAccountId { get; init; }

    /// <summary>
    /// Provider or OFX unique transaction identifier (<c>FITID</c>). Unique per <see cref="BankAccountId"/>.
    /// </summary>
    [Column]
    public required string ExternalTransactionId { get; init; }

    /// <summary>
    /// UTC timestamp when the bank movement occurred or posted.
    /// </summary>
    [Column]
    public DateTimeOffset OccurredAt { get; init; }

    /// <summary>
    /// Absolute monetary value (<c>NUMERIC(18,2)</c>). Direction is specified by <see cref="Direction"/>.
    /// </summary>
    [Column]
    public decimal Amount { get; init; }

    /// <summary>
    /// Movement direction (<c>credit</c> or <c>debit</c>).
    /// </summary>
    [Column]
    public required string Direction { get; init; }

    /// <summary>
    /// Optional payment rail (<c>pix</c>, <c>ted</c>, <c>doc</c>, <c>boleto</c>, <c>card</c>, <c>internal</c>, <c>ofx</c>, or <c>other</c>).
    /// </summary>
    [Column]
    public string? PaymentRail { get; init; }

    /// <summary>
    /// Optional counterparty name from the bank statement or webhook payload.
    /// </summary>
    [Column]
    public string? CounterpartyName { get; init; }

    /// <summary>
    /// Optional counterparty CPF/CNPJ document digits from the bank statement or webhook payload.
    /// </summary>
    [Column]
    public string? CounterpartyDocument { get; init; }

    /// <summary>
    /// Optional statement memo or description.
    /// </summary>
    [Column]
    public string? Description { get; init; }

    /// <summary>
    /// Optional linked external charge identifier enabling exact auto-reconciliation.
    /// </summary>
    [Column]
    public string? ExternalChargeId { get; init; }

    /// <summary>
    /// Optional raw JSON payload captured from the banking provider or OFX parser.
    /// </summary>
    [Column]
    public string? RawPayloadJson { get; init; }

    /// <summary>
    /// Reconciliation status (<c>pending</c>, <c>reconciled</c>, <c>ignored</c>, or <c>partial</c>).
    /// </summary>
    [Column]
    public string ReconciliationStatus { get; init; } = ReconciliationStatuses.Pending;
}
