using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

namespace MelloSilveiraTools.Legal.Training.Entities;

/// <summary>
/// Represents a user study session progress record persisted in the <c>user_progress</c> table.
/// </summary>
[Table("user_progress")]
public record UserProgressEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Learner user identifier (<c>users.id</c>).
    /// </summary>
    [Column]
    public long UserId { get; init; }

    /// <summary>
    /// UTC timestamp when the study session occurred.
    /// </summary>
    [Column]
    public DateTimeOffset SessionDate { get; init; }

    /// <summary>
    /// Optional associated exam contest identifier (<c>exam_contests.id</c>).
    /// </summary>
    [Column]
    public long? ExamContestId { get; init; }

    /// <summary>
    /// Total questions answered during the session.
    /// </summary>
    [Column]
    public int QuestionsAnswered { get; init; }

    /// <summary>
    /// Total questions answered correctly during the session.
    /// </summary>
    [Column]
    public int QuestionsCorrect { get; init; }

    /// <summary>
    /// Experience points earned during the session.
    /// </summary>
    [Column]
    public int XpEarned { get; init; }

    /// <summary>
    /// Active study duration in seconds.
    /// </summary>
    [Column]
    public int TimeSpentSeconds { get; init; }

    /// <summary>
    /// Optional subject focus of the session.
    /// </summary>
    [Column]
    public string? Subject { get; init; }

    /// <summary>
    /// Optional JSON array of answered question identifiers.
    /// </summary>
    [Column]
    public string? QuestionIdsJson { get; init; }

    /// <summary>
    /// Optional JSON array of submitted answer entries.
    /// </summary>
    [Column]
    public string? AnswersGivenJson { get; init; }
}
