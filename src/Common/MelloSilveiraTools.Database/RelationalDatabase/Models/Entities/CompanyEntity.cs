using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

/// <summary>
/// Represents a multi-tenant company persisted in the <c>companies</c> table.
/// </summary>
[Table("companies")]
public record CompanyEntity : EntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="CompanyEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public CompanyEntity()
    {
        Name = string.Empty;
    }

    /// <summary>
    /// Legal or primary name of the company.
    /// </summary>
    [Column]
    public required string Name { get; init; }

    /// <summary>
    /// Optional trade name (nome fantasia) of the company.
    /// </summary>
    [Column]
    public string? TradeName { get; init; }

    /// <summary>
    /// Company category constrained by <c>ck_companies_type</c> (defaults to <c>"escritorio_advocacia"</c>).
    /// </summary>
    [Column]
    public string Type { get; init; } = "escritorio_advocacia";

    /// <summary>
    /// Optional industry or sector label.
    /// </summary>
    [Column]
    public string? Industry { get; init; }

    /// <summary>
    /// Optional descriptive summary of the company.
    /// </summary>
    [Column]
    public string? Description { get; init; }

    /// <summary>
    /// Optional tax or registration document identifier (e.g. CNPJ).
    /// </summary>
    [Column]
    public string? Document { get; init; }

    /// <summary>
    /// Optional primary contact email address.
    /// </summary>
    [Column]
    public string? Email { get; init; }

    /// <summary>
    /// Optional primary contact telephone number.
    /// </summary>
    [Column]
    public string? Phone { get; init; }

    /// <summary>
    /// Optional physical mailing address.
    /// </summary>
    [Column]
    public string? Address { get; init; }

    /// <summary>
    /// Optional URL pointing to the company logo asset.
    /// </summary>
    [Column]
    public string? LogoUrl { get; init; }

    /// <summary>
    /// Subscription plan identifier (defaults to <c>"standard"</c>).
    /// </summary>
    [Column]
    public string Plan { get; init; } = "standard";

    /// <summary>
    /// Indicates whether the tenant company is active and accessible.
    /// </summary>
    [Column]
    public bool IsActive { get; init; } = true;

    /// <summary>
    /// Indicates whether members of this company must enroll in multi-factor authentication.
    /// </summary>
    [Column]
    public bool RequireMfa { get; init; }
}
