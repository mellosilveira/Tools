namespace MelloSilveiraTools.Legal.Models;

/// <summary>
/// Normalized read projection combining <c>documents</c> with joined client name and case title.
/// </summary>
public sealed record DocumentReadDto
{
    /// <summary>Document primary identifier.</summary>
    public long Id { get; init; }

    /// <summary>UTC creation timestamp.</summary>
    public DateTimeOffset CreationTimestamp { get; init; }

    /// <summary>Owning company tenant identifier.</summary>
    public long CompanyId { get; init; }

    /// <summary>Document title.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Optional document description.</summary>
    public string? Description { get; init; }

    /// <summary>Document category.</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>Confidentiality tier.</summary>
    public string Confidentiality { get; init; } = string.Empty;

    /// <summary>Review/lifecycle status.</summary>
    public string Status { get; init; } = string.Empty;

    /// <summary>Optional associated client identifier.</summary>
    public long? ClientId { get; init; }

    /// <summary>Joined display name of the associated client.</summary>
    public string? ClientName { get; init; }

    /// <summary>Optional associated legal case identifier.</summary>
    public long? CaseId { get; init; }

    /// <summary>Joined title of the associated legal case.</summary>
    public string? CaseTitle { get; init; }

    /// <summary>Optional backing storage entry metadata identifier.</summary>
    public long? StorageEntryId { get; init; }

    /// <summary>Optional direct file URL.</summary>
    public string? FileUrl { get; init; }

    /// <summary>Optional original file name.</summary>
    public string? FileName { get; init; }

    /// <summary>Optional JSON array of string tags.</summary>
    public string? TagsJson { get; init; }

    /// <summary>Optional expiration date.</summary>
    public DateOnly? ExpiryDate { get; init; }

    /// <summary>Optional responsible user identifier.</summary>
    public long? ResponsibleUserId { get; init; }

    /// <summary>Optional creator user identifier.</summary>
    public long? CreatedByUserId { get; init; }

    /// <summary>Indicates whether the document is visible in the client portal.</summary>
    public bool VisibleInPortal { get; init; }

    /// <summary>Indicates whether the document was uploaded by a client.</summary>
    public bool UploadedByClient { get; init; }

    /// <summary>Indicates whether the document is logically deleted.</summary>
    public bool IsDeleted { get; init; }

    /// <summary>UTC soft-deletion timestamp when deleted.</summary>
    public DateTimeOffset? DeletedAt { get; init; }
}
