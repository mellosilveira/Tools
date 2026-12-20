using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Training.Entities;

/// <summary>
/// Represents an objective or discursive study question persisted in the <c>questions</c> table.
/// Inherits <see cref="EntityBase"/> because <see cref="CompanyId"/> is nullable (<see langword="null"/> denotes shared content).
/// </summary>
[Table("questions")]
public record QuestionEntity : EntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="QuestionEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public QuestionEntity()
    {
        Subject = string.Empty;
        QuestionType = string.Empty;
        Statement = string.Empty;
    }

    /// <summary>
    /// Owning company identifier, or <see langword="null"/> for shared catalog content.
    /// </summary>
    [Column]
    public long? CompanyId { get; init; }

    /// <summary>
    /// Optional parent exam contest identifier (<c>exam_contests.id</c>).
    /// </summary>
    [Column]
    public long? ExamContestId { get; init; }

    /// <summary>
    /// Optional examining board (banca).
    /// </summary>
    [Column]
    public string? Banca { get; init; }

    /// <summary>
    /// Optional exam year.
    /// </summary>
    [Column]
    public int? Year { get; init; }

    /// <summary>
    /// Primary legal subject.
    /// </summary>
    [Column]
    public required string Subject { get; init; }

    /// <summary>
    /// Optional specific topic within <see cref="Subject"/>.
    /// </summary>
    [Column]
    public string? Topic { get; init; }

    /// <summary>
    /// Question format (<c>objetiva</c> or <c>discursiva</c>).
    /// </summary>
    [Column]
    public required string QuestionType { get; init; }

    /// <summary>
    /// Question prompt/statement text.
    /// </summary>
    [Column]
    public required string Statement { get; init; }

    /// <summary>
    /// Difficulty tier (<c>fácil</c>, <c>médio</c>, or <c>difícil</c>).
    /// </summary>
    [Column]
    public string Difficulty { get; init; } = "médio";

    /// <summary>
    /// Optional answer rationale/explanation.
    /// </summary>
    [Column]
    public string? Explanation { get; init; }

    /// <summary>
    /// Indicates whether the question is active.
    /// </summary>
    [Column]
    public bool IsActive { get; init; } = true;
}
