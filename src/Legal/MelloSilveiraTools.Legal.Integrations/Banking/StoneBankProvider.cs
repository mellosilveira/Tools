using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Legal.Finance.Constants;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace MelloSilveiraTools.Legal.Integrations.Banking;

/// <summary>
/// Read-only Stone Open Banking provider backed by named <see cref="HttpClient"/>,
/// Polly v8 resilience pipeline, and deterministic offline mock mode.
/// Intentionally exposes NO outbound transfer or payout operations in v1.
/// </summary>
/// <param name="logger">Logger for Stone API diagnostics.</param>
/// <param name="httpClientFactory">Factory creating the named <see cref="LegalHttpClientNames.StoneBanking"/> client.</param>
/// <param name="timeProvider">Mandatory clock abstraction.</param>
/// <param name="resiliencePipeline">Dedicated Polly v8 HTTP resilience pipeline.</param>
/// <param name="settings">Legal integration settings.</param>
public sealed class StoneBankProvider(
    ILogger<StoneBankProvider> logger,
    IHttpClientFactory httpClientFactory,
    TimeProvider timeProvider,
    LegalHttpResiliencePipeline resiliencePipeline,
    LegalIntegrationsSettings settings) : IBankProvider
{
    private const string DefaultBaseUrl = "https://api.openbank.stone.com.br/api/v1";
    private const int DefaultTimeoutSeconds = 20;

    /// <inheritdoc/>
    public string ProviderName => BankProviders.Stone;

    private bool UseMock => settings.UseMockIntegrations || (settings.Banking?.UseMockBanking ?? false);

    /// <inheritdoc/>
    public async Task<Result<BankBalanceSnapshot>> GetBalanceAsync(
        BankProviderRequestContext context,
        CancellationToken cancellationToken = default)
    {
        if (UseMock)
        {
            BankBalanceSnapshot mockBalance = new(14850.75m, "BRL", timeProvider.GetUtcNow());
            return Result.CreateSuccessOk(mockBalance);
        }

        string? bearerToken = ResolveBearerToken(context.DecryptedCredentials);
        if (string.IsNullOrWhiteSpace(bearerToken))
            return Result.CreateBadRequest("Credenciais Stone não configuradas para esta conta bancária.");

        if (string.IsNullOrWhiteSpace(context.ExternalAccountId))
            return Result.CreateBadRequest("Identificador externo da conta Stone é obrigatório.");

        string baseUrl = (settings.Banking?.Stone?.ApiBaseUrl ?? DefaultBaseUrl).TrimEnd('/');
        string url = $"{baseUrl}/accounts/{Uri.EscapeDataString(context.ExternalAccountId)}/balance";
        HttpClient client = httpClientFactory.CreateClient(LegalHttpClientNames.StoneBanking);
        TimeSpan timeout = ResolveTimeout();
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            using HttpResponseMessage response = await resiliencePipeline.ExecuteAsync(
                async ct =>
                {
                    using HttpRequestMessage httpRequest = new(HttpMethod.Get, url);
                    httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
                    httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    return await client.SendAsync(httpRequest, ct).ConfigureAwait(false);
                },
                cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                int code = (int)response.StatusCode;
                return Result.CreateServiceUnavailable($"A API Stone retornou HTTP {code} ao consultar o saldo.");
            }

            string json = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(json);
            decimal balance = ReadDecimalProperty(doc.RootElement, "balance", "available_balance", "amount");
            BankBalanceSnapshot snapshot = new(Math.Round(balance, 2, MidpointRounding.AwayFromZero), "BRL", timeProvider.GetUtcNow());
            return Result.CreateSuccessOk(snapshot);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.CreateRequestTimeout($"A API Stone não respondeu em {(int)timeout.TotalSeconds} segundos.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "HTTP failure querying Stone balance for bank account {BankAccountId}.", context.BankAccountId);
            return Result.CreateServiceUnavailable("Falha de comunicação com a API Stone ao consultar o saldo.");
        }
    }

    /// <inheritdoc/>
    public async Task<Result<BankStatementPage>> GetStatementAsync(
        BankStatementRequest request,
        CancellationToken cancellationToken = default)
    {
        if (UseMock)
            return Result.CreateSuccessOk(BuildMockStatement(request.Context.BankAccountId, timeProvider.GetUtcNow()));

        string? bearerToken = ResolveBearerToken(request.Context.DecryptedCredentials);
        if (string.IsNullOrWhiteSpace(bearerToken))
            return Result.CreateBadRequest("Credenciais Stone não configuradas para esta conta bancária.");

        if (string.IsNullOrWhiteSpace(request.Context.ExternalAccountId))
            return Result.CreateBadRequest("Identificador externo da conta Stone é obrigatório.");

        List<string> queryParts = [];
        if (request.StartDate.HasValue)
            queryParts.Add($"start_datetime={Uri.EscapeDataString(request.StartDate.Value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture))}");

        if (request.EndDate.HasValue)
            queryParts.Add($"end_datetime={Uri.EscapeDataString(request.EndDate.Value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture))}");

        if (!string.IsNullOrWhiteSpace(request.Cursor))
            queryParts.Add($"cursor={Uri.EscapeDataString(request.Cursor)}");

        string baseUrl = (settings.Banking?.Stone?.ApiBaseUrl ?? DefaultBaseUrl).TrimEnd('/');
        string query = queryParts.Count > 0 ? $"?{string.Join('&', queryParts)}" : string.Empty;
        string url = $"{baseUrl}/accounts/{Uri.EscapeDataString(request.Context.ExternalAccountId)}/statement{query}";
        HttpClient client = httpClientFactory.CreateClient(LegalHttpClientNames.StoneBanking);
        TimeSpan timeout = ResolveTimeout();
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            using HttpResponseMessage response = await resiliencePipeline.ExecuteAsync(
                async ct =>
                {
                    using HttpRequestMessage httpRequest = new(HttpMethod.Get, url);
                    httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
                    httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    return await client.SendAsync(httpRequest, ct).ConfigureAwait(false);
                },
                cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                int code = (int)response.StatusCode;
                return Result.CreateServiceUnavailable($"A API Stone retornou HTTP {code} ao consultar o extrato.");
            }

            string json = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            BankStatementPage page = ParseStatementJson(json, timeProvider.GetUtcNow());
            return Result.CreateSuccessOk(page);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.CreateRequestTimeout($"A API Stone não respondeu em {(int)timeout.TotalSeconds} segundos.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "HTTP failure querying Stone statement for bank account {BankAccountId}.", request.Context.BankAccountId);
            return Result.CreateServiceUnavailable("Falha de comunicação com a API Stone ao consultar o extrato.");
        }
    }

    private BankStatementPage BuildMockStatement(long bankAccountId, DateTimeOffset now)
    {
        DateTimeOffset day = new(now.UtcDateTime.Year, now.UtcDateTime.Month, now.UtcDateTime.Day, 12, 0, 0, TimeSpan.Zero);
        List<BankStatementEntry> entries =
        [
            new(
                $"stone-mock-pix-{bankAccountId}-{day:yyyyMMdd}-1",
                day.AddHours(-2),
                2500.00m,
                BankTransactionDirections.Credit,
                PaymentRails.Pix,
                "Cliente Exemplo Ltda",
                "12345678000195",
                "Recebimento PIX honorarios mock Stone",
                null,
                null),
            new(
                $"stone-mock-fee-{bankAccountId}-{day:yyyyMMdd}-2",
                day.AddHours(-1),
                12.50m,
                BankTransactionDirections.Debit,
                PaymentRails.Other,
                "Stone Pagamentos S.A.",
                "16501555000157",
                "Tarifa bancaria mock Stone",
                null,
                null)
        ];

        BankBalanceSnapshot balance = new(14850.75m, "BRL", now);
        return new BankStatementPage(entries, null, balance);
    }

    private static BankStatementPage ParseStatementJson(string json, DateTimeOffset fallbackTimestamp)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        List<BankStatementEntry> entries = [];

        if (root.TryGetProperty("data", out JsonElement dataArray) && dataArray.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in dataArray.EnumerateArray())
            {
                string? externalId = ReadStringProperty(item, "id", "entry_id", "external_id");
                if (string.IsNullOrWhiteSpace(externalId))
                    continue;

                decimal rawAmount = ReadDecimalProperty(item, "amount");
                string? operation = ReadStringProperty(item, "operation", "direction", "type");
                string direction = string.Equals(operation, "debit", StringComparison.OrdinalIgnoreCase) || rawAmount < 0m
                    ? BankTransactionDirections.Debit
                    : BankTransactionDirections.Credit;

                string? rawDate = ReadStringProperty(item, "created_at", "occurred_at", "date");
                DateTimeOffset occurredAt = fallbackTimestamp;
                if (!string.IsNullOrWhiteSpace(rawDate)
                    && DateTimeOffset.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset parsedDate))
                {
                    occurredAt = parsedDate;
                }

                string? rail = NormalizeRail(ReadStringProperty(item, "type", "payment_rail", "channel"));
                string? counterpartyName = null;
                string? counterpartyDocument = null;
                if (item.TryGetProperty("counterparty", out JsonElement counterparty) && counterparty.ValueKind == JsonValueKind.Object)
                {
                    counterpartyName = ReadStringProperty(counterparty, "name");
                    counterpartyDocument = ReadStringProperty(counterparty, "document");
                }

                entries.Add(new BankStatementEntry(
                    externalId,
                    occurredAt,
                    Math.Abs(Math.Round(rawAmount, 2, MidpointRounding.AwayFromZero)),
                    direction,
                    rail,
                    counterpartyName,
                    counterpartyDocument,
                    ReadStringProperty(item, "description", "memo"),
                    ReadStringProperty(item, "charge_id", "external_charge_id"),
                    item.GetRawText()));
            }
        }

        string? nextCursor = null;
        if (root.TryGetProperty("cursor", out JsonElement cursorElement) && cursorElement.ValueKind == JsonValueKind.Object)
            nextCursor = ReadStringProperty(cursorElement, "after", "next");

        return new BankStatementPage(entries, nextCursor, null);
    }

    private string? ResolveBearerToken(string? decryptedCredentials)
    {
        if (!string.IsNullOrWhiteSpace(decryptedCredentials))
        {
            string trimmed = decryptedCredentials.Trim();
            if (trimmed.StartsWith('{'))
            {
                try
                {
                    using JsonDocument doc = JsonDocument.Parse(trimmed);
                    string? token = ReadStringProperty(doc.RootElement, "access_token", "client_secret", "token");
                    if (!string.IsNullOrWhiteSpace(token))
                        return token;
                }
                catch (JsonException)
                {
                    return trimmed;
                }
            }

            return trimmed;
        }

        return settings.Banking?.Stone?.ClientSecret;
    }

    private TimeSpan ResolveTimeout()
    {
        int seconds = settings.Banking?.HttpTimeoutSeconds is > 0
            ? settings.Banking.HttpTimeoutSeconds.Value
            : settings.HttpTimeoutSeconds is > 0
                ? settings.HttpTimeoutSeconds.Value
                : DefaultTimeoutSeconds;
        return TimeSpan.FromSeconds(seconds);
    }

    private static string? NormalizeRail(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return PaymentRails.Other;

        string upper = raw.ToUpperInvariant();
        if (upper.Contains("PIX", StringComparison.Ordinal))
            return PaymentRails.Pix;
        if (upper.Contains("TED", StringComparison.Ordinal))
            return PaymentRails.Ted;
        if (upper.Contains("DOC", StringComparison.Ordinal))
            return PaymentRails.Doc;
        if (upper.Contains("BOLETO", StringComparison.Ordinal))
            return PaymentRails.Boleto;
        if (upper.Contains("CARD", StringComparison.Ordinal))
            return PaymentRails.Card;
        if (upper.Contains("INTERNAL", StringComparison.Ordinal))
            return PaymentRails.Internal;
        return PaymentRails.Other;
    }

    private static string? ReadStringProperty(JsonElement obj, params string[] names)
    {
        foreach (string name in names)
        {
            if (obj.TryGetProperty(name, out JsonElement prop) && prop.ValueKind == JsonValueKind.String)
                return prop.GetString();
        }

        return null;
    }

    private static decimal ReadDecimalProperty(JsonElement obj, params string[] names)
    {
        foreach (string name in names)
        {
            if (!obj.TryGetProperty(name, out JsonElement prop))
                continue;

            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out decimal dec))
                return dec;

            if (prop.ValueKind == JsonValueKind.String
                && decimal.TryParse(prop.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal parsed))
            {
                return parsed;
            }
        }

        return 0m;
    }
}
