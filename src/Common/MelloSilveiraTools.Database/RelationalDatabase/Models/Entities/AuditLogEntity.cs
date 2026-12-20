using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

/// <summary>
/// Represents a domain audit log entry persisted in the <c>audit_logs</c> table.
/// </summary>
[Table("audit_logs")]
public record AuditLogEntity : EntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="AuditLogEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public AuditLogEntity()
    {
        Action = string.Empty;
        EntityName = string.Empty;
    }

    /// <summary>
    /// Optional identifier of the company tenant where the action occurred (<c>companies.id</c>).
    /// </summary>
    [Column]
    public long? CompanyId { get; init; }

    /// <summary>
    /// Optional identifier of the acting user (<c>users.id</c>).
    /// </summary>
    [Column]
    public long? UserId { get; init; }

    /// <summary>
    /// Action verb describing the audited event (e.g. <c>create</c>, <c>update</c>, <c>login</c>).
    /// </summary>
    [Column]
    public required string Action { get; init; }

    /// <summary>
    /// Logical entity or table name targeted by the action.
    /// </summary>
    [Column]
    public required string EntityName { get; init; }

    /// <summary>
    /// Optional string representation of the affected entity identifier.
    /// </summary>
    [Column]
    public string? EntityId { get; init; }

    /// <summary>
    /// Optional serialized JSON payload with structured event metadata.
    /// </summary>
    [Column]
    public string? DetailsJson { get; init; }

    /// <summary>
    /// Optional originating client IP address recorded for the event.
    /// </summary>
    [Column]
    public string? IpAddress { get; init; }
}
