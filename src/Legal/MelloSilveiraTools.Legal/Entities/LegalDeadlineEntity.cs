using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a procedural deadline or scheduled hearing persisted in the <c>legal_deadlines</c> table.
/// </summary>
[Table("legal_deadlines")]
public record LegalDeadlineEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="LegalDeadlineEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public LegalDeadlineEntity()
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
    /// Optional legal practice area.
    /// </summary>
    [Column]
    public string? PracticeArea { get; init; }

    /// <summary>
    /// Deadline headline.
    /// </summary>
    [Column]
    public required string Title { get; init; }

    /// <summary>
    /// Optional detailed instructions or context.
    /// </summary>
    [Column]
    public string? Description { get; init; }

    /// <summary>
    /// Deadline type (<c>prazo_fatal</c>, <c>prazo_interno</c>, <c>audiencia</c>, <c>pericia</c>, <c>vencimento_contrato</c>, or <c>diligencia</c>).
    /// </summary>
    [Column]
    public string DeadlineType { get; init; } = "prazo_fatal";

    /// <summary>
    /// Counting rule (<c>dias_uteis_cpc</c>, <c>dias_uteis_clt</c>, <c>dias_corridos</c>, or <c>data_fixa</c>).
    /// </summary>
    [Column]
    public string CountingRule { get; init; } = "dias_uteis_cpc";

    /// <summary>
    /// Optional official publication date used to compute the deadline.
    /// </summary>
    [Column]
    public DateOnly? PublicationDate { get; init; }

    /// <summary>
    /// Optional number of days counted for this deadline.
    /// </summary>
    [Column]
    public int? DaysCount { get; init; }

    /// <summary>
    /// Optional internal target due timestamp.
    /// </summary>
    [Column]
    public DateTimeOffset? InternalDueDate { get; init; }

    /// <summary>
    /// Mandatory fatal due timestamp (UTC).
    /// </summary>
    [Column]
    public DateTimeOffset FatalDueDate { get; init; }

    /// <summary>
    /// Priority tier (<c>baixa</c>, <c>media</c>, <c>alta</c>, or <c>critica</c>).
    /// </summary>
    [Column]
    public string Priority { get; init; } = "media";

    /// <summary>
    /// Lifecycle status (<c>pendente</c>, <c>em_andamento</c>, <c>aguardando_revisao</c>, <c>cumprido</c>, <c>perdido</c>, or <c>cancelado</c>).
    /// </summary>
    [Column]
    public string Status { get; init; } = "pendente";

    /// <summary>
    /// Confidentiality tier (<c>público</c>, <c>interno</c>, <c>confidencial</c>, or <c>restrito</c>).
    /// </summary>
    [Column]
    public string ConfidentialityLevel { get; init; } = "interno";

    /// <summary>
    /// Optional responsible user identifier.
    /// </summary>
    [Column]
    public long? ResponsibleUserId { get; init; }

    /// <summary>
    /// Optional reviewer user identifier.
    /// </summary>
    [Column]
    public long? ReviewerUserId { get; init; }

    /// <summary>
    /// Optional physical courtroom address or videoconference URL.
    /// </summary>
    [Column]
    public string? LocationOrLink { get; init; }

    /// <summary>
    /// Optional UTC completion timestamp.
    /// </summary>
    [Column]
    public DateTimeOffset? CompletedAt { get; init; }

    /// <summary>
    /// Optional identifier of the user who completed the deadline.
    /// </summary>
    [Column]
    public long? CompletedByUserId { get; init; }

    /// <summary>
    /// Optional completion notes or filing summary.
    /// </summary>
    [Column]
    public string? CompletionNotes { get; init; }

    /// <summary>
    /// Optional vault document identifier holding the filing receipt (<c>documents.id</c>).
    /// </summary>
    [Column]
    public long? ProtocolDocumentId { get; init; }

    /// <summary>
    /// Indicates whether the deadline is visible in the client portal.
    /// </summary>
    [Column]
    public bool VisibleInPortal { get; init; }
}
