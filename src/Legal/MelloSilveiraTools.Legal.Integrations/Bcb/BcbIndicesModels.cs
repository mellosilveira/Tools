using System.Text.Json.Serialization;

namespace MelloSilveiraTools.Legal.Integrations.Bcb;

/// <summary>
/// Supported Banco Central do Brasil SGS economic series metadata.
/// </summary>
/// <param name="Key">Canonical lowercase index key (<c>ipca</c>, <c>igpm</c>, <c>selic</c>, <c>cdi</c>).</param>
/// <param name="Code">Official BCB SGS numeric series code.</param>
/// <param name="Label">Human-readable index name.</param>
public readonly record struct BcbSeriesDefinition(string Key, int Code, string Label);

/// <summary>
/// A single published observation from a BCB SGS economic index series.
/// </summary>
/// <param name="Date">Observation date in Brazilian format (<c>dd/MM/yyyy</c>).</param>
/// <param name="Value">Published percentage rate.</param>
public readonly record struct BcbSeriesEntry(string Date, decimal Value);

/// <summary>
/// Aggregated monthly correction breakdown item.
/// </summary>
/// <param name="Period">Month/year label (<c>MM/yyyy</c>).</param>
/// <param name="Percentage">Compounded variation percentage within the month.</param>
/// <param name="EntriesCount">Number of observations aggregated for the month.</param>
public readonly record struct BcbMonthlySummary(string Period, decimal Percentage, int EntriesCount);

/// <summary>
/// Request payload for monetary correction calculation using a BCB SGS index series.
/// </summary>
public sealed record BcbCorrectionRequest
{
    /// <summary>Index key (<c>ipca</c>, <c>igpm</c>, <c>selic</c>, or <c>cdi</c>).</summary>
    public required string Index { get; init; }

    /// <summary>Original principal value (must be greater than zero).</summary>
    public required decimal OriginalValue { get; init; }

    /// <summary>Start date of the correction period.</summary>
    public required DateOnly StartDate { get; init; }

    /// <summary>End date of the correction period (must be strictly after <see cref="StartDate"/>).</summary>
    public required DateOnly EndDate { get; init; }

    /// <summary>Optional simple monthly interest percentage to apply on the principal.</summary>
    public decimal? MonthlyInterestPercent { get; init; }
}

/// <summary>
/// Complete monetary correction calculation result.
/// </summary>
/// <param name="Index">Normalized index key.</param>
/// <param name="IndexLabel">Human-readable index label.</param>
/// <param name="SeriesCode">Official BCB SGS code.</param>
/// <param name="OriginalValue">Rounded original principal amount.</param>
/// <param name="Factor">Compounded correction factor rounded to 8 decimal places.</param>
/// <param name="Correction">Monetary correction amount added to principal.</param>
/// <param name="CorrectionPercent">Accumulated correction percentage.</param>
/// <param name="Interest">Simple interest amount calculated over the period.</param>
/// <param name="InterestMonths">Approximate duration in 30-day months.</param>
/// <param name="MonthlyInterest">Applied monthly interest rate percentage.</param>
/// <param name="Total">Final updated amount (principal + correction + interest).</param>
/// <param name="EntriesCount">Number of SGS observations used.</param>
/// <param name="FirstEntry">Date of the first observation used.</param>
/// <param name="LastEntry">Date of the last observation used.</param>
/// <param name="Rows">Monthly aggregated variation breakdown.</param>
/// <param name="Source">Data attribution string.</param>
public sealed record BcbCorrectionResponse(
    string Index,
    string IndexLabel,
    int SeriesCode,
    decimal OriginalValue,
    decimal Factor,
    decimal Correction,
    decimal CorrectionPercent,
    decimal Interest,
    decimal InterestMonths,
    decimal MonthlyInterest,
    decimal Total,
    int EntriesCount,
    string FirstEntry,
    string LastEntry,
    IReadOnlyList<BcbMonthlySummary> Rows,
    string Source);

internal sealed record BcbRawRow(
    [property: JsonPropertyName("data")] string? Data,
    [property: JsonPropertyName("valor")] string? Valor);

internal sealed record CachedBcbSeries(
    DateTimeOffset ExpiresAtUtc,
    IReadOnlyList<BcbSeriesEntry> Entries);
