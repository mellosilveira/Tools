namespace MelloSilveiraTools.Legal.Finance.Models;

/// <summary>
/// Normalized read projection combining <c>time_entries</c> with joined client name, case title, and timekeeper user name.
/// </summary>
public sealed record TimeEntryReadDto
{
    /// <summary>Time entry primary identifier.</summary>
    public long Id { get; init; }

    /// <summary>UTC creation timestamp.</summary>
    public DateTimeOffset CreationTimestamp { get; init; }

    /// <summary>Owning company tenant identifier.</summary>
    public long CompanyId { get; init; }

    /// <summary>Associated legal case identifier.</summary>
    public long CaseId { get; init; }

    /// <summary>Joined title of the associated legal case.</summary>
    public string? CaseTitle { get; init; }

    /// <summary>Optional associated client identifier.</summary>
    public long? ClientId { get; init; }

    /// <summary>Joined display name of the associated client.</summary>
    public string? ClientName { get; init; }

    /// <summary>Timekeeper user identifier.</summary>
    public long UserId { get; init; }

    /// <summary>Joined display name of the timekeeper user.</summary>
    public string? UserName { get; init; }

    /// <summary>Optional linked financial transaction identifier.</summary>
    public long? FinancialTransactionId { get; init; }

    /// <summary>Calendar date on which the work was performed.</summary>
    public DateOnly EntryDate { get; init; }

    /// <summary>Worked duration in whole minutes.</summary>
    public int DurationMinutes { get; init; }

    /// <summary>Worked duration in decimal hours.</summary>
    public decimal Hours { get; init; }

    /// <summary>Optional activity description.</summary>
    public string? Description { get; init; }

    /// <summary>Indicates whether the entry is eligible for billing.</summary>
    public bool IsBillable { get; init; }

    /// <summary>Optional hourly billing rate applied to this entry.</summary>
    public decimal? HourlyRate { get; init; }

    /// <summary>Optional calculated billable amount.</summary>
    public decimal? CalculatedAmount { get; init; }

    /// <summary>Billing lifecycle status.</summary>
    public string BillingStatus { get; init; } = string.Empty;

    /// <summary>Indicates whether the record is logically deleted.</summary>
    public bool IsDeleted { get; init; }

    /// <summary>UTC soft-deletion timestamp when deleted.</summary>
    public DateTimeOffset? DeletedAt { get; init; }
}
