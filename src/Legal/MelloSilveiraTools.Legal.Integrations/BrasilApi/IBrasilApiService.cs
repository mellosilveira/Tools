using MelloSilveiraTools.Core.Models;

namespace MelloSilveiraTools.Legal.Integrations.BrasilApi;

/// <summary>
/// Public Brazilian data lookup service backed by BrasilAPI (CNPJ, CEP, banks, national holidays, and UF).
/// </summary>
public interface IBrasilApiService
{
    /// <summary>
    /// Looks up a Brazilian legal entity by its 14-digit CNPJ.
    /// </summary>
    /// <param name="cnpj">Raw or formatted CNPJ string.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Normalized company registry details.</returns>
    Task<Result<BrasilApiCnpjResponse>> LookupCnpjAsync(
        string cnpj,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Looks up a Brazilian postal address by its 8-digit CEP.
    /// </summary>
    /// <param name="cep">Raw or formatted CEP string.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Normalized postal address.</returns>
    Task<Result<BrasilApiCepResponse>> LookupCepAsync(
        string cep,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists Brazilian banks registered in BrasilAPI.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>List of bank records.</returns>
    Task<Result<IReadOnlyList<BrasilApiBankResponse>>> GetBanksAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists Brazilian national holidays for a given calendar year.
    /// </summary>
    /// <param name="year">Calendar year between 1900 and 2100.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>List of national holidays for <paramref name="year"/>.</returns>
    Task<Result<IReadOnlyList<BrasilApiHolidayResponse>>> GetHolidaysAsync(
        int year,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Looks up a Brazilian state (UF) metadata record via IBGE endpoint.
    /// </summary>
    /// <param name="uf">Two-letter state code (e.g. <c>SP</c>, <c>RJ</c>).</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Normalized state metadata.</returns>
    Task<Result<BrasilApiStateResponse>> LookupStateAsync(
        string uf,
        CancellationToken cancellationToken = default);
}
