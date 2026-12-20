using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.RelationalDatabase.Attributes;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

/// <summary>
/// Base record for multi-tenant entities isolated by <see cref="CompanyId"/> under PostgreSQL Row-Level Security (RLS).
/// </summary>
public abstract record CompanyScopedEntityBase : EntityBase
{
    /// <summary>
    /// Identifier of the owning tenant company.
    /// For non-superusers with an active company scope, <c>PostgresRepository</c> automatically enforces this value
    /// from the active <see cref="ICurrentUserProvider"/> before executing write statements.
    /// </summary>
    [Column]
    public long CompanyId { get; set; }
}
