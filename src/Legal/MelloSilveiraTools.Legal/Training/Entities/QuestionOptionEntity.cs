using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Training.Entities;

/// <summary>
/// Represents an answer choice for an objective question persisted in the <c>question_options</c> table.
/// Inherits <see cref="EntityBase"/> because <see cref="CompanyId"/> is nullable (<see langword="null"/> denotes shared content).
/// </summary>
[Table("question_options")]
public record QuestionOptionEntity : EntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="QuestionOptionEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public QuestionOptionEntity()
    {
        Letter = string.Empty;
        Text = string.Empty;
    }

    /// <summary>
    /// Owning company identifier, or <see langword="null"/> for shared catalog content.
    /// </summary>
    [Column]
    public long? CompanyId { get; init; }

    /// <summary>
    /// Owning question identifier (<c>questions.id</c>).
    /// </summary>
    [Column]
    public long QuestionId { get; init; }

    /// <summary>
    /// Choice letter (<c>A</c>, <c>B</c>, <c>C</c>, <c>D</c>, or <c>E</c>).
    /// </summary>
    [Column]
    public required string Letter { get; init; }

    /// <summary>
    /// Option body text.
    /// </summary>
    [Column]
    public required string Text { get; init; }

    /// <summary>
    /// Indicates whether this choice is the correct answer.
    /// </summary>
    [Column]
    public bool IsCorrect { get; init; }
}
