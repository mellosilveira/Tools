using MelloSilveiraTools.Core.Models;

namespace MelloSilveiraTools.Legal.Integrations.Bcb;

/// <summary>
/// Service querying Banco Central do Brasil SGS economic indices (IPCA, IGP-M, Selic, CDI)
/// with L1 caching and monetary correction calculation.
/// </summary>
public interface IBcbIndicesService
{
    /// <summary>
    /// Retrieves raw index observations for the requested BCB SGS series and date interval.
    /// </summary>
    /// <param name="indexKey">Series key (<c>ipca</c>, <c>igpm</c>, <c>selic</c>, or <c>cdi</c>).</param>
    /// <param name="startDate">Inclusive start date.</param>
    /// <param name="endDate">Inclusive end date (must be after <paramref name="startDate"/>).</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Ordered list of SGS index observations.</returns>
    Task<Result<IReadOnlyList<BcbSeriesEntry>>> GetSeriesAsync(
        string indexKey,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calculates compounded monetary correction and optional simple monthly interest using a BCB SGS series.
    /// </summary>
    /// <param name="request">Correction parameters.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Computed monetary correction summary and monthly breakdown.</returns>
    Task<Result<BcbCorrectionResponse>> CalculateMonetaryCorrectionAsync(
        BcbCorrectionRequest request,
        CancellationToken cancellationToken = default);
}
