using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a legal case or matter persisted in the <c>legal_cases</c> table.
/// </summary>
[Table("legal_cases")]
public record LegalCaseEntity : SoftDeletableCompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="LegalCaseEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public LegalCaseEntity()
    {
        Title = string.Empty;
    }

    /// <summary>
    /// Owning client identifier (<c>clients.id</c>).
    /// </summary>
    [Column]
    public long ClientId { get; init; }

    /// <summary>
    /// Display title of the legal case.
    /// </summary>
    [Column]
    public required string Title { get; init; }

    /// <summary>
    /// Case classification (<c>contencioso</c>, <c>consultivo</c>, or <c>contrato</c>).
    /// </summary>
    [Column]
    public string CaseType { get; init; } = "contencioso";

    /// <summary>
    /// Optional unified CNJ lawsuit number.
    /// </summary>
    [Column]
    public string? CnjNumber { get; init; }

    /// <summary>
    /// Legal practice area.
    /// </summary>
    [Column]
    public string PracticeArea { get; init; } = "Cível";

    /// <summary>
    /// Optional court, tribunal, or administrative body.
    /// </summary>
    [Column]
    public string? CourtOrOrgan { get; init; }

    /// <summary>
    /// Optional opposing party name.
    /// </summary>
    [Column]
    public string? OpposingParty { get; init; }

    /// <summary>
    /// Optional financial value assigned to the case.
    /// </summary>
    [Column]
    public decimal? CaseValue { get; init; }

    /// <summary>
    /// Lifecycle status (<c>ativo</c>, <c>suspenso</c>, <c>encerrado</c>, or <c>arquivado</c>).
    /// </summary>
    [Column]
    public string Status { get; init; } = "ativo";

    /// <summary>
    /// Legal risk assessment (<c>nao_avaliado</c>, <c>remoto</c>, <c>possivel</c>, or <c>provavel</c>).
    /// </summary>
    [Column]
    public string RiskLevel { get; init; } = "nao_avaliado";

    /// <summary>
    /// Optional accounting provision value.
    /// </summary>
    [Column]
    public decimal? ProvisionedValue { get; init; }

    /// <summary>
    /// Outcome classification (<c>em_andamento</c>, <c>ganho</c>, <c>acordo</c>, <c>perdido</c>, or <c>extinto_sem_merito</c>).
    /// </summary>
    [Column]
    public string OutcomeStatus { get; init; } = "em_andamento";

    /// <summary>
    /// Confidentiality tier (<c>público</c>, <c>interno</c>, <c>confidencial</c>, or <c>restrito</c>).
    /// </summary>
    [Column]
    public string ConfidentialityLevel { get; init; } = "interno";

    /// <summary>
    /// Optional responsible lawyer/user identifier.
    /// </summary>
    [Column]
    public long? ResponsibleUserId { get; init; }

    /// <summary>
    /// Optional internal case description.
    /// </summary>
    [Column]
    public string? Description { get; init; }

    /// <summary>
    /// Indicates whether the case is exposed in the client portal.
    /// </summary>
    [Column]
    public bool VisibleInPortal { get; init; }

    /// <summary>
    /// Optional plain-language summary rendered in the client portal.
    /// </summary>
    [Column]
    public string? ClientFriendlySummary { get; init; }
}
