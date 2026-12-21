namespace MelloSilveiraTools.Legal.Finance.Models;

/// <summary>
/// Normalized read projection combining <c>financial_transactions</c> with joined client, case, and fee agreement titles.
/// </summary>
public sealed record FinancialTransactionReadDto
{
    /// <summary>Transaction primary identifier.</summary>
    public long Id { get; init; }

    /// <summary>UTC creation timestamp.</summary>
    public DateTimeOffset CreationTimestamp { get; init; }

    /// <summary>Owning company tenant identifier.</summary>
    public long CompanyId { get; init; }

    /// <summary>Optional associated client identifier.</summary>
    public long? ClientId { get; init; }

    /// <summary>Joined display name of the associated client.</summary>
    public string? ClientName { get; init; }

    /// <summary>Optional associated legal case identifier.</summary>
    public long? CaseId { get; init; }

    /// <summary>Joined title of the associated legal case.</summary>
    public string? CaseTitle { get; init; }

    /// <summary>Optional associated fee agreement identifier.</summary>
    public long? FeeAgreementId { get; init; }

    /// <summary>Joined title of the associated fee agreement.</summary>
    public string? AgreementTitle { get; init; }

    /// <summary>Transaction category.</summary>
    public string TransactionType { get; init; } = string.Empty;

    /// <summary>Optional accounting sub-category label.</summary>
    public string? Category { get; init; }

    /// <summary>Ledger entry description.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Monetary amount.</summary>
    public decimal Amount { get; init; }

    /// <summary>Optional payment due date.</summary>
    public DateOnly? DueDate { get; init; }

    /// <summary>Optional UTC timestamp when payment was settled.</summary>
    public DateTimeOffset? PaidAt { get; init; }

    /// <summary>Optional payment method.</summary>
    public string? PaymentMethod { get; init; }

    /// <summary>Settlement status.</summary>
    public string Status { get; init; } = string.Empty;

    /// <summary>Indicates whether the expense is reimbursable by the client.</summary>
    public bool IsReimbursable { get; init; }

    /// <summary>Optional vault document identifier holding the receipt.</summary>
    public long? ReceiptDocumentId { get; init; }

    /// <summary>Optional storage entry metadata identifier holding the receipt.</summary>
    public long? ReceiptStorageEntryId { get; init; }

    /// <summary>Optional creator user identifier.</summary>
    public long? CreatedByUserId { get; init; }

    /// <summary>Indicates whether the record is logically deleted.</summary>
    public bool IsDeleted { get; init; }

    /// <summary>UTC soft-deletion timestamp when deleted.</summary>
    public DateTimeOffset? DeletedAt { get; init; }
}
