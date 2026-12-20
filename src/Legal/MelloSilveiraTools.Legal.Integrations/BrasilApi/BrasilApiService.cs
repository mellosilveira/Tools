using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Text.Json;

namespace MelloSilveiraTools.Legal.Integrations.BrasilApi;

/// <summary>
/// Thread-safe, Native AOT-compatible BrasilAPI lookup client backed by Polly v8 resilience
/// and deterministic offline mock mode.
/// </summary>
/// <param name="logger">Logger for upstream failure diagnostics.</param>
/// <param name="httpClientFactory">Factory creating the named <see cref="LegalHttpClientNames.BrasilApi"/> client.</param>
/// <param name="resiliencePipeline">Dedicated Polly v8 HTTP resilience pipeline.</param>
/// <param name="settings">Legal integration settings.</param>
public sealed class BrasilApiService(
    ILogger<BrasilApiService> logger,
    IHttpClientFactory httpClientFactory,
    LegalHttpResiliencePipeline resiliencePipeline,
    LegalIntegrationsSettings settings) : IBrasilApiService
{
    private const string DefaultBaseUrl = "https://brasilapi.com.br/api";
    private const int DefaultTimeoutSeconds = 10;

    /// <inheritdoc/>
    public async Task<Result<BrasilApiCnpjResponse>> LookupCnpjAsync(
        string cnpj,
        CancellationToken cancellationToken = default)
    {
        string digits = ExtractDigits(cnpj);
        if (digits.Length != 14)
            return Result.CreateBadRequest("Informe um CNPJ com 14 dígitos.");

        if (settings.UseMockIntegrations)
        {
            BrasilApiCnpjResponse mock = new(
                digits,
                "Escritório Exemplo Sociedade de Advogados",
                "Exemplo Jurídico",
                "Ativa",
                "contato@exemplo.adv.br",
                "1130000000",
                "01001000",
                "Praça da Sé",
                "100 - Sala 10",
                "Sé",
                "São Paulo",
                "SP",
                ["Sócio Exemplo (Sócio-Administrador)"]);
            return Result.CreateSuccessOk(mock);
        }

        Result<string> rawResult = await GetJsonAsync($"cnpj/v1/{digits}", "CNPJ não encontrado na Receita Federal.", cancellationToken).ConfigureAwait(false);
        if (!rawResult.Success || rawResult.Data is null)
            return Result.CreateError(rawResult.StatusCode, rawResult.JoinedMessages);

        BrasilApiRawCnpj? payload = JsonSerializer.Deserialize(rawResult.Data, LegalIntegrationsJsonContext.Default.BrasilApiRawCnpj);
        if (payload is null)
            return Result.CreateServiceUnavailable("A BrasilAPI retornou uma resposta inesperada.");

        List<string> partners = [];
        if (payload.Qsa is not null)
        {
            foreach (BrasilApiRawPartner partner in payload.Qsa)
            {
                string name = partner.NomeSocio ?? string.Empty;
                string label = string.IsNullOrWhiteSpace(partner.QualificacaoSocio)
                    ? name
                    : $"{name} ({partner.QualificacaoSocio})";
                if (!string.IsNullOrWhiteSpace(label))
                    partners.Add(label);
            }
        }

        string statusText = MapRegistrationStatus(payload.SituacaoCadastral, payload.DescricaoSituacaoCadastral);
        string[] addressParts = [payload.Numero ?? string.Empty, payload.Complemento ?? string.Empty];
        string addressNumber = string.Join(" - ", addressParts.Where(p => !string.IsNullOrWhiteSpace(p)));

        BrasilApiCnpjResponse response = new(
            payload.Cnpj ?? digits,
            payload.RazaoSocial ?? string.Empty,
            payload.NomeFantasia ?? string.Empty,
            statusText,
            payload.Email ?? string.Empty,
            payload.DddTelefone1 ?? string.Empty,
            payload.Cep ?? string.Empty,
            payload.Logradouro ?? string.Empty,
            addressNumber,
            payload.Bairro ?? string.Empty,
            payload.Municipio ?? string.Empty,
            payload.Uf ?? string.Empty,
            partners);

        return Result.CreateSuccessOk(response);
    }

    /// <inheritdoc/>
    public async Task<Result<BrasilApiCepResponse>> LookupCepAsync(
        string cep,
        CancellationToken cancellationToken = default)
    {
        string digits = ExtractDigits(cep);
        if (digits.Length != 8)
            return Result.CreateBadRequest("Informe um CEP com 8 dígitos.");

        if (settings.UseMockIntegrations)
        {
            BrasilApiCepResponse mock = new(digits, "Praça da Sé", "Sé", "São Paulo", "SP");
            return Result.CreateSuccessOk(mock);
        }

        Result<string> rawResult = await GetJsonAsync($"cep/v2/{digits}", "CEP não encontrado.", cancellationToken).ConfigureAwait(false);
        if (!rawResult.Success || rawResult.Data is null)
            return Result.CreateError(rawResult.StatusCode, rawResult.JoinedMessages);

        BrasilApiRawCep? payload = JsonSerializer.Deserialize(rawResult.Data, LegalIntegrationsJsonContext.Default.BrasilApiRawCep);
        if (payload is null)
            return Result.CreateServiceUnavailable("A BrasilAPI retornou uma resposta inesperada.");

        BrasilApiCepResponse response = new(
            payload.Cep ?? digits,
            payload.Street ?? string.Empty,
            payload.Neighborhood ?? string.Empty,
            payload.City ?? string.Empty,
            payload.State ?? string.Empty);

        return Result.CreateSuccessOk(response);
    }

    /// <inheritdoc/>
    public async Task<Result<IReadOnlyList<BrasilApiBankResponse>>> GetBanksAsync(
        CancellationToken cancellationToken = default)
    {
        if (settings.UseMockIntegrations)
        {
            IReadOnlyList<BrasilApiBankResponse> mockBanks =
            [
                new("00000000", "BCO DO BRASIL S.A.", 1, "Banco do Brasil S.A."),
                new("00360305", "CAIXA ECONOMICA FEDERAL", 104, "Caixa Econômica Federal")
            ];
            return Result.CreateSuccessOk(mockBanks);
        }

        Result<string> rawResult = await GetJsonAsync("banks/v1", "Lista de bancos não encontrada.", cancellationToken).ConfigureAwait(false);
        if (!rawResult.Success || rawResult.Data is null)
            return Result.CreateError(rawResult.StatusCode, rawResult.JoinedMessages);

        List<BrasilApiRawBank>? payload = JsonSerializer.Deserialize(rawResult.Data, LegalIntegrationsJsonContext.Default.ListBrasilApiRawBank);
        if (payload is null)
            return Result.CreateServiceUnavailable("A BrasilAPI retornou uma resposta inesperada.");

        List<BrasilApiBankResponse> banks = new(payload.Count);
        foreach (BrasilApiRawBank item in payload)
        {
            banks.Add(new BrasilApiBankResponse(
                item.Ispb,
                item.Name ?? string.Empty,
                item.Code,
                item.FullName ?? string.Empty));
        }

        return Result.CreateSuccessOk<IReadOnlyList<BrasilApiBankResponse>>(banks);
    }

    /// <inheritdoc/>
    public async Task<Result<IReadOnlyList<BrasilApiHolidayResponse>>> GetHolidaysAsync(
        int year,
        CancellationToken cancellationToken = default)
    {
        if (year < 1900 || year > 2100)
            return Result.CreateBadRequest("Informe um ano válido para os feriados.");

        if (settings.UseMockIntegrations)
        {
            IReadOnlyList<BrasilApiHolidayResponse> mockHolidays =
            [
                new($"{year}-01-01", "Confraternização mundial"),
                new($"{year}-04-21", "Tiradentes"),
                new($"{year}-09-07", "Independência do Brasil"),
                new($"{year}-12-25", "Natal")
            ];
            return Result.CreateSuccessOk(mockHolidays);
        }

        Result<string> rawResult = await GetJsonAsync($"feriados/v1/{year}", "Feriados não encontrados para o ano informado.", cancellationToken).ConfigureAwait(false);
        if (!rawResult.Success || rawResult.Data is null)
            return Result.CreateError(rawResult.StatusCode, rawResult.JoinedMessages);

        List<BrasilApiRawHoliday>? payload = JsonSerializer.Deserialize(rawResult.Data, LegalIntegrationsJsonContext.Default.ListBrasilApiRawHoliday);
        if (payload is null)
            return Result.CreateServiceUnavailable("A BrasilAPI retornou uma resposta inesperada.");

        List<BrasilApiHolidayResponse> holidays = new(payload.Count);
        foreach (BrasilApiRawHoliday item in payload)
        {
            if (!string.IsNullOrWhiteSpace(item.Date) && !string.IsNullOrWhiteSpace(item.Name))
                holidays.Add(new BrasilApiHolidayResponse(item.Date, item.Name));
        }

        return Result.CreateSuccessOk<IReadOnlyList<BrasilApiHolidayResponse>>(holidays);
    }

    /// <inheritdoc/>
    public async Task<Result<BrasilApiStateResponse>> LookupStateAsync(
        string uf,
        CancellationToken cancellationToken = default)
    {
        string normalizedUf = (uf ?? string.Empty).Trim().ToUpperInvariant();
        if (normalizedUf.Length != 2 || !normalizedUf.All(char.IsAsciiLetter))
            return Result.CreateBadRequest("Informe uma sigla de UF válida com 2 letras.");

        if (settings.UseMockIntegrations)
        {
            BrasilApiStateResponse mockState = new(35, normalizedUf, normalizedUf == "RJ" ? "Rio de Janeiro" : "São Paulo", "Sudeste");
            return Result.CreateSuccessOk(mockState);
        }

        Result<string> rawResult = await GetJsonAsync($"ibge/uf/v1/{normalizedUf}", "UF não encontrada.", cancellationToken).ConfigureAwait(false);
        if (!rawResult.Success || rawResult.Data is null)
            return Result.CreateError(rawResult.StatusCode, rawResult.JoinedMessages);

        BrasilApiRawState? payload = JsonSerializer.Deserialize(rawResult.Data, LegalIntegrationsJsonContext.Default.BrasilApiRawState);
        if (payload is null)
            return Result.CreateServiceUnavailable("A BrasilAPI retornou uma resposta inesperada.");

        BrasilApiStateResponse response = new(
            payload.Id,
            payload.Sigla ?? normalizedUf,
            payload.Nome ?? string.Empty,
            payload.Regiao?.Nome ?? string.Empty);

        return Result.CreateSuccessOk(response);
    }

    private async Task<Result<string>> GetJsonAsync(string relativePath, string notFoundMessage, CancellationToken cancellationToken)
    {
        string baseUrl = (settings.BrasilApiBaseUrl ?? DefaultBaseUrl).TrimEnd('/');
        string url = $"{baseUrl}/{relativePath}";

        HttpClient client = httpClientFactory.CreateClient(LegalHttpClientNames.BrasilApi);
        TimeSpan timeout = TimeSpan.FromSeconds(settings.HttpTimeoutSeconds is > 0 ? settings.HttpTimeoutSeconds.Value : DefaultTimeoutSeconds);
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            using HttpResponseMessage response = await resiliencePipeline.ExecuteAsync(
                async ct =>
                {
                    using HttpRequestMessage httpRequest = new(HttpMethod.Get, url);
                    httpRequest.Headers.Add("Accept", "application/json");
                    return await client.SendAsync(httpRequest, ct).ConfigureAwait(false);
                },
                cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return Result.CreateNotFound(notFoundMessage);

            if (!response.IsSuccessStatusCode)
            {
                int statusCode = (int)response.StatusCode;
                return Result.CreateServiceUnavailable($"A BrasilAPI está temporariamente instável (HTTP {statusCode}). Tente novamente em instantes.");
            }

            string rawJson = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            return Result.CreateSuccessOk(rawJson);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.CreateRequestTimeout($"A BrasilAPI não respondeu em {(int)timeout.TotalSeconds} segundos. Tente novamente em instantes.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "HTTP failure calling BrasilAPI endpoint {Path}.", relativePath);
            return Result.CreateServiceUnavailable("Não foi possível alcançar a BrasilAPI. Tente novamente em instantes.");
        }
    }

    private static string MapRegistrationStatus(int? statusCode, string? fallbackDescription)
        => statusCode switch
        {
            1 => "Nula",
            2 => "Ativa",
            3 => "Suspensa",
            4 => "Inapta",
            8 => "Baixada",
            _ => fallbackDescription ?? string.Empty
        };

    private static string ExtractDigits(string? value)
        => string.IsNullOrEmpty(value) ? string.Empty : new string([.. value.Where(char.IsAsciiDigit)]);
}
