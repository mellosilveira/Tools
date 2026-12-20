using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Legal.Entities;
using MelloSilveiraTools.Legal.Filters;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Net;
using System.Text.Json;

namespace MelloSilveiraTools.Legal.Integrations.Djen;

/// <summary>
/// Thread-safe, Native AOT-compatible CNJ DJEN synchronization service with per-company deduplication,
/// cursor tracking via <see cref="TimeProvider"/>, Polly v8 resilience, and deterministic offline mock mode.
/// </summary>
/// <param name="logger">Logger for diagnostics and per-OAB error isolation.</param>
/// <param name="repository">Repository used to persist publications and update OAB sync cursors.</param>
/// <param name="httpClientFactory">Factory creating the named <see cref="LegalHttpClientNames.Djen"/> client.</param>
/// <param name="timeProvider">Mandatory clock abstraction for sync timestamps and default lookback windows.</param>
/// <param name="resiliencePipeline">Dedicated Polly v8 HTTP resilience pipeline.</param>
/// <param name="settings">Legal integration settings.</param>
public sealed class DjenSyncService(
    ILogger<DjenSyncService> logger,
    IRepository repository,
    IHttpClientFactory httpClientFactory,
    TimeProvider timeProvider,
    LegalHttpResiliencePipeline resiliencePipeline,
    LegalIntegrationsSettings settings) : IDjenSyncService
{
    private const string DefaultDjenUrl = "https://comunicaapi.pje.jus.br/api/v1/comunicacao";
    private const int DefaultTimeoutSeconds = 15;
    private const int DefaultLookbackDays = 7;
    private const int DefaultPageSize = 30;
    private const int MaxPageSize = 100;

    /// <inheritdoc/>
    public async Task<Result<DjenQueryResponse>> QueryAsync(
        DjenQueryRequest request,
        CancellationToken cancellationToken = default)
    {
        string oabNumber = ExtractDigits(request.OabNumber);
        string oabUf = (request.OabUf ?? string.Empty).Trim().ToUpperInvariant();
        string cnjDigits = ExtractDigits(request.CnjNumber);

        if (string.IsNullOrEmpty(oabNumber) && string.IsNullOrEmpty(cnjDigits) && !request.StartDate.HasValue)
            return Result.CreateBadRequest("Informe uma OAB, um número de processo ou um período de disponibilização.");

        if (!string.IsNullOrEmpty(oabNumber) && oabUf.Length != 2)
            return Result.CreateBadRequest("Selecione a UF da OAB consultada.");

        int pageSize = Math.Clamp(request.ItemsPerPage ?? DefaultPageSize, 1, MaxPageSize);
        int page = Math.Max(request.Page ?? 1, 1);

        if (settings.UseMockIntegrations)
            return Result.CreateSuccessOk(BuildMockQueryResponse(oabNumber, oabUf, cnjDigits, page));

        List<string> queryParts = [];
        if (!string.IsNullOrEmpty(oabNumber))
        {
            queryParts.Add($"numeroOab={Uri.EscapeDataString(oabNumber)}");
            queryParts.Add($"ufOab={Uri.EscapeDataString(oabUf)}");
        }

        if (!string.IsNullOrEmpty(cnjDigits))
            queryParts.Add($"numeroProcesso={Uri.EscapeDataString(cnjDigits)}");

        if (request.StartDate.HasValue)
            queryParts.Add($"dataDisponibilizacaoInicio={request.StartDate.Value:yyyy-MM-dd}");

        if (request.EndDate.HasValue)
            queryParts.Add($"dataDisponibilizacaoFim={request.EndDate.Value:yyyy-MM-dd}");

        queryParts.Add($"itensPorPagina={pageSize}");
        queryParts.Add($"pagina={page}");

        string baseUrl = (settings.DjenBaseUrl ?? DefaultDjenUrl).TrimEnd('/');
        string url = $"{baseUrl}?{string.Join('&', queryParts)}";

        HttpClient client = httpClientFactory.CreateClient(LegalHttpClientNames.Djen);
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

            if (response.StatusCode == HttpStatusCode.Forbidden)
                return Result.CreateServiceUnavailable("O DJEN/CNJ recusou a conexão a partir deste servidor. Tente novamente mais tarde.");

            if (response.StatusCode == HttpStatusCode.NotFound)
                return Result.CreateNotFound("Nenhuma comunicação encontrada no DJEN para os filtros informados.");

            if (!response.IsSuccessStatusCode)
            {
                int code = (int)response.StatusCode;
                return Result.CreateServiceUnavailable($"O DJEN/CNJ está temporariamente instável (HTTP {code}). Tente novamente em instantes.");
            }

            string rawJson = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            DjenQueryResponse parsed = ParseDjenResponse(rawJson, page, pageSize);
            return Result.CreateSuccessOk(parsed);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.CreateRequestTimeout($"O DJEN/CNJ não respondeu em {(int)timeout.TotalSeconds} segundos. Tente novamente em instantes.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "HTTP failure querying DJEN for OAB {Oab}/{Uf}.", oabNumber, oabUf);
            return Result.CreateServiceUnavailable("Não foi possível alcançar o DJEN/CNJ. Verifique a conexão e tente novamente.");
        }
    }

    /// <inheritdoc/>
    public async Task<Result<DjenSyncSummary>> SyncMonitoredOabAsync(
        MonitoredOabEntity oab,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);
        DateOnly effectiveStart = startDate
            ?? (oab.LastSyncedAt.HasValue
                ? DateOnly.FromDateTime(oab.LastSyncedAt.Value.UtcDateTime)
                : today.AddDays(-DefaultLookbackDays));
        DateOnly effectiveEnd = endDate ?? today;

        int fetched = 0;
        int inserted = 0;
        int skipped = 0;
        int page = 1;
        bool hasMore = true;

        while (hasMore)
        {
            DjenQueryRequest request = new()
            {
                OabNumber = oab.OabNumber,
                OabUf = oab.OabUf,
                StartDate = effectiveStart,
                EndDate = effectiveEnd,
                ItemsPerPage = MaxPageSize,
                Page = page
            };

            Result<DjenQueryResponse> pageResult = await QueryAsync(request, cancellationToken).ConfigureAwait(false);
            if (!pageResult.Success || pageResult.Data is null)
            {
                if (page == 1)
                    return Result.CreateError(pageResult.StatusCode, pageResult.JoinedMessages);

                break;
            }

            DjenQueryResponse data = pageResult.Data;
            fetched += data.Items.Count;

            foreach (DjenPublicationItem item in data.Items)
            {
                OfficialPublicationFilter dupFilter = new()
                {
                    CompanyId = oab.CompanyId,
                    ExternalId = item.ExternalId
                };
                bool exists = await repository
                    .ExistAsync<OfficialPublicationEntity, OfficialPublicationFilter>(dupFilter, cancellationToken)
                    .ConfigureAwait(false);

                if (exists)
                {
                    skipped++;
                    continue;
                }

                long? matchedCaseId = await TryMatchCaseIdAsync(oab.CompanyId, item.CnjNumber, cancellationToken).ConfigureAwait(false);
                OfficialPublicationEntity entity = new()
                {
                    CreationTimestamp = now,
                    CompanyId = oab.CompanyId,
                    ExternalId = item.ExternalId,
                    CaseId = matchedCaseId,
                    CnjNumber = item.CnjNumber,
                    CnjDigits = item.CnjDigits,
                    CourtAcronym = item.CourtAcronym,
                    CommunicationType = item.CommunicationType,
                    AvailableDate = item.AvailableDate,
                    ContentText = item.ContentText,
                    RawSourceUrl = item.RawSourceUrl,
                    LawyerName = item.LawyerName ?? oab.LawyerName,
                    OabReference = $"{oab.OabNumber}/{oab.OabUf.ToUpperInvariant()}",
                    TriageStatus = "nova"
                };

                await repository.InsertAsync(entity, cancellationToken).ConfigureAwait(false);
                inserted++;
            }

            hasMore = data.HasMore;
            page++;
            if (page > 20)
                break;
        }

        MonitoredOabEntity updatedOab = oab with { LastSyncedAt = now };
        await repository.TryUpdateAsync(updatedOab, cancellationToken).ConfigureAwait(false);

        DjenSyncSummary summary = new(1, fetched, inserted, skipped);
        return Result.CreateSuccessOk(summary);
    }

    /// <inheritdoc/>
    public async Task<Result<DjenSyncSummary>> SyncCompanyOabsAsync(
        long companyId,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Identificador de empresa inválido.");

        MonitoredOabFilter filter = new() { CompanyId = companyId, Active = true };
        int oabsProcessed = 0;
        int fetched = 0;
        int inserted = 0;
        int skipped = 0;

        await foreach (MonitoredOabEntity oab in repository
            .GetAsync<MonitoredOabEntity, MonitoredOabFilter>(filter, cancellationToken: cancellationToken)
            .ConfigureAwait(false))
        {
            Result<DjenSyncSummary> result = await SyncMonitoredOabAsync(oab, startDate, endDate, cancellationToken).ConfigureAwait(false);
            if (!result.Success)
            {
                logger.LogWarning("DJEN sync failed for OAB {Oab}/{Uf} (company {CompanyId}): {Message}", oab.OabNumber, oab.OabUf, companyId, result.JoinedMessages);
                continue;
            }

            oabsProcessed += result.Data.OabsProcessed;
            fetched += result.Data.PublicationsFetched;
            inserted += result.Data.PublicationsInserted;
            skipped += result.Data.PublicationsSkipped;
        }

        DjenSyncSummary summary = new(oabsProcessed, fetched, inserted, skipped);
        return Result.CreateSuccessOk(summary);
    }

    /// <inheritdoc/>
    public async Task<DjenSyncSummary> SyncAllActiveOabsAsync(CancellationToken cancellationToken = default)
    {
        MonitoredOabFilter filter = new() { Active = true };
        int oabsProcessed = 0;
        int fetched = 0;
        int inserted = 0;
        int skipped = 0;

        await foreach (MonitoredOabEntity oab in repository
            .GetAsync<MonitoredOabEntity, MonitoredOabFilter>(filter, cancellationToken: cancellationToken)
            .ConfigureAwait(false))
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            try
            {
                Result<DjenSyncSummary> result = await SyncMonitoredOabAsync(oab, cancellationToken: cancellationToken).ConfigureAwait(false);
                if (!result.Success)
                {
                    logger.LogWarning("DJEN background sync skipped OAB {Oab}/{Uf} (company {CompanyId}): {Message}", oab.OabNumber, oab.OabUf, oab.CompanyId, result.JoinedMessages);
                    continue;
                }

                oabsProcessed += result.Data.OabsProcessed;
                fetched += result.Data.PublicationsFetched;
                inserted += result.Data.PublicationsInserted;
                skipped += result.Data.PublicationsSkipped;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Unexpected error syncing OAB {Oab}/{Uf} (company {CompanyId}).", oab.OabNumber, oab.OabUf, oab.CompanyId);
            }
        }

        return new DjenSyncSummary(oabsProcessed, fetched, inserted, skipped);
    }

    private async Task<long?> TryMatchCaseIdAsync(long companyId, string? cnjNumber, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(cnjNumber))
            return null;

        LegalCaseFilter filter = new() { CompanyId = companyId, CnjNumber = cnjNumber, IsDeleted = false };
        LegalCaseEntity? matched = await repository
            .GetFirstOrDefaultAsync<LegalCaseEntity, LegalCaseFilter>(filter, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return matched?.Id;
    }

    private DjenQueryResponse BuildMockQueryResponse(string oabNumber, string oabUf, string cnjDigits, int page)
    {
        DateOnly today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        string resolvedDigits = cnjDigits.Length == 20 ? cnjDigits : "00000010020268260001";
        string formatted = FormatCnj(resolvedDigits);
        string extId = $"mock-djen-{oabNumber}-{oabUf}-{today:yyyyMMdd}-p{page}";

        DjenPublicationItem item = new(
            extId,
            formatted,
            resolvedDigits,
            "TJSP",
            "Intimação",
            today,
            $"Publicação simulada offline referente ao processo {formatted}.",
            null,
            null,
            "1ª Vara Cível",
            "Procedimento Comum Cível");

        return new DjenQueryResponse([item], 1, page, false);
    }

    private static DjenQueryResponse ParseDjenResponse(string rawJson, int page, int pageSize)
    {
        using JsonDocument document = JsonDocument.Parse(rawJson);
        JsonElement root = document.RootElement;
        JsonElement itemsArray = default;
        bool hasItemsArray = false;

        if (root.ValueKind == JsonValueKind.Array)
        {
            itemsArray = root;
            hasItemsArray = true;
        }
        else if (root.ValueKind == JsonValueKind.Object)
        {
            string[] containerKeys = ["items", "content", "data", "resultado"];
            foreach (string key in containerKeys)
            {
                if (root.TryGetProperty(key, out JsonElement candidate) && candidate.ValueKind == JsonValueKind.Array)
                {
                    itemsArray = candidate;
                    hasItemsArray = true;
                    break;
                }
            }
        }

        List<DjenPublicationItem> items = [];
        if (hasItemsArray)
        {
            int index = 0;
            foreach (JsonElement element in itemsArray.EnumerateArray())
            {
                items.Add(NormalizeItem(element, index));
                index++;
            }
        }

        int total = items.Count;
        if (root.ValueKind == JsonValueKind.Object)
        {
            int? parsedTotal = ReadInt(root, "total") ?? ReadInt(root, "count") ?? ReadInt(root, "totalElements");
            if (parsedTotal.HasValue && parsedTotal.Value > 0)
                total = parsedTotal.Value;
        }

        bool hasMore = items.Count >= pageSize;
        return new DjenQueryResponse(items, total, page, hasMore);
    }

    private static DjenPublicationItem NormalizeItem(JsonElement item, int index)
    {
        string? rawCnj = PickString(item, "numero_processo", "numeroProcesso", "numeroprocessocommascara", "numeroprocessos");
        string cnjDigits = ExtractDigits(rawCnj);
        if (cnjDigits.Length > 20)
            cnjDigits = cnjDigits[..20];

        string? formattedCnj = cnjDigits.Length == 20 ? FormatCnj(cnjDigits) : (string.IsNullOrEmpty(cnjDigits) ? null : cnjDigits);
        string? rawDate = PickString(item, "data_disponibilizacao", "datadisponibilizacao", "dataDisponibilizacao");
        DateOnly? availableDate = null;
        if (!string.IsNullOrWhiteSpace(rawDate) && rawDate.Length >= 10
            && DateOnly.TryParseExact(rawDate[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsedDate))
        {
            availableDate = parsedDate;
        }

        string? id = PickString(item, "id", "numeroComunicacao", "numero_comunicacao", "hash", "codigoComunicacao");
        string fallbackDate = availableDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "sem-data";
        string externalId = !string.IsNullOrWhiteSpace(id)
            ? id
            : $"{(string.IsNullOrEmpty(cnjDigits) ? "sem-processo" : cnjDigits)}-{fallbackDate}-{index}";

        string? lawyerName = ExtractFirstLawyerName(item);

        return new DjenPublicationItem(
            externalId,
            formattedCnj,
            string.IsNullOrEmpty(cnjDigits) ? null : cnjDigits,
            PickString(item, "siglaTribunal", "sigla_tribunal", "tribunal"),
            PickString(item, "tipoComunicacao", "tipo_comunicacao", "tipoDocumento", "tipo_documento") ?? "Comunicação",
            availableDate,
            PickString(item, "texto", "content_text", "conteudo", "intTeor") ?? string.Empty,
            PickString(item, "link", "raw_source_url", "url"),
            lawyerName,
            PickString(item, "nomeOrgao", "nome_orgao", "orgao"),
            PickString(item, "nomeClasse", "nome_classe", "classe"));
    }

    private static string? ExtractFirstLawyerName(JsonElement item)
    {
        if (!item.TryGetProperty("destinatarioadvogados", out JsonElement lawyers)
            && !item.TryGetProperty("destinatariosAdvogados", out lawyers))
        {
            return null;
        }

        if (lawyers.ValueKind != JsonValueKind.Array || lawyers.GetArrayLength() == 0)
            return null;

        JsonElement first = lawyers[0];
        if (first.TryGetProperty("advogado", out JsonElement lawyerObj) && lawyerObj.ValueKind == JsonValueKind.Object)
        {
            string? nestedName = PickString(lawyerObj, "nome");
            if (!string.IsNullOrWhiteSpace(nestedName))
                return nestedName;
        }

        return PickString(first, "nome");
    }

    private static string? PickString(JsonElement source, params string[] keys)
    {
        if (source.ValueKind != JsonValueKind.Object)
            return null;

        foreach (string key in keys)
        {
            if (!source.TryGetProperty(key, out JsonElement value))
                continue;

            string? text = value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                JsonValueKind.Array when value.GetArrayLength() > 0 && value[0].ValueKind == JsonValueKind.String => value[0].GetString(),
                _ => null
            };

            if (!string.IsNullOrWhiteSpace(text))
                return text;
        }

        return null;
    }

    private static int? ReadInt(JsonElement obj, string key)
        => obj.TryGetProperty(key, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int parsed)
            ? parsed
            : null;

    private static string FormatCnj(string digits)
        => digits.Length != 20
            ? digits
            : $"{digits[..7]}-{digits.Substring(7, 2)}.{digits.Substring(9, 4)}.{digits.Substring(13, 1)}.{digits.Substring(14, 2)}.{digits.Substring(16, 4)}";

    private static string ExtractDigits(string? value)
        => string.IsNullOrEmpty(value) ? string.Empty : new string([.. value.Where(char.IsAsciiDigit)]);
}
