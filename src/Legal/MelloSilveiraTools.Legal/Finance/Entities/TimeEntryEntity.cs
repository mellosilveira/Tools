using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

namespace MelloSilveiraTools.Legal.Finance.Entities;

/// <summary>
/// Represents a billable or non-billable timesheet entry persisted in the <c>time_entries</c> table.
/// </summary>
[Table("time_entries")]
public record TimeEntryEntity : SoftDeletableCompanyScopedEntityBase
{
    /// <summary>
    /// Associated legal case identifier (<c>legal_cases.id</c>).
    /// </summary>
    [Column]
    public long CaseId { get; init; }

    /// <summary>
    /// Optional associated client identifier (<c>clients.id</c>).
    /// </summary>
    [Column]
    public long? ClientId { get; init; }

    /// <summary>
    /// Timekeeper user identifier (<c>users.id</c>).
    /// </summary>
    [Column]
    public long UserId { get; init; }

    /// <summary>
    /// Optional financial transaction generated when this entry is billed (<c>financial_transactions.id</c>).
    /// </summary>
    [Column]
    public long? FinancialTransactionId { get; init; }

    /// <summary>
    /// Calendar date on which the work was performed.
    /// </summary>
    [Column]
    public DateOnly EntryDate { get; init; }

    /// <summary>
    /// Worked duration in whole minutes.
    /// </summary>
    [Column]
    public int DurationMinutes { get; init; }

    /// <summary>
    /// Worked duration in decimal hours.
    /// </summary>
    [Column]
    public decimal Hours { get; init; }

    /// <summary>
    /// Optional activity description.
    /// </summary>
    [Column]
    public string? Description { get; init; }

    /// <summary>
    /// Indicates whether the entry is eligible for billing.
    /// </summary>
    [Column]
    public bool IsBillable { get; init; } = true;

    /// <summary>
    /// Optional hourly billing rate applied to this entry.
    /// </summary>
    [Column]
    public decimal? HourlyRate { get; init; }

    /// <summary>
    /// Optional calculated billable amount.
    /// </summary>
    [Column]
    public decimal? CalculatedAmount { get; init; }

    /// <summary>
    /// Billing lifecycle status (<c>nao_faturado</c>, <c>faturado</c>, or <c>nao_cobravel</c>).
    /// </summary>
    [Column]
    public string BillingStatus { get; init; } = "nao_faturado";
}
