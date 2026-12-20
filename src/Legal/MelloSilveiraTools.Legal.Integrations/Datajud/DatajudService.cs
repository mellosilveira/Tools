using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Legal.Entities;
using MelloSilveiraTools.Legal.Filters;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace MelloSilveiraTools.Legal.Integrations.Datajud;

/// <summary>
/// Thread-safe, Native AOT-compatible CNJ DataJud ElasticSearch query client using encrypted per-company
/// API keys from <c>integration_settings</c>, host fallback credentials, Polly v8 resilience, and mock mode.
/// </summary>
/// <param name="logger">Logger for upstream failure diagnostics.</param>
/// <param name="repository">Repository used to load tenant <see cref="IntegrationSettingEntity"/> records.</param>
/// <param name="secretProtector">AES-256-GCM protector decrypting tenant DataJud API keys.</param>
/// <param name="httpClientFactory">Factory creating the named <see cref="LegalHttpClientNames.Datajud"/> client.</param>
/// <param name="timeProvider">Mandatory clock abstraction used for deterministic mock timestamps.</param>
/// <param name="resiliencePipeline">Dedicated Polly v8 HTTP resilience pipeline.</param>
/// <param name="settings">Legal integration settings.</param>
public sealed class DatajudService(
    ILogger<DatajudService> logger,
    IRepository repository,
    ILegalSecretProtector secretProtector,
    IHttpClientFactory httpClientFactory,
    TimeProvider timeProvider,
    LegalHttpResiliencePipeline resiliencePipeline,
    LegalIntegrationsSettings settings) : IDatajudService
{
    private const string DefaultBaseUrl = "https://api-publica.datajud.cnj.jus.br";
    private const int DefaultTimeoutSeconds = 15;
    private const int MaxMovements = 400;

    private static readonly Dictionary<string, DatajudTribunalResolution> TjByCode = new(StringComparer.Ordinal)
    {
        ["01"] = new("tjac", "TJAC"),
        ["02"] = new("tjal", "TJAL"),
        ["03"] = new("tjap", "TJAP"),
        ["04"] = new("tjam", "TJAM"),
        ["05"] = new("tjba", "TJBA"),
        ["06"] = new("tjce", "TJCE"),
        ["07"] = new("tjdft", "TJDFT"),
        ["08"] = new("tjes", "TJES"),
        ["09"] = new("tjgo", "TJGO"),
        ["10"] = new("tjma", "TJMA"),
        ["11"] = new("tjmt", "TJMT"),
        ["12"] = new("tjms", "TJMS"),
        ["13"] = new("tjmg", "TJMG"),
        ["14"] = new("tjpa", "TJPA"),
        ["15"] = new("tjpb", "TJPB"),
        ["16"] = new("tjpr", "TJPR"),
        ["17"] = new("tjpe", "TJPE"),
        ["18"] = new("tjpi", "TJPI"),
        ["19"] = new("tjrj", "TJRJ"),
        ["20"] = new("tjrn", "TJRN"),
        ["21"] = new("tjrs", "TJRS"),
        ["22"] = new("tjro", "TJRO"),
        ["23"] = new("tjrr", "TJRR"),
        ["24"] = new("tjsc", "TJSC"),
        ["25"] = new("tjse", "TJSE"),
        ["26"] = new("tjsp", "TJSP"),
        ["27"] = new("tjto", "TJTO")
    };

    /// <inheritdoc/>
    public DatajudTribunalResolution? ResolveTribunal(string cnjNumber)
    {
        string digits = ExtractDigits(cnjNumber);
        if (digits.Length != 20)
            return null;

        string segment = digits.Substring(13, 1);
        string courtCode = digits.Substring(14, 2);

        if (segment == "8")
            return TjByCode.TryGetValue(courtCode, out DatajudTribunalResolution tj) ? tj : null;

        if (segment == "4")
        {
            if (int.TryParse(courtCode, NumberStyles.None, CultureInfo.InvariantCulture, out int trf) && trf is >= 1 and <= 6)
                return new DatajudTribunalResolution($"trf{trf}", $"TRF{trf}");
            return null;
        }

        if (segment == "5")
        {
            if (courtCode == "00")
                return new DatajudTribunalResolution("tst", "TST");
            if (int.TryParse(courtCode, NumberStyles.None, CultureInfo.InvariantCulture, out int trt) && trt is >= 1 and <= 24)
                return new DatajudTribunalResolution($"trt{trt}", $"TRT{trt}");
            return null;
        }

        return segment switch
        {
            "3" => new DatajudTribunalResolution("stj", "STJ"),
            "1" => new DatajudTribunalResolution("stf", "STF"),
            "6" => new DatajudTribunalResolution("tse", "TSE"),
            "7" => new DatajudTribunalResolution("stm", "STM"),
            _ => null
        };
    }

    /// <inheritdoc/>
    public async Task<Result<DatajudQueryResponse>> QueryByCnjAsync(
        DatajudQueryRequest request,
        long? companyId = null,
        CancellationToken cancellationToken = default)
    {
        string digits = ExtractDigits(request.CnjNumber);
        if (digits.Length > 20)
            digits = digits[..20];

        if (digits.Length != 20)
            return Result.CreateBadRequest("Informe o número CNJ completo, com 20 dígitos.");

        DatajudTribunalResolution? auto = ResolveTribunal(digits);
        string? manualAlias = NormalizeAlias(request.Alias);
        string? alias = manualAlias ?? auto?.Alias;
        if (string.IsNullOrEmpty(alias))
            return Result.CreateUnprocessableEntity("Não foi possível identificar o tribunal pelo número CNJ. Selecione o tribunal manualmente.");

        string indexAlias = alias.StartsWith("api_publica_", StringComparison.Ordinal) ? alias : $"api_publica_{alias}";
        string tribunalLabel = auto?.Label ?? alias;

        if (settings.UseMockIntegrations)
            return Result.CreateSuccessOk(BuildMockResponse(digits, indexAlias, tribunalLabel));

        string? apiKey = await ResolveApiKeyAsync(companyId, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(apiKey))
            return Result.CreateServiceUnavailable("Nenhuma chave de API do DataJud está configurada para este escritório ou no servidor.");

        string baseUrl = (settings.DatajudBaseUrl ?? DefaultBaseUrl).TrimEnd('/');
        string url = $"{baseUrl}/{indexAlias}/_search";
        DatajudSearchRequest payload = new(1, new DatajudMatchQuery(new DatajudNumeroProcessoMatch(digits)));
        string bodyJson = JsonSerializer.Serialize(payload, LegalIntegrationsJsonContext.Default.DatajudSearchRequest);

        HttpClient client = httpClientFactory.CreateClient(LegalHttpClientNames.Datajud);
        TimeSpan timeout = TimeSpan.FromSeconds(settings.HttpTimeoutSeconds is > 0 ? settings.HttpTimeoutSeconds.Value : DefaultTimeoutSeconds);
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            using HttpResponseMessage response = await resiliencePipeline.ExecuteAsync(
                async ct =>
                {
                    using HttpRequestMessage httpRequest = new(HttpMethod.Post, url)
                    {
                        Content = new StringContent(bodyJson, Encoding.UTF8, "application/json")
                    };
                    httpRequest.Headers.Add("Accept", "application/json");
                    httpRequest.Headers.Add("Authorization", $"APIKey {apiKey}");
                    return await client.SendAsync(httpRequest, ct).ConfigureAwait(false);
                },
                cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return Result.CreateServiceUnavailable("O DataJud recusou a chave de API. Atualize a chave do DataJud em Ajustes.");

            if (response.StatusCode == HttpStatusCode.Forbidden)
                return Result.CreateServiceUnavailable("O DataJud/CNJ bloqueou o acesso a partir deste servidor. Tente novamente mais tarde.");

            if (response.StatusCode == HttpStatusCode.NotFound)
                return Result.CreateNotFound($"O tribunal {tribunalLabel} não está disponível no DataJud público.");

            if (!response.IsSuccessStatusCode)
            {
                int code = (int)response.StatusCode;
                return Result.CreateServiceUnavailable($"O DataJud/CNJ está temporariamente instável (HTTP {code}). Tente novamente em instantes.");
            }

            string rawJson = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            DatajudQueryResponse parsed = ParseSearchResponse(rawJson, digits, indexAlias, tribunalLabel);
            return Result.CreateSuccessOk(parsed);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.CreateRequestTimeout($"O DataJud/CNJ não respondeu em {(int)timeout.TotalSeconds} segundos. Tente novamente em instantes.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "HTTP failure querying DataJud alias {Alias}.", indexAlias);
            return Result.CreateServiceUnavailable("Não foi possível alcançar o DataJud/CNJ. Verifique a conexão e tente novamente.");
        }
    }

    private async Task<string?> ResolveApiKeyAsync(long? companyId, CancellationToken cancellationToken)
    {
        if (companyId.HasValue && companyId.Value > 0)
        {
            IntegrationSettingFilter filter = new() { CompanyId = companyId.Value };
            IntegrationSettingEntity? setting = await repository
                .GetFirstOrDefaultAsync<IntegrationSettingEntity, IntegrationSettingFilter>(filter, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(setting?.DatajudApiKeyEncrypted))
                return secretProtector.Decrypt(setting.DatajudApiKeyEncrypted);
        }

        return settings.FallbackDatajudApiKey;
    }

    private DatajudQueryResponse BuildMockResponse(string digits, string alias, string tribunalLabel)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        List<DatajudMovementDto> movements =
        [
            new("26", "Distribuição", now.AddDays(-10), "Simulação offline", $"26-{now.AddDays(-10):O}-Distribuição"),
            new("51", "Conclusão", now.AddDays(-2), "Para despacho", $"51-{now.AddDays(-2):O}-Conclusão")
        ];

        return new DatajudQueryResponse(
            true,
            alias,
            tribunalLabel,
            FormatCnj(digits),
            "Procedimento Comum Cível",
            "1ª Vara Cível (simulação offline)",
            ["Indenização por Dano Material"],
            now.AddDays(-10).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            "G1",
            now.ToString("O", CultureInfo.InvariantCulture),
            movements);
    }

    private static DatajudQueryResponse ParseSearchResponse(string rawJson, string digits, string alias, string tribunalLabel)
    {
        using JsonDocument document = JsonDocument.Parse(rawJson);
        if (!document.RootElement.TryGetProperty("hits", out JsonElement hitsObj)
            || !hitsObj.TryGetProperty("hits", out JsonElement hitsArray)
            || hitsArray.ValueKind != JsonValueKind.Array
            || hitsArray.GetArrayLength() == 0)
        {
            return new DatajudQueryResponse(
                false,
                alias,
                tribunalLabel,
                null,
                null,
                null,
                [],
                null,
                null,
                null,
                [],
                "Processo não localizado no DataJud para este tribunal. Confira o número e o tribunal selecionado.");
        }

        JsonElement firstHit = hitsArray[0];
        if (!firstHit.TryGetProperty("_source", out JsonElement source) || source.ValueKind != JsonValueKind.Object)
        {
            return new DatajudQueryResponse(false, alias, tribunalLabel, null, null, null, [], null, null, null, [], "Resposta do DataJud sem metadados de processo.");
        }

        string? tribunal = ReadString(source, "tribunal") ?? tribunalLabel;
        string? classe = ReadNestedString(source, "classe", "nome");
        string? orgao = ReadNestedString(source, "orgaoJulgador", "nome");
        string? dataAjuizamento = ReadString(source, "dataAjuizamento");
        string? grau = ReadString(source, "grau");
        string? lastUpdate = ReadString(source, "dataHoraUltimaAtualizacao");

        List<string> assuntos = [];
        if (source.TryGetProperty("assuntos", out JsonElement assuntosElem) && assuntosElem.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in assuntosElem.EnumerateArray())
            {
                string? nome = ReadString(item, "nome");
                if (!string.IsNullOrWhiteSpace(nome))
                    assuntos.Add(nome);
            }
        }

        List<DatajudMovementDto> movements = [];
        if (source.TryGetProperty("movimentos", out JsonElement movElem) && movElem.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement mov in movElem.EnumerateArray())
            {
                string? dateStr = ReadString(mov, "dataHora") ?? ReadString(mov, "data_hora");
                if (!DateTimeOffset.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset movDate))
                    continue;

                string code = ReadScalarAsString(mov, "codigo") ?? ReadScalarAsString(mov, "code") ?? string.Empty;
                string name = ReadString(mov, "nome") ?? ReadString(mov, "name") ?? "Movimento";

                List<string> complementParts = [];
                if (mov.TryGetProperty("complementosTabelados", out JsonElement compElem) && compElem.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement comp in compElem.EnumerateArray())
                    {
                        string? part = ReadString(comp, "descricao") ?? ReadString(comp, "valor");
                        if (!string.IsNullOrWhiteSpace(part))
                            complementParts.Add(part);
                    }
                }

                string complements = string.Join(" · ", complementParts);
                string nameSnippet = name.Length > 40 ? name[..40] : name;
                string hash = $"{code}-{dateStr}-{nameSnippet}";
                movements.Add(new DatajudMovementDto(code, name, movDate, complements, hash));
            }
        }

        List<DatajudMovementDto> orderedMovements = [.. movements.OrderByDescending(m => m.Date).Take(MaxMovements)];

        return new DatajudQueryResponse(
            true,
            alias,
            tribunal,
            FormatCnj(digits),
            classe,
            orgao,
            assuntos,
            dataAjuizamento,
            grau,
            lastUpdate,
            orderedMovements);
    }

    private static string? ReadString(JsonElement obj, string propertyName)
        => obj.TryGetProperty(propertyName, out JsonElement prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;

    private static string? ReadScalarAsString(JsonElement obj, string propertyName)
    {
        if (!obj.TryGetProperty(propertyName, out JsonElement prop))
            return null;

        return prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString(),
            JsonValueKind.Number => prop.GetRawText(),
            _ => null
        };
    }

    private static string? ReadNestedString(JsonElement obj, string objectName, string propertyName)
        => obj.TryGetProperty(objectName, out JsonElement nested) && nested.ValueKind == JsonValueKind.Object
            ? ReadString(nested, propertyName)
            : null;

    private static string? NormalizeAlias(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        string cleaned = new string([.. input.Trim().ToLowerInvariant().Where(c => char.IsAsciiLetterOrDigit(c) || c == '_')]);
        if (string.IsNullOrEmpty(cleaned))
            return null;

        return cleaned.StartsWith("api_publica_", StringComparison.Ordinal) ? cleaned : $"api_publica_{cleaned}";
    }

    private static string FormatCnj(string digits)
        => digits.Length != 20
            ? digits
            : $"{digits[..7]}-{digits.Substring(7, 2)}.{digits.Substring(9, 4)}.{digits.Substring(13, 1)}.{digits.Substring(14, 2)}.{digits.Substring(16, 4)}";

    private static string ExtractDigits(string? value)
        => string.IsNullOrEmpty(value) ? string.Empty : new string([.. value.Where(char.IsAsciiDigit)]);
}
