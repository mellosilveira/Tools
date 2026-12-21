using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents an operational task persisted in the <c>case_tasks</c> table.
/// </summary>
[Table("case_tasks")]
public record CaseTaskEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="CaseTaskEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public CaseTaskEntity()
    {
        Title = string.Empty;
    }

    /// <summary>
    /// Optional associated legal case identifier.
    /// </summary>
    [Column]
    public long? CaseId { get; init; }

    /// <summary>
    /// Optional associated client identifier.
    /// </summary>
    [Column]
    public long? ClientId { get; init; }

    /// <summary>
    /// Task title.
    /// </summary>
    [Column]
    public required string Title { get; init; }

    /// <summary>
    /// Optional task instructions or description.
    /// </summary>
    [Column]
    public string? Description { get; init; }

    /// <summary>
    /// Task category (<c>peticao</c>, <c>pesquisa</c>, <c>diligencia</c>, <c>revisao</c>, <c>atendimento</c>, or <c>administrativo</c>).
    /// </summary>
    [Column]
    public string TaskType { get; init; } = "administrativo";

    /// <summary>
    /// Priority level (<c>baixa</c>, <c>media</c>, <c>alta</c>, or <c>critica</c>).
    /// </summary>
    [Column]
    public string Priority { get; init; } = "media";

    /// <summary>
    /// Workflow status (<c>a_fazer</c>, <c>em_andamento</c>, <c>em_revisao</c>, or <c>concluida</c>).
    /// </summary>
    [Column]
    public string Status { get; init; } = "a_fazer";

    /// <summary>
    /// Optional target due date.
    /// </summary>
    [Column]
    public DateOnly? DueDate { get; init; }

    /// <summary>
    /// Optional assigned user identifier.
    /// </summary>
    [Column]
    public long? AssignedUserId { get; init; }

    /// <summary>
    /// Confidentiality tier (<c>público</c>, <c>interno</c>, <c>confidencial</c>, or <c>restrito</c>).
    /// </summary>
    [Column]
    public string ConfidentialityLevel { get; init; } = "interno";

    /// <summary>
    /// Optional UTC completion timestamp.
    /// </summary>
    [Column]
    public DateTimeOffset? CompletedAt { get; init; }

    /// <summary>
    /// Optional identifier of the user who completed the task.
    /// </summary>
    [Column]
    public long? CompletedByUserId { get; init; }
}
