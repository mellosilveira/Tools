using MelloSilveiraTools.Legal.Training.Entities;
using MelloSilveiraTools.Legal.Training.Models;

namespace MelloSilveiraTools.Legal.Services;

/// <summary>
/// Single-round-trip KPI summary payload powering <c>Dashboard.jsx</c>.
/// </summary>
public sealed record LegalDashboardSummaryDto(
    int ActiveCases,
    int ActiveClients,
    int PendingDeadlines,
    int OverdueDeadlines,
    int PendingTasks,
    int NewPublications,
    int DocumentsCount,
    int OpenLeads,
    decimal TotalReceivable,
    decimal TotalOverdue);

/// <summary>
/// Option projection returned alongside <see cref="QuestionReadDto"/> without leaking <c>is_correct</c> when undesired.
/// </summary>
public sealed record QuestionOptionDto(
    long Id,
    long QuestionId,
    string Letter,
    string Text,
    bool IsCorrect);

/// <summary>
/// Joined question read DTO including its exam contest title and ordered options.
/// </summary>
public sealed record QuestionWithOptionsDto(
    QuestionReadDto Question,
    IReadOnlyList<QuestionOptionDto> Options);

/// <summary>
/// Training leaderboard row aggregated from <c>user_progress</c>.
/// </summary>
public readonly record struct TrainingLeaderboardEntryDto(
    long UserId,
    string UserName,
    int TotalXp,
    int TotalAnswered,
    int TotalCorrect,
    decimal AccuracyPercent,
    int TotalTimeSeconds);

/// <summary>
/// Request payload for server-side evaluation of a training session answer.
/// </summary>
public sealed record SubmitTrainingAnswerRequest
{
    /// <summary>Target question identifier.</summary>
    public required long QuestionId { get; init; }

    /// <summary>Selected option identifier for objective questions.</summary>
    public long? SelectedOptionId { get; init; }

    /// <summary>Optional discursive answer text.</summary>
    public string? TextAnswer { get; init; }

    /// <summary>Optional parent exam contest identifier.</summary>
    public long? ExamContestId { get; init; }

    /// <summary>Optional time spent answering the question, in seconds.</summary>
    public int TimeSpentSeconds { get; init; }
}

/// <summary>
/// Server-evaluated training answer outcome persisted to <c>question_answers</c> and <c>user_progress</c>.
/// </summary>
public sealed record SubmitTrainingAnswerResponse(
    long AnswerId,
    long ProgressId,
    long QuestionId,
    bool IsCorrect,
    long? CorrectOptionId,
    string? Explanation,
    int XpEarned);

/// <summary>
/// Single question option item inside a bulk question import payload.
/// </summary>
public sealed record BulkImportOptionItem
{
    /// <summary>Option letter (<c>A</c>–<c>E</c>).</summary>
    public required string Letter { get; init; }

    /// <summary>Option text.</summary>
    public required string Text { get; init; }

    /// <summary>Indicates whether this option is the correct answer.</summary>
    public bool IsCorrect { get; init; }
}

/// <summary>
/// Single question item inside a bulk JSON import payload.
/// </summary>
public sealed record BulkImportQuestionItem
{
    /// <summary>Optional parent exam contest identifier.</summary>
    public long? ExamContestId { get; init; }

    /// <summary>Optional examining board (banca).</summary>
    public string? Banca { get; init; }

    /// <summary>Optional exam year.</summary>
    public int? Year { get; init; }

    /// <summary>Primary legal subject.</summary>
    public required string Subject { get; init; }

    /// <summary>Optional topic.</summary>
    public string? Topic { get; init; }

    /// <summary>Question type (<c>objetiva</c> or <c>discursiva</c>).</summary>
    public string QuestionType { get; init; } = "objetiva";

    /// <summary>Question statement prompt.</summary>
    public required string Statement { get; init; }

    /// <summary>Difficulty tier (<c>fácil</c>, <c>médio</c>, or <c>difícil</c>).</summary>
    public string Difficulty { get; init; } = "médio";

    /// <summary>Optional answer explanation.</summary>
    public string? Explanation { get; init; }

    /// <summary>Optional objective options.</summary>
    public IReadOnlyList<BulkImportOptionItem>? Options { get; init; }

    /// <summary>Optional discursive expected answer rubric.</summary>
    public string? ExpectedAnswer { get; init; }

    /// <summary>Optional JSON array of keywords for discursive rubrics.</summary>
    public string? KeywordsJson { get; init; }
}

/// <summary>
/// Request payload for bulk importing exam training questions and their options in a single transaction.
/// </summary>
public sealed record BulkImportQuestionsRequest
{
    /// <summary>List of questions to import.</summary>
    public required IReadOnlyList<BulkImportQuestionItem> Questions { get; init; }

    /// <summary>When <see langword="true"/> and caller is superuser, inserts as shared catalog (<c>company_id = NULL</c>).</summary>
    public bool SharedCatalog { get; init; }
}

/// <summary>
/// Summary returned by bulk question import.
/// </summary>
public sealed record BulkImportQuestionsResponse(
    int QuestionsImported,
    int OptionsImported,
    IReadOnlyList<long> QuestionIds);

/// <summary>
/// Response payload returned by <c>GET /api/v1/legal/documents/{id}/download-url</c>.
/// </summary>
public sealed record DocumentDownloadUrlResponse(
    long DocumentId,
    string DownloadUrl,
    DateTimeOffset ExpiresAtUtc,
    string? FileName);

/// <summary>
/// Helper type alias documentation reference.
/// </summary>
public static class LegalTrainingDefaults
{
    /// <summary>XP awarded for a correct objective answer.</summary>
    public const int CorrectAnswerXp = 10;

    /// <summary>XP awarded for participating on an answered question.</summary>
    public const int ParticipationXp = 2;

    /// <summary>Ensures <see cref="QuestionOptionEntity"/> namespace reference remains discoverable.</summary>
    public static string DefaultDifficulty => "médio";
}
