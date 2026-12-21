using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Legal.Finance.Constants;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Finance.Entities;

/// <summary>
/// Represents an N:M reconciliation allocation linking a <c>bank_transactions</c> row
/// to a <c>financial_transactions</c> row, persisted in <c>financial_reconciliations</c>.
/// </summary>
[Table("financial_reconciliations")]
public record FinancialReconciliationEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="FinancialReconciliationEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public FinancialReconciliationEntity()
    {
        MatchType = ReconciliationMatchTypes.Manual;
    }

    /// <summary>
    /// Linked bank statement entry identifier (<c>bank_transactions.id</c>).
    /// </summary>
    [Column]
    public long BankTransactionId { get; init; }

    /// <summary>
    /// Linked ledger transaction identifier (<c>financial_transactions.id</c>).
    /// </summary>
    [Column]
    public long FinancialTransactionId { get; init; }

    /// <summary>
    /// Positive monetary amount allocated from the bank transaction to the financial transaction (<c>NUMERIC(18,2)</c>).
    /// </summary>
    [Column]
    public decimal AllocatedAmount { get; init; }

    /// <summary>
    /// Optional cent-exact adjustment amount (<c>NUMERIC(18,2)</c>).
    /// </summary>
    [Column]
    public decimal AdjustmentAmount { get; init; }

    /// <summary>
    /// Optional adjustment reason (<c>juros_multa</c>, <c>tarifa_bancaria</c>, <c>desconto</c>, or <c>pagamento_parcial</c>).
    /// </summary>
    [Column]
    public string? AdjustmentReason { get; init; }

    /// <summary>
    /// Matching mode (<c>auto</c> or <c>manual</c>).
    /// </summary>
    [Column]
    public required string MatchType { get; init; }

    /// <summary>
    /// Optional user identifier who confirmed the reconciliation (<c>users.id</c>).
    /// </summary>
    [Column]
    public long? ReconciledByUserId { get; init; }

    /// <summary>
    /// UTC timestamp when the reconciliation link was created.
    /// </summary>
    [Column]
    public DateTimeOffset ReconciledAt { get; init; }
}
