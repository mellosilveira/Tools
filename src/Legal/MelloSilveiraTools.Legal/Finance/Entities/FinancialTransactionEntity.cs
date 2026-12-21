using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Finance.Entities;

/// <summary>
/// Represents a financial ledger entry persisted in the <c>financial_transactions</c> table.
/// </summary>
[Table("financial_transactions")]
public record FinancialTransactionEntity : SoftDeletableCompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="FinancialTransactionEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public FinancialTransactionEntity()
    {
        TransactionType = string.Empty;
        Description = string.Empty;
    }

    /// <summary>
    /// Optional associated client identifier (<c>clients.id</c>).
    /// </summary>
    [Column]
    public long? ClientId { get; init; }

    /// <summary>
    /// Optional associated legal case identifier (<c>legal_cases.id</c>).
    /// </summary>
    [Column]
    public long? CaseId { get; init; }

    /// <summary>
    /// Optional associated fee agreement identifier (<c>fee_agreements.id</c>).
    /// </summary>
    [Column]
    public long? FeeAgreementId { get; init; }

    /// <summary>
    /// Transaction category constrained by <c>ck_financial_transactions_type</c>.
    /// </summary>
    [Column]
    public required string TransactionType { get; init; }

    /// <summary>
    /// Optional accounting sub-category label.
    /// </summary>
    [Column]
    public string? Category { get; init; }

    /// <summary>
    /// Ledger entry description.
    /// </summary>
    [Column]
    public required string Description { get; init; }

    /// <summary>
    /// Monetary amount.
    /// </summary>
    [Column]
    public decimal Amount { get; init; }

    /// <summary>
    /// Optional payment due date.
    /// </summary>
    [Column]
    public DateOnly? DueDate { get; init; }

    /// <summary>
    /// Optional UTC timestamp when payment was settled.
    /// </summary>
    [Column]
    public DateTimeOffset? PaidAt { get; init; }

    /// <summary>
    /// Optional payment method (<c>pix</c>, <c>boleto</c>, <c>transferencia</c>, <c>cartao</c>, <c>dinheiro</c>, or <c>outro</c>).
    /// </summary>
    [Column]
    public string? PaymentMethod { get; init; }

    /// <summary>
    /// Settlement status (<c>pendente</c>, <c>pago</c>, <c>atrasado</c>, or <c>cancelado</c>).
    /// </summary>
    [Column]
    public string Status { get; init; } = "pendente";

    /// <summary>
    /// Indicates whether the expense is reimbursable by the client.
    /// </summary>
    [Column]
    public bool IsReimbursable { get; init; }

    /// <summary>
    /// Optional vault document identifier holding the receipt (<c>documents.id</c>).
    /// </summary>
    [Column]
    public long? ReceiptDocumentId { get; init; }

    /// <summary>
    /// Optional storage entry metadata identifier holding the receipt (<c>storage_entry_metadata.id</c>).
    /// </summary>
    [Column]
    public long? ReceiptStorageEntryId { get; init; }

    /// <summary>
    /// Optional creator user identifier.
    /// </summary>
    [Column]
    public long? CreatedByUserId { get; init; }

    /// <summary>
    /// Optional external charge identifier emitted by a payment provider (e.g., Pagar.me charge ID).
    /// </summary>
    [Column]
    public string? ExternalChargeId { get; init; }

    /// <summary>
    /// Optional payment provider key associated with the emitted charge (e.g., <c>pagarme</c>).
    /// </summary>
    [Column]
    public string? PaymentProvider { get; init; }

    /// <summary>
    /// Optional hosted payment link URL returned by the payment provider.
    /// </summary>
    [Column]
    public string? PaymentLinkUrl { get; init; }

    /// <summary>
    /// Optional PIX QR code image URL or Base64 payload returned by the payment provider.
    /// </summary>
    [Column]
    public string? PixQrCode { get; init; }

    /// <summary>
    /// Optional PIX copy-and-paste EMV payload returned by the payment provider.
    /// </summary>
    [Column]
    public string? PixCopyPaste { get; init; }

    /// <summary>
    /// Optional boleto digitable line / barcode returned by the payment provider.
    /// </summary>
    [Column]
    public string? BoletoBarcode { get; init; }

    /// <summary>
    /// Optional boleto PDF/HTML URL returned by the payment provider.
    /// </summary>
    [Column]
    public string? BoletoUrl { get; init; }
}
