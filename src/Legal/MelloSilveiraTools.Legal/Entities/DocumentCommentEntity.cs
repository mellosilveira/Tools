using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a comment attached to a vaulted document persisted in the <c>document_comments</c> table.
/// </summary>
[Table("document_comments")]
public record DocumentCommentEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="DocumentCommentEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public DocumentCommentEntity()
    {
        Text = string.Empty;
    }

    /// <summary>
    /// Associated document identifier (<c>documents.id</c>).
    /// </summary>
    [Column]
    public long DocumentId { get; init; }

    /// <summary>
    /// Comment body text.
    /// </summary>
    [Column]
    public required string Text { get; init; }

    /// <summary>
    /// Author user identifier (<c>users.id</c>).
    /// </summary>
    [Column]
    public long UserId { get; init; }
}
