namespace MelloSilveiraTools.Legal.Integrations.Djen;

/// <summary>
/// Query filters sent to the official CNJ DJEN communications API.
/// </summary>
public sealed record DjenQueryRequest
{
    /// <summary>Optional OAB registration number (digits only or formatted).</summary>
    public string? OabNumber { get; init; }

    /// <summary>Optional two-letter OAB state section (required when <see cref="OabNumber"/> is supplied).</summary>
    public string? OabUf { get; init; }

    /// <summary>Optional lawsuit CNJ number.</summary>
    public string? CnjNumber { get; init; }

    /// <summary>Optional inclusive availability start date.</summary>
    public DateOnly? StartDate { get; init; }

    /// <summary>Optional inclusive availability end date.</summary>
    public DateOnly? EndDate { get; init; }

    /// <summary>Optional page size (clamped between 1 and 100).</summary>
    public int? ItemsPerPage { get; init; }

    /// <summary>Optional 1-based page number.</summary>
    public int? Page { get; init; }
}

/// <summary>
/// Normalized official publication entry returned by DJEN.
/// </summary>
public sealed record DjenPublicationItem(
    string ExternalId,
    string? CnjNumber,
    string? CnjDigits,
    string? CourtAcronym,
    string CommunicationType,
    DateOnly? AvailableDate,
    string ContentText,
    string? RawSourceUrl,
    string? LawyerName,
    string? CourtUnit,
    string? ClassName);

/// <summary>
/// Paged response returned by <c>IDjenSyncService.QueryAsync</c>.
/// </summary>
public sealed record DjenQueryResponse(
    IReadOnlyList<DjenPublicationItem> Items,
    int Total,
    int Page,
    bool HasMore);

/// <summary>
/// Synchronization summary produced after syncing one or more monitored OAB registrations.
/// </summary>
public readonly record struct DjenSyncSummary(
    int OabsProcessed,
    int PublicationsFetched,
    int PublicationsInserted,
    int PublicationsSkipped);
