namespace MelloSilveiraTools.Legal.Models;

/// <summary>
/// Normalized read projection combining <c>legal_cases</c> with joined client and responsible user display names.
/// </summary>
public sealed record LegalCaseReadDto
{
    /// <summary>Case primary identifier.</summary>
    public long Id { get; init; }

    /// <summary>UTC creation timestamp.</summary>
    public DateTimeOffset CreationTimestamp { get; init; }

    /// <summary>Owning company tenant identifier.</summary>
    public long CompanyId { get; init; }

    /// <summary>Owning client identifier.</summary>
    public long ClientId { get; init; }

    /// <summary>Joined display name of the owning client.</summary>
    public string? ClientName { get; init; }

    /// <summary>Display title of the legal case.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Case classification.</summary>
    public string CaseType { get; init; } = string.Empty;

    /// <summary>Optional unified CNJ lawsuit number.</summary>
    public string? CnjNumber { get; init; }

    /// <summary>Legal practice area.</summary>
    public string PracticeArea { get; init; } = string.Empty;

    /// <summary>Optional court or administrative body.</summary>
    public string? CourtOrOrgan { get; init; }

    /// <summary>Optional opposing party name.</summary>
    public string? OpposingParty { get; init; }

    /// <summary>Optional financial value assigned to the case.</summary>
    public decimal? CaseValue { get; init; }

    /// <summary>Case lifecycle status.</summary>
    public string Status { get; init; } = string.Empty;

    /// <summary>Legal risk assessment tier.</summary>
    public string RiskLevel { get; init; } = string.Empty;

    /// <summary>Optional accounting provision value.</summary>
    public decimal? ProvisionedValue { get; init; }

    /// <summary>Outcome classification.</summary>
    public string OutcomeStatus { get; init; } = string.Empty;

    /// <summary>Confidentiality tier.</summary>
    public string ConfidentialityLevel { get; init; } = string.Empty;

    /// <summary>Optional responsible user identifier.</summary>
    public long? ResponsibleUserId { get; init; }

    /// <summary>Joined display name of the responsible user.</summary>
    public string? ResponsibleUserName { get; init; }

    /// <summary>Optional internal case description.</summary>
    public string? Description { get; init; }

    /// <summary>Indicates whether the case is exposed in the client portal.</summary>
    public bool VisibleInPortal { get; init; }

    /// <summary>Optional plain-language summary rendered in the client portal.</summary>
    public string? ClientFriendlySummary { get; init; }

    /// <summary>Indicates whether the case is logically deleted.</summary>
    public bool IsDeleted { get; init; }

    /// <summary>UTC soft-deletion timestamp when deleted.</summary>
    public DateTimeOffset? DeletedAt { get; init; }
}
