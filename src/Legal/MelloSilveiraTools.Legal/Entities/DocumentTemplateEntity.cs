using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a reusable legal document template persisted in the <c>document_templates</c> table.
/// </summary>
[Table("document_templates")]
public record DocumentTemplateEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="DocumentTemplateEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public DocumentTemplateEntity()
    {
        Title = string.Empty;
        Content = string.Empty;
    }

    /// <summary>
    /// Template display title.
    /// </summary>
    [Column]
    public required string Title { get; init; }

    /// <summary>
    /// Template category constrained by <c>ck_document_templates_category</c>.
    /// </summary>
    [Column]
    public string Category { get; init; } = "outro";

    /// <summary>
    /// Optional legal practice area.
    /// </summary>
    [Column]
    public string? PracticeArea { get; init; }

    /// <summary>
    /// Template body markup/content.
    /// </summary>
    [Column]
    public required string Content { get; init; }

    /// <summary>
    /// Sequential template version number.
    /// </summary>
    [Column]
    public int Version { get; init; } = 1;

    /// <summary>
    /// Indicates whether the template is active for new documents.
    /// </summary>
    [Column]
    public bool Active { get; init; } = true;

    /// <summary>
    /// Optional author user identifier.
    /// </summary>
    [Column]
    public long? CreatedByUserId { get; init; }

    /// <summary>
    /// UTC timestamp of the last update.
    /// </summary>
    [Column]
    public DateTimeOffset UpdatedAt { get; init; }
}
