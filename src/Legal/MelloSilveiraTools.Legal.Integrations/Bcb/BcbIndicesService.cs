using MelloSilveiraTools.Core.Caching;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Text.Json;

namespace MelloSilveiraTools.Legal.Integrations.Bcb;

/// <summary>
/// Thread-safe, Native AOT-compatible Banco Central do Brasil SGS client with L1 caching
/// driven by <see cref="TimeProvider"/>, Polly v8 resilience, and deterministic offline mock mode.
/// </summary>
/// <param name="logger">Logger for upstream failure diagnostics.</param>
/// <param name="cache">In-memory L1 cache storing fetched SGS series with explicit TTL.</param>
/// <param name="httpClientFactory">Factory creating the named <see cref="LegalHttpClientNames.Bcb"/> client.</param>
/// <param name="timeProvider">Mandatory clock abstraction for cache TTL checks.</param>
/// <param name="resiliencePipeline">Dedicated Polly v8 HTTP resilience pipeline.</param>
/// <param name="settings">Legal integration settings.</param>
public sealed class BcbIndicesService(
    ILogger<BcbIndicesService> logger,
    ISingleLevelCache cache,
    IHttpClientFactory httpClientFactory,
    TimeProvider timeProvider,
    LegalHttpResiliencePipeline resiliencePipeline,
    LegalIntegrationsSettings settings) : IBcbIndicesService
{
    private const string DefaultBcbBaseUrl = "https://api.bcb.gov.br/dados/serie";
    private const int DefaultTimeoutSeconds = 15;
    private const int DefaultCacheTtlMinutes = 60;

    private static readonly Dictionary<string, BcbSeriesDefinition> SeriesMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ipca"] = new("ipca", 433, "IPCA"),
        ["igpm"] = new("igpm", 189, "IGP-M"),
        ["selic"] = new("selic", 11, "Selic"),
        ["cdi"] = new("cdi", 12, "CDI")
    };

    /// <inheritdoc/>
    public async Task<Result<IReadOnlyList<BcbSeriesEntry>>> GetSeriesAsync(
        string indexKey,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default)
    {
        string normalizedKey = (indexKey ?? string.Empty).Trim().ToLowerInvariant();
        if (!SeriesMap.TryGetValue(normalizedKey, out BcbSeriesDefinition series))
            return Result.CreateBadRequest("Índice não suportado. Use IPCA, IGP-M, Selic ou CDI.");

        if (endDate <= startDate)
            return Result.CreateBadRequest("A data final deve ser posterior à data inicial.");

        string cacheKey = $"bcb:{series.Code}:{startDate:yyyyMMdd}:{endDate:yyyyMMdd}";
        DateTimeOffset now = timeProvider.GetUtcNow();
        if (cache.TryGet(cacheKey, out CachedBcbSeries? cached) && cached is not null && cached.ExpiresAtUtc > now)
            return Result.CreateSuccessOk(cached.Entries);

        IReadOnlyList<BcbSeriesEntry> entries;
        if (settings.UseMockIntegrations)
        {
            entries = BuildMockSeries(series, startDate, endDate);
        }
        else
        {
            Result<IReadOnlyList<BcbSeriesEntry>> fetchResult = await FetchSeriesFromApiAsync(series, startDate, endDate, cancellationToken).ConfigureAwait(false);
            if (!fetchResult.Success || fetchResult.Data is null)
                return fetchResult;

            entries = fetchResult.Data;
        }

        int ttlMinutes = settings.BcbCacheTtlMinutes is > 0 ? settings.BcbCacheTtlMinutes.Value : DefaultCacheTtlMinutes;
        CachedBcbSeries toCache = new(now.AddMinutes(ttlMinutes), entries);
        cache.Set(cacheKey, toCache);
        return Result.CreateSuccessOk(entries);
    }

    /// <inheritdoc/>
    public async Task<Result<BcbCorrectionResponse>> CalculateMonetaryCorrectionAsync(
        BcbCorrectionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.OriginalValue <= 0m)
            return Result.CreateBadRequest("Informe um valor original maior que zero.");

        string normalizedKey = (request.Index ?? "ipca").Trim().ToLowerInvariant();
        if (!SeriesMap.TryGetValue(normalizedKey, out BcbSeriesDefinition series))
            return Result.CreateBadRequest("Índice não suportado. Use IPCA, IGP-M, Selic ou CDI.");

        Result<IReadOnlyList<BcbSeriesEntry>> seriesResult = await GetSeriesAsync(normalizedKey, request.StartDate, request.EndDate, cancellationToken).ConfigureAwait(false);
        if (!seriesResult.Success || seriesResult.Data is null)
            return Result.CreateError(seriesResult.StatusCode, seriesResult.JoinedMessages);

        IReadOnlyList<BcbSeriesEntry> entries = seriesResult.Data;
        if (entries.Count == 0)
            return Result.CreateNotFound("O Banco Central ainda não publicou índices para o período informado. Ajuste as datas e tente novamente.");

        double factor = 1.0;
        Dictionary<string, MonthlyAccumulator> monthly = new(StringComparer.Ordinal);
        foreach (BcbSeriesEntry entry in entries)
        {
            double stepFactor = 1.0 + ((double)entry.Value / 100.0);
            factor *= stepFactor;

            string? monthKey = ExtractMonthKey(entry.Date);
            if (monthKey is not null)
            {
                if (!monthly.TryGetValue(monthKey, out MonthlyAccumulator? acc))
                {
                    acc = new MonthlyAccumulator();
                    monthly[monthKey] = acc;
                }

                acc.Factor *= stepFactor;
                acc.EntriesCount++;
            }
        }

        decimal factorDecimal = Math.Round((decimal)factor, 8, MidpointRounding.AwayFromZero);
        decimal originalRounded = Round2(request.OriginalValue);
        decimal correction = request.OriginalValue * ((decimal)factor - 1m);
        decimal correctionPct = ((decimal)factor - 1m) * 100m;

        int days = Math.Max(0, request.EndDate.DayNumber - request.StartDate.DayNumber);
        decimal months = Round2(days / 30m);
        decimal monthlyInterest = request.MonthlyInterestPercent ?? 0m;
        decimal interest = monthlyInterest > 0m ? request.OriginalValue * (monthlyInterest / 100m) * months : 0m;
        decimal total = request.OriginalValue + correction + interest;

        List<BcbMonthlySummary> summaryRows = new(monthly.Count);
        foreach (KeyValuePair<string, MonthlyAccumulator> pair in monthly)
        {
            decimal pct = Round2(((decimal)pair.Value.Factor - 1m) * 100m);
            summaryRows.Add(new BcbMonthlySummary(pair.Key, pct, pair.Value.EntriesCount));
        }

        string source = settings.UseMockIntegrations
            ? "Banco Central do Brasil — SGS (simulação offline)"
            : "Banco Central do Brasil — SGS";

        BcbCorrectionResponse response = new(
            series.Key,
            series.Label,
            series.Code,
            originalRounded,
            factorDecimal,
            Round2(correction),
            Round2(correctionPct),
            Round2(interest),
            months,
            Round2(monthlyInterest),
            Round2(total),
            entries.Count,
            entries[0].Date,
            entries[^1].Date,
            summaryRows,
            source);

        return Result.CreateSuccessOk(response);
    }

    private async Task<Result<IReadOnlyList<BcbSeriesEntry>>> FetchSeriesFromApiAsync(
        BcbSeriesDefinition series,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        string baseUrl = (settings.BcbBaseUrl ?? DefaultBcbBaseUrl).TrimEnd('/');
        string startBr = startDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        string endBr = endDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        string url = $"{baseUrl}/bcdata.sgs.{series.Code}/dados?formato=json&dataInicial={Uri.EscapeDataString(startBr)}&dataFinal={Uri.EscapeDataString(endBr)}";

        HttpClient client = httpClientFactory.CreateClient(LegalHttpClientNames.Bcb);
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

            if (!response.IsSuccessStatusCode)
            {
                int code = (int)response.StatusCode;
                return Result.CreateServiceUnavailable($"O Banco Central respondeu com erro {code}. Tente novamente em instantes.");
            }

            string rawJson = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            List<BcbRawRow>? rows = JsonSerializer.Deserialize(rawJson, LegalIntegrationsJsonContext.Default.ListBcbRawRow);
            if (rows is null || rows.Count == 0)
                return Result.CreateNotFound("O Banco Central ainda não publicou índices para o período informado. Ajuste as datas e tente novamente.");

            List<BcbSeriesEntry> entries = new(rows.Count);
            foreach (BcbRawRow row in rows)
            {
                string rawVal = (row.Valor ?? string.Empty).Replace(',', '.').Trim();
                if (decimal.TryParse(rawVal, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsedValue))
                    entries.Add(new BcbSeriesEntry(row.Data ?? string.Empty, parsedValue));
            }

            if (entries.Count == 0)
                return Result.CreateServiceUnavailable("Os índices retornados pelo Banco Central não puderam ser interpretados.");

            return Result.CreateSuccessOk<IReadOnlyList<BcbSeriesEntry>>(entries);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.CreateRequestTimeout($"A consulta ao Banco Central excedeu {(int)timeout.TotalSeconds} segundos. Tente novamente.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "HTTP failure querying BCB SGS series {SeriesCode}.", series.Code);
            return Result.CreateServiceUnavailable("Não foi possível consultar a API do Banco Central (SGS) agora.");
        }
    }

    private static IReadOnlyList<BcbSeriesEntry> BuildMockSeries(BcbSeriesDefinition series, DateOnly startDate, DateOnly endDate)
    {
        decimal monthlyRate = series.Code switch
        {
            433 => 0.40m,
            189 => 0.50m,
            11 => 0.04m,
            _ => 0.038m
        };

        List<BcbSeriesEntry> entries = [];
        DateOnly cursor = new(startDate.Year, startDate.Month, 1);
        DateOnly endMonth = new(endDate.Year, endDate.Month, 1);
        while (cursor <= endMonth)
        {
            entries.Add(new BcbSeriesEntry(cursor.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), monthlyRate));
            cursor = cursor.AddMonths(1);
        }

        return entries;
    }

    private static string? ExtractMonthKey(string brDate)
    {
        string[] parts = brDate.Split('/');
        return parts.Length == 3 ? $"{parts[1]}/{parts[2]}" : null;
    }

    private static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private sealed class MonthlyAccumulator
    {
        public double Factor { get; set; } = 1.0;

        public int EntriesCount { get; set; }
    }
}
