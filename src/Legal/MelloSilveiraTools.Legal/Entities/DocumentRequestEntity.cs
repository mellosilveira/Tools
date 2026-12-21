using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a document upload request sent to a client persisted in the <c>document_requests</c> table.
/// </summary>
[Table("document_requests")]
public record DocumentRequestEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="DocumentRequestEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public DocumentRequestEntity()
    {
        Title = string.Empty;
    }

    /// <summary>
    /// Target client identifier (<c>clients.id</c>).
    /// </summary>
    [Column]
    public long ClientId { get; init; }

    /// <summary>
    /// Optional associated legal case identifier (<c>legal_cases.id</c>).
    /// </summary>
    [Column]
    public long? CaseId { get; init; }

    /// <summary>
    /// Requested document title.
    /// </summary>
    [Column]
    public required string Title { get; init; }

    /// <summary>
    /// Optional upload instructions shown to the client.
    /// </summary>
    [Column]
    public string? Instructions { get; init; }

    /// <summary>
    /// Optional target submission date.
    /// </summary>
    [Column]
    public DateOnly? DueDate { get; init; }

    /// <summary>
    /// Request workflow status (<c>pendente</c>, <c>enviado_cliente</c>, <c>aprovado</c>, or <c>recusado</c>).
    /// </summary>
    [Column]
    public string Status { get; init; } = "pendente";

    /// <summary>
    /// Optional vault document identifier created by the client upload (<c>documents.id</c>).
    /// </summary>
    [Column]
    public long? UploadedDocumentId { get; init; }

    /// <summary>
    /// Optional original file name uploaded by the client.
    /// </summary>
    [Column]
    public string? UploadedFileName { get; init; }

    /// <summary>
    /// Optional staff review notes.
    /// </summary>
    [Column]
    public string? ReviewNotes { get; init; }

    /// <summary>
    /// Optional creator user identifier.
    /// </summary>
    [Column]
    public long? CreatedByUserId { get; init; }
}
