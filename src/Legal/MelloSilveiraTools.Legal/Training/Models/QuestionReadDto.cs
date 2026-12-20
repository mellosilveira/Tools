namespace MelloSilveiraTools.Legal.Training.Models;

/// <summary>
/// Normalized read projection combining <c>questions</c> with its optional parent exam contest name.
/// </summary>
public sealed record QuestionReadDto
{
    /// <summary>Question primary identifier.</summary>
    public long Id { get; init; }

    /// <summary>Owning company identifier, or <see langword="null"/> for shared catalog content.</summary>
    public long? CompanyId { get; init; }

    /// <summary>Optional parent exam contest identifier.</summary>
    public long? ExamContestId { get; init; }

    /// <summary>Joined display name of the parent exam contest.</summary>
    public string? ExamContestName { get; init; }

    /// <summary>Optional examining board (banca).</summary>
    public string? Banca { get; init; }

    /// <summary>Optional exam year.</summary>
    public int? Year { get; init; }

    /// <summary>Primary legal subject.</summary>
    public string Subject { get; init; } = string.Empty;

    /// <summary>Optional specific topic.</summary>
    public string? Topic { get; init; }

    /// <summary>Question format (<c>objetiva</c> or <c>discursiva</c>).</summary>
    public string QuestionType { get; init; } = string.Empty;

    /// <summary>Question prompt text.</summary>
    public string Statement { get; init; } = string.Empty;

    /// <summary>Difficulty tier.</summary>
    public string Difficulty { get; init; } = string.Empty;

    /// <summary>Optional answer explanation.</summary>
    public string? Explanation { get; init; }

    /// <summary>Indicates whether the question is active.</summary>
    public bool IsActive { get; init; }
}
