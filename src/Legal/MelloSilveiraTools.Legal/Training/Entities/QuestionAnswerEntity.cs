using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

namespace MelloSilveiraTools.Legal.Training.Entities;

/// <summary>
/// Represents a discursive rubric or recorded answer selection persisted in the <c>question_answers</c> table.
/// Inherits <see cref="EntityBase"/> because <see cref="CompanyId"/> is nullable (<see langword="null"/> denotes shared content).
/// </summary>
[Table("question_answers")]
public record QuestionAnswerEntity : EntityBase
{
    /// <summary>
    /// Owning company identifier, or <see langword="null"/> for shared catalog content.
    /// </summary>
    [Column]
    public long? CompanyId { get; init; }

    /// <summary>
    /// Associated question identifier (<c>questions.id</c>).
    /// </summary>
    [Column]
    public long QuestionId { get; init; }

    /// <summary>
    /// Optional selected objective option identifier (<c>question_options.id</c>).
    /// </summary>
    [Column]
    public long? SelectedOptionId { get; init; }

    /// <summary>
    /// Optional responding user identifier (<c>users.id</c>).
    /// </summary>
    [Column]
    public long? UserId { get; init; }

    /// <summary>
    /// Optional expected discursive answer text.
    /// </summary>
    [Column]
    public string? ExpectedAnswer { get; init; }

    /// <summary>
    /// Optional JSON array of rubric keyword strings.
    /// </summary>
    [Column]
    public string? KeywordsJson { get; init; }

    /// <summary>
    /// Maximum rubric score for the answer (defaults to <c>10.00</c>).
    /// </summary>
    [Column]
    public decimal MaxScore { get; init; } = 10.00m;

    /// <summary>
    /// Optional grading or study notes.
    /// </summary>
    [Column]
    public string? Notes { get; init; }
}
