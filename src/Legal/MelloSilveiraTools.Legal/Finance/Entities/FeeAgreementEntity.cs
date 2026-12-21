using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Finance.Entities;

/// <summary>
/// Represents a client fee agreement persisted in the <c>fee_agreements</c> table.
/// </summary>
[Table("fee_agreements")]
public record FeeAgreementEntity : SoftDeletableCompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="FeeAgreementEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public FeeAgreementEntity()
    {
        Title = string.Empty;
    }

    /// <summary>
    /// Owning client identifier (<c>clients.id</c>).
    /// </summary>
    [Column]
    public long ClientId { get; init; }

    /// <summary>
    /// Optional associated legal case identifier (<c>legal_cases.id</c>).
    /// </summary>
    [Column]
    public long? CaseId { get; init; }

    /// <summary>
    /// Agreement display title.
    /// </summary>
    [Column]
    public required string Title { get; init; }

    /// <summary>
    /// Billing model (<c>fixo_parcelado</c>, <c>partido_mensal</c>, <c>exito_quota_litis</c>, <c>hora_timesheet</c>, or <c>hibrido</c>).
    /// </summary>
    [Column]
    public string BillingModel { get; init; } = "fixo_parcelado";

    /// <summary>
    /// Total contracted value.
    /// </summary>
    [Column]
    public decimal TotalValue { get; init; }

    /// <summary>
    /// Optional contingency/success fee percentage.
    /// </summary>
    [Column]
    public decimal? SuccessFeePercent { get; init; }

    /// <summary>
    /// Optional hourly billing rate.
    /// </summary>
    [Column]
    public decimal? HourlyRate { get; init; }

    /// <summary>
    /// Number of scheduled installments (must be at least 1).
    /// </summary>
    [Column]
    public int InstallmentsCount { get; init; } = 1;

    /// <summary>
    /// Optional due date of the first installment.
    /// </summary>
    [Column]
    public DateOnly? FirstDueDate { get; init; }

    /// <summary>
    /// Agreement status (<c>ativo</c>, <c>quitado</c>, <c>inadimplente</c>, or <c>encerrado</c>).
    /// </summary>
    [Column]
    public string Status { get; init; } = "ativo";

    /// <summary>
    /// Optional linked CLM contract document identifier (<c>contract_documents.id</c>).
    /// </summary>
    [Column]
    public long? ContractDocumentId { get; init; }

    /// <summary>
    /// Optional free-form notes.
    /// </summary>
    [Column]
    public string? Notes { get; init; }
}
