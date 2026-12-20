using MelloSilveiraTools.Core.Models;

namespace MelloSilveiraTools.Legal.Integrations.Datajud;

/// <summary>
/// CNJ DataJud ElasticSearch API query service resolving per-company encrypted credentials
/// or host fallback API keys.
/// </summary>
public interface IDatajudService
{
    /// <summary>
    /// Resolves the DataJud court alias and display label from a 20-digit CNJ lawsuit number.
    /// </summary>
    /// <param name="cnjNumber">Formatted or raw CNJ lawsuit number.</param>
    /// <returns>The resolved court alias and label, or <see langword="null"/> when unrecognized.</returns>
    DatajudTribunalResolution? ResolveTribunal(string cnjNumber);

    /// <summary>
    /// Queries DataJud for lawsuit metadata and up to 400 normalized movements ordered newest first.
    /// </summary>
    /// <param name="request">Query parameters containing the CNJ number and optional alias override.</param>
    /// <param name="companyId">Optional tenant company identifier used to resolve encrypted DataJud credentials.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Normalized lawsuit metadata and movements.</returns>
    Task<Result<DatajudQueryResponse>> QueryByCnjAsync(
        DatajudQueryRequest request,
        long? companyId = null,
        CancellationToken cancellationToken = default);
}
