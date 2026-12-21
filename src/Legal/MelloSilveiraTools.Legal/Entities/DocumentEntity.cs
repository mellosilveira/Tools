using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a vaulted legal document persisted in the <c>documents</c> table.
/// </summary>
[Table("documents")]
public record DocumentEntity : SoftDeletableCompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="DocumentEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public DocumentEntity()
    {
        Title = string.Empty;
        Category = string.Empty;
    }

    /// <summary>
    /// Document title.
    /// </summary>
    [Column]
    public required string Title { get; init; }

    /// <summary>
    /// Optional document description.
    /// </summary>
    [Column]
    public string? Description { get; init; }

    /// <summary>
    /// Document category constrained by <c>ck_documents_category</c>.
    /// </summary>
    [Column]
    public required string Category { get; init; }

    /// <summary>
    /// Confidentiality tier (<c>público</c>, <c>interno</c>, <c>confidencial</c>, or <c>restrito</c>).
    /// </summary>
    [Column]
    public string Confidentiality { get; init; } = "interno";

    /// <summary>
    /// Review/lifecycle status (<c>rascunho</c>, <c>em_revisão</c>, <c>aprovado</c>, <c>arquivado</c>, or <c>expirado</c>).
    /// </summary>
    [Column]
    public string Status { get; init; } = "rascunho";

    /// <summary>
    /// Optional associated client identifier.
    /// </summary>
    [Column]
    public long? ClientId { get; init; }

    /// <summary>
    /// Optional associated legal case identifier.
    /// </summary>
    [Column]
    public long? CaseId { get; init; }

    /// <summary>
    /// Optional backing storage entry metadata identifier (<c>storage_entry_metadata.id</c>).
    /// </summary>
    [Column]
    public long? StorageEntryId { get; init; }

    /// <summary>
    /// Optional direct file URL.
    /// </summary>
    [Column]
    public string? FileUrl { get; init; }

    /// <summary>
    /// Optional original file name.
    /// </summary>
    [Column]
    public string? FileName { get; init; }

    /// <summary>
    /// Optional JSON array of string tags.
    /// </summary>
    [Column]
    public string? TagsJson { get; init; }

    /// <summary>
    /// Optional expiration date.
    /// </summary>
    [Column]
    public DateOnly? ExpiryDate { get; init; }

    /// <summary>
    /// Optional responsible user identifier.
    /// </summary>
    [Column]
    public long? ResponsibleUserId { get; init; }

    /// <summary>
    /// Optional creator user identifier.
    /// </summary>
    [Column]
    public long? CreatedByUserId { get; init; }

    /// <summary>
    /// Indicates whether the document is visible in the client portal.
    /// </summary>
    [Column]
    public bool VisibleInPortal { get; init; }

    /// <summary>
    /// Indicates whether the document was uploaded by a client.
    /// </summary>
    [Column]
    public bool UploadedByClient { get; init; }
}
