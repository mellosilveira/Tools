using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents an internal comment attached to a legal case in the <c>case_comments</c> table.
/// </summary>
[Table("case_comments")]
public record CaseCommentEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="CaseCommentEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public CaseCommentEntity()
    {
        Text = string.Empty;
    }

    /// <summary>
    /// Associated legal case identifier (<c>legal_cases.id</c>).
    /// </summary>
    [Column]
    public long CaseId { get; init; }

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
