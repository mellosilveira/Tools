using MelloSilveiraTools.Database.RelationalDatabase.Attributes;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

/// <summary>
/// Base record for multi-tenant entities supporting logical (soft) deletion via <see cref="IsDeleted"/>
/// and <see cref="DeletedAt"/> alongside <see cref="CompanyScopedEntityBase.CompanyId"/> tenant isolation.
/// </summary>
public abstract record SoftDeletableCompanyScopedEntityBase : CompanyScopedEntityBase
{
    /// <summary>
    /// Indicates whether the record has been logically deleted.
    /// </summary>
    [Column]
    public bool IsDeleted { get; set; }

    /// <summary>
    /// UTC timestamp when the record was logically deleted, or <see langword="null"/> when active.
    /// </summary>
    [Column]
    public DateTimeOffset? DeletedAt { get; set; }
}
