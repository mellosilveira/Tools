using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Legal.Finance.Constants;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Finance.Entities;

/// <summary>
/// Represents an idempotent webhook inbox event persisted in the <c>webhook_events</c> table.
/// </summary>
[Table("webhook_events")]
public record WebhookEventEntity : EntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="WebhookEventEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public WebhookEventEntity()
    {
        Provider = string.Empty;
        ExternalEventId = string.Empty;
        EventType = string.Empty;
        PayloadJson = string.Empty;
    }

    /// <summary>
    /// Optional owning company tenant identifier resolved during inbox processing.
    /// </summary>
    [Column]
    public long? CompanyId { get; init; }

    /// <summary>
    /// Webhook provider key (e.g., <c>pagarme</c> or <c>stone</c>).
    /// </summary>
    [Column]
    public required string Provider { get; init; }

    /// <summary>
    /// Provider-assigned unique event identifier used for idempotent deduplication.
    /// </summary>
    [Column]
    public required string ExternalEventId { get; init; }

    /// <summary>
    /// Provider event type string (e.g., <c>charge.paid</c>).
    /// </summary>
    [Column]
    public required string EventType { get; init; }

    /// <summary>
    /// Optional raw signature header received with the HTTP request.
    /// </summary>
    [Column]
    public string? SignatureHeader { get; init; }

    /// <summary>
    /// Raw JSON webhook body captured verbatim.
    /// </summary>
    [Column]
    public required string PayloadJson { get; init; }

    /// <summary>
    /// Processing status (<c>pending</c>, <c>processed</c>, or <c>failed</c>).
    /// </summary>
    [Column]
    public string Status { get; init; } = WebhookStatuses.Pending;

    /// <summary>
    /// Number of processing attempts performed on this event.
    /// </summary>
    [Column]
    public int Attempts { get; init; }

    /// <summary>
    /// Optional error message recorded on the most recent failed processing attempt.
    /// </summary>
    [Column]
    public string? LastError { get; init; }

    /// <summary>
    /// UTC timestamp when the webhook request was received and persisted.
    /// </summary>
    [Column]
    public DateTimeOffset ReceivedAt { get; init; }

    /// <summary>
    /// Optional UTC timestamp when the webhook event finished processing.
    /// </summary>
    [Column]
    public DateTimeOffset? ProcessedAt { get; init; }
}
