using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Training.Entities;

/// <summary>
/// Represents an exam contest or practice test persisted in the <c>exam_contests</c> table.
/// Inherits <see cref="EntityBase"/> because <see cref="CompanyId"/> is nullable (<see langword="null"/> denotes shared content).
/// </summary>
[Table("exam_contests")]
public record ExamContestEntity : EntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="ExamContestEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public ExamContestEntity()
    {
        Name = string.Empty;
        Type = string.Empty;
    }

    /// <summary>
    /// Owning company identifier, or <see langword="null"/> for shared catalog content.
    /// </summary>
    [Column]
    public long? CompanyId { get; init; }

    /// <summary>
    /// Display name of the exam contest.
    /// </summary>
    [Column]
    public required string Name { get; init; }

    /// <summary>
    /// Exam category (<c>concurso</c>, <c>oab</c>, <c>enem</c>, <c>vestibular</c>, <c>simulado</c>, or <c>outro</c>).
    /// </summary>
    [Column]
    public required string Type { get; init; }

    /// <summary>
    /// Optional sponsoring organization.
    /// </summary>
    [Column]
    public string? Organization { get; init; }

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
    /// Optional exam description.
    /// </summary>
    [Column]
    public string? Description { get; init; }

    /// <summary>
    /// Optional broad subject area.
    /// </summary>
    [Column]
    public string? SubjectArea { get; init; }

    /// <summary>
    /// Indicates whether the exam contest is active.
    /// </summary>
    [Column]
    public bool IsActive { get; init; } = true;
}
