using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a court holiday persisted in the <c>court_holidays</c> table.
/// Inherits <see cref="EntityBase"/> because <see cref="CompanyId"/> is nullable (<see langword="null"/> denotes a global holiday).
/// </summary>
[Table("court_holidays")]
public record CourtHolidayEntity : EntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="CourtHolidayEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public CourtHolidayEntity()
    {
        Name = string.Empty;
    }

    /// <summary>
    /// Owning company identifier, or <see langword="null"/> for shared global holidays.
    /// </summary>
    [Column]
    public long? CompanyId { get; init; }

    /// <summary>
    /// Calendar date of the holiday.
    /// </summary>
    [Column]
    public DateOnly Date { get; init; }

    /// <summary>
    /// Display name of the holiday.
    /// </summary>
    [Column]
    public required string Name { get; init; }

    /// <summary>
    /// Applicability scope (<c>nacional</c>, <c>estadual</c>, <c>municipal</c>, or <c>tribunal</c>).
    /// </summary>
    [Column]
    public string Scope { get; init; } = "nacional";

    /// <summary>
    /// Optional court or tribunal name when <see cref="Scope"/> is <c>tribunal</c>.
    /// </summary>
    [Column]
    public string? CourtName { get; init; }

    /// <summary>
    /// Indicates whether the holiday recurs annually.
    /// </summary>
    [Column]
    public bool Recurring { get; init; } = true;
}
