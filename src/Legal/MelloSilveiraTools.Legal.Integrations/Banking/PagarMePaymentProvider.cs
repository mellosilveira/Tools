using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Legal.Finance.Constants;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MelloSilveiraTools.Legal.Integrations.Banking;

/// <summary>
/// Pagar.me API V5 payment provider implementing <see cref="IPaymentProvider"/> with Basic authentication,
/// Polly v8 resilience, constant-time HMAC-SHA256 webhook verification, and deterministic mock mode.
/// </summary>
/// <param name="logger">Logger for Pagar.me API diagnostics.</param>
/// <param name="httpClientFactory">Factory creating the named <see cref="LegalHttpClientNames.PagarMe"/> client.</param>
/// <param name="timeProvider">Mandatory clock abstraction.</param>
/// <param name="resiliencePipeline">Dedicated Polly v8 HTTP resilience pipeline.</param>
/// <param name="settings">Legal integration settings.</param>
public sealed class PagarMePaymentProvider(
    ILogger<PagarMePaymentProvider> logger,
    IHttpClientFactory httpClientFactory,
    TimeProvider timeProvider,
    LegalHttpResiliencePipeline resiliencePipeline,
    LegalIntegrationsSettings settings) : IPaymentProvider
{
    /// <summary>Canonical provider key for Pagar.me API V5.</summary>
    public const string CanonicalProviderName = "pagarme";

    private const string DefaultBaseUrl = "https://api.pagar.me/core/v5";
    private const int DefaultTimeoutSeconds = 20;

    /// <inheritdoc/>
    public string ProviderName => CanonicalProviderName;

    /// <inheritdoc/>
    public bool Return200OkOnWebhook => settings.Banking?.PagarMe?.Return200OkOnWebhook ?? false;

    private bool UseMock => settings.UseMockIntegrations || (settings.Banking?.UseMockBanking ?? false);

    /// <inheritdoc/>
    public async Task<Result<PaymentChargeResult>> CreateChargeAsync(
        CreatePaymentChargeProviderRequest request,
        CancellationToken cancellationToken = default)
    {
        string normalizedMethod = NormalizePaymentMethod(request.PaymentMethod);
        if (UseMock)
            return Result.CreateSuccessOk(BuildMockCharge(request, normalizedMethod));

        string? secretKey = settings.Banking?.PagarMe?.ClientSecret;
        if (string.IsNullOrWhiteSpace(secretKey))
            return Result.CreateBadRequest("Pagar.me ClientSecret não configurado.");

        int amountCents = ToCents(request.Amount);
        string customerDocument = ExtractDigits(request.CustomerDocument);
        string customerType = customerDocument.Length == 14 ? "company" : "individual";
        PagarMeCreateOrderRequest payload = new(
            new PagarMeCustomerDto(
                string.IsNullOrWhiteSpace(request.CustomerName) ? "Cliente" : request.CustomerName.Trim(),
                request.CustomerEmail,
                string.IsNullOrEmpty(customerDocument) ? null : customerDocument,
                customerType),
            [
                new PagarMeItemDto(
                    amountCents,
                    request.Description,
                    1,
                    $"ft-{request.FinancialTransactionId}")
            ],
            [
                new PagarMePaymentDto(
                    normalizedMethod,
                    normalizedMethod == "pix" ? new PagarMePixDto(86400) : null,
                    normalizedMethod == "boleto"
                        ? new PagarMeBoletoDto(
                            request.Description,
                            request.DueDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                        : null)
            ]);

        string bodyJson = JsonSerializer.Serialize(payload, LegalIntegrationsJsonContext.Default.PagarMeCreateOrderRequest);
        string baseUrl = (settings.Banking?.PagarMe?.ApiBaseUrl ?? DefaultBaseUrl).TrimEnd('/');
        string url = $"{baseUrl}/orders";

        return await SendChargeRequestAsync(HttpMethod.Post, url, secretKey, bodyJson, request.Amount, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<Result<PaymentSubscriptionResult>> CreateSubscriptionAsync(
        CreatePaymentSubscriptionProviderRequest request,
        CancellationToken cancellationToken = default)
    {
        string normalizedMethod = NormalizePaymentMethod(request.PaymentMethod);
        if (UseMock)
        {
            string mockId = $"sub_mock_{request.CompanyId}_{request.FeeAgreementId}_{request.FirstDueDate:yyyyMMdd}";
            PaymentSubscriptionResult mockResult = new(
                mockId,
                CanonicalProviderName,
                "active",
                Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero),
                request.FirstDueDate,
                $"https://mock.pagar.me/subscriptions/{mockId}");
            return Result.CreateSuccessOk(mockResult);
        }

        string? secretKey = settings.Banking?.PagarMe?.ClientSecret;
        if (string.IsNullOrWhiteSpace(secretKey))
            return Result.CreateBadRequest("Pagar.me ClientSecret não configurado.");

        int amountCents = ToCents(request.Amount);
        string customerDocument = ExtractDigits(request.CustomerDocument);
        string customerType = customerDocument.Length == 14 ? "company" : "individual";
        PagarMeCreateSubscriptionRequest payload = new(
            normalizedMethod,
            "month",
            1,
            "prepaid",
            request.FirstDueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            request.BillingCycles,
            new PagarMeCustomerDto(
                string.IsNullOrWhiteSpace(request.CustomerName) ? "Cliente" : request.CustomerName.Trim(),
                request.CustomerEmail,
                string.IsNullOrEmpty(customerDocument) ? null : customerDocument,
                customerType),
            [
                new PagarMeSubscriptionItemDto(
                    request.Description,
                    1,
                    new PagarMePricingSchemeDto(amountCents))
            ]);

        string bodyJson = JsonSerializer.Serialize(payload, LegalIntegrationsJsonContext.Default.PagarMeCreateSubscriptionRequest);
        string baseUrl = (settings.Banking?.PagarMe?.ApiBaseUrl ?? DefaultBaseUrl).TrimEnd('/');
        string url = $"{baseUrl}/subscriptions";
        HttpClient client = httpClientFactory.CreateClient(LegalHttpClientNames.PagarMe);
        TimeSpan timeout = ResolveTimeout();
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            using HttpResponseMessage response = await resiliencePipeline.ExecuteAsync(
                async ct =>
                {
                    using HttpRequestMessage httpRequest = new(HttpMethod.Post, url);
                    ApplyAuthHeader(httpRequest, secretKey);
                    httpRequest.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");
                    return await client.SendAsync(httpRequest, ct).ConfigureAwait(false);
                },
                cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                int code = (int)response.StatusCode;
                return Result.CreateServiceUnavailable($"Pagar.me retornou HTTP {code} ao criar a assinatura.");
            }

            string responseJson = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(responseJson);
            string subId = ReadStringProperty(doc.RootElement, "id") ?? string.Empty;
            string status = ReadStringProperty(doc.RootElement, "status") ?? "active";
            PaymentSubscriptionResult result = new(
                subId,
                CanonicalProviderName,
                status,
                Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero),
                request.FirstDueDate,
                ReadStringProperty(doc.RootElement, "url"));
            return Result.CreateSuccessOk(result);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.CreateRequestTimeout($"Pagar.me não respondeu em {(int)timeout.TotalSeconds} segundos.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "HTTP failure creating Pagar.me subscription for agreement {AgreementId}.", request.FeeAgreementId);
            return Result.CreateServiceUnavailable("Falha de comunicação com o Pagar.me ao criar a assinatura.");
        }
    }

    /// <inheritdoc/>
    public async Task<Result<PaymentChargeResult>> GetChargeAsync(
        string externalChargeId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(externalChargeId))
            return Result.CreateBadRequest("Identificador da cobrança é obrigatório.");

        if (UseMock)
        {
            PaymentChargeResult mock = new(
                externalChargeId,
                CanonicalProviderName,
                "pending",
                0m,
                $"https://mock.pagar.me/pay/{externalChargeId}",
                null,
                null,
                null,
                null,
                null);
            return Result.CreateSuccessOk(mock);
        }

        string? secretKey = settings.Banking?.PagarMe?.ClientSecret;
        if (string.IsNullOrWhiteSpace(secretKey))
            return Result.CreateBadRequest("Pagar.me ClientSecret não configurado.");

        string baseUrl = (settings.Banking?.PagarMe?.ApiBaseUrl ?? DefaultBaseUrl).TrimEnd('/');
        string url = $"{baseUrl}/charges/{Uri.EscapeDataString(externalChargeId)}";
        return await SendChargeRequestAsync(HttpMethod.Get, url, secretKey, null, 0m, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<Result<bool>> CancelChargeAsync(
        string externalChargeId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(externalChargeId))
            return Result.CreateBadRequest("Identificador da cobrança é obrigatório.");

        if (UseMock)
            return Result.CreateSuccessOk(true);

        string? secretKey = settings.Banking?.PagarMe?.ClientSecret;
        if (string.IsNullOrWhiteSpace(secretKey))
            return Result.CreateBadRequest("Pagar.me ClientSecret não configurado.");

        string baseUrl = (settings.Banking?.PagarMe?.ApiBaseUrl ?? DefaultBaseUrl).TrimEnd('/');
        string url = $"{baseUrl}/charges/{Uri.EscapeDataString(externalChargeId)}";
        HttpClient client = httpClientFactory.CreateClient(LegalHttpClientNames.PagarMe);
        TimeSpan timeout = ResolveTimeout();
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            using HttpResponseMessage response = await resiliencePipeline.ExecuteAsync(
                async ct =>
                {
                    using HttpRequestMessage httpRequest = new(HttpMethod.Delete, url);
                    ApplyAuthHeader(httpRequest, secretKey);
                    return await client.SendAsync(httpRequest, ct).ConfigureAwait(false);
                },
                cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                int code = (int)response.StatusCode;
                return Result.CreateServiceUnavailable($"Pagar.me retornou HTTP {code} ao cancelar a cobrança.");
            }

            return Result.CreateSuccessOk(true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.CreateRequestTimeout($"Pagar.me não respondeu em {(int)timeout.TotalSeconds} segundos.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "HTTP failure cancelling Pagar.me charge {ChargeId}.", externalChargeId);
            return Result.CreateServiceUnavailable("Falha de comunicação com o Pagar.me ao cancelar a cobrança.");
        }
    }

    /// <inheritdoc/>
    public bool VerifyWebhookSignature(string rawPayload, string? signatureHeader)
    {
        string? secret = settings.Banking?.PagarMe?.WebhookSecret;
        if (string.IsNullOrWhiteSpace(secret))
            return false;

        if (string.IsNullOrWhiteSpace(signatureHeader))
            return false;

        string candidateHex = signatureHeader.Trim();
        if (candidateHex.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
            candidateHex = candidateHex[7..].Trim();

        byte[] candidateBytes;
        try
        {
            candidateBytes = Convert.FromHexString(candidateHex);
        }
        catch (FormatException)
        {
            return false;
        }

        byte[] keyBytes = Encoding.UTF8.GetBytes(secret);
        byte[] payloadBytes = Encoding.UTF8.GetBytes(rawPayload);
        byte[] computedBytes = HMACSHA256.HashData(keyBytes, payloadBytes);

        return CryptographicOperations.FixedTimeEquals(computedBytes, candidateBytes);
    }

    /// <inheritdoc/>
    public Result<ParsedWebhookEvent> ParseWebhookEvent(string rawPayload)
    {
        if (string.IsNullOrWhiteSpace(rawPayload))
            return Result.CreateBadRequest("Corpo do webhook vazio.");

        try
        {
            using JsonDocument doc = JsonDocument.Parse(rawPayload);
            JsonElement root = doc.RootElement;
            string? eventId = ReadStringProperty(root, "id");
            string? eventType = ReadStringProperty(root, "type");

            if (string.IsNullOrWhiteSpace(eventId) || string.IsNullOrWhiteSpace(eventType))
                return Result.CreateBadRequest("Webhook inválido: campos 'id' e 'type' são obrigatórios.");

            string? chargeId = null;
            decimal? amount = null;
            string? paymentRail = null;
            string? counterpartyName = null;
            string? counterpartyDocument = null;
            string? description = null;
            DateTimeOffset occurredAt = timeProvider.GetUtcNow();

            string? rawCreatedAt = ReadStringProperty(root, "created_at");
            if (!string.IsNullOrWhiteSpace(rawCreatedAt)
                && DateTimeOffset.TryParse(rawCreatedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset parsedCreatedAt))
            {
                occurredAt = parsedCreatedAt;
            }

            if (root.TryGetProperty("data", out JsonElement data) && data.ValueKind == JsonValueKind.Object)
            {
                chargeId = ReadStringProperty(data, "id", "charge_id");
                if (data.TryGetProperty("amount", out JsonElement amountEl) && amountEl.ValueKind == JsonValueKind.Number && amountEl.TryGetInt64(out long cents))
                    amount = Math.Round(cents / 100m, 2, MidpointRounding.AwayFromZero);

                paymentRail = NormalizeRailFromWebhook(ReadStringProperty(data, "payment_method"));
                description = ReadStringProperty(data, "description");

                if (data.TryGetProperty("customer", out JsonElement customer) && customer.ValueKind == JsonValueKind.Object)
                {
                    counterpartyName = ReadStringProperty(customer, "name");
                    counterpartyDocument = ReadStringProperty(customer, "document");
                }

                string? rawPaidAt = ReadStringProperty(data, "paid_at");
                if (!string.IsNullOrWhiteSpace(rawPaidAt)
                    && DateTimeOffset.TryParse(rawPaidAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset parsedPaidAt))
                {
                    occurredAt = parsedPaidAt;
                }
            }

            bool isSettlement = eventType.Equals("charge.paid", StringComparison.OrdinalIgnoreCase)
                || eventType.Equals("order.paid", StringComparison.OrdinalIgnoreCase)
                || eventType.Equals("invoice.paid", StringComparison.OrdinalIgnoreCase);

            ParsedWebhookEvent parsed = new(
                eventId,
                eventType,
                chargeId,
                amount,
                BankTransactionDirections.Credit,
                paymentRail,
                occurredAt,
                counterpartyName,
                counterpartyDocument,
                description ?? $"Webhook Pagar.me {eventType}",
                isSettlement);

            return Result.CreateSuccessOk(parsed);
        }
        catch (JsonException)
        {
            return Result.CreateBadRequest("Corpo do webhook não é um JSON válido.");
        }
    }

    private async Task<Result<PaymentChargeResult>> SendChargeRequestAsync(
        HttpMethod method,
        string url,
        string secretKey,
        string? bodyJson,
        decimal fallbackAmount,
        CancellationToken cancellationToken)
    {
        HttpClient client = httpClientFactory.CreateClient(LegalHttpClientNames.PagarMe);
        TimeSpan timeout = ResolveTimeout();
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            using HttpResponseMessage response = await resiliencePipeline.ExecuteAsync(
                async ct =>
                {
                    using HttpRequestMessage httpRequest = new(method, url);
                    ApplyAuthHeader(httpRequest, secretKey);
                    if (bodyJson is not null)
                        httpRequest.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");
                    return await client.SendAsync(httpRequest, ct).ConfigureAwait(false);
                },
                cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                int code = (int)response.StatusCode;
                return Result.CreateServiceUnavailable($"Pagar.me retornou HTTP {code} ao processar a cobrança.");
            }

            string responseJson = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            PaymentChargeResult parsed = ParseChargeResponse(responseJson, fallbackAmount);
            return Result.CreateSuccessOk(parsed);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.CreateRequestTimeout($"Pagar.me não respondeu em {(int)timeout.TotalSeconds} segundos.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "HTTP failure calling Pagar.me endpoint {Url}.", url);
            return Result.CreateServiceUnavailable("Falha de comunicação com o Pagar.me.");
        }
    }

    private PaymentChargeResult BuildMockCharge(CreatePaymentChargeProviderRequest request, string normalizedMethod)
    {
        decimal rounded = Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
        string chargeId = $"ch_mock_{request.CompanyId}_{request.FinancialTransactionId}";
        string? pixQr = normalizedMethod == "pix" ? $"https://mock.pagar.me/pix/qr/{chargeId}.png" : null;
        string? pixCopyPaste = normalizedMethod == "pix"
            ? $"00020126580014BR.GOV.BCB.PIX0136mock-{chargeId}520400005303986540{rounded.ToString("0.00", CultureInfo.InvariantCulture)}5802BR5913ESCRITORIO6009SAO PAULO62070503***6304MOCK"
            : null;
        string? boletoBarcode = normalizedMethod == "boleto"
            ? $"23793.38128 60000.000003 00000.000400 1 99990000{ToCents(rounded):D10}"
            : null;
        string? boletoUrl = normalizedMethod == "boleto"
            ? $"https://mock.pagar.me/boleto/{chargeId}.pdf"
            : null;

        return new PaymentChargeResult(
            chargeId,
            CanonicalProviderName,
            "pending",
            rounded,
            $"https://mock.pagar.me/pay/{chargeId}",
            pixQr,
            pixCopyPaste,
            boletoBarcode,
            boletoUrl,
            null);
    }

    private static PaymentChargeResult ParseChargeResponse(string json, decimal fallbackAmount)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        JsonElement chargeElement = root;
        if (root.TryGetProperty("charges", out JsonElement charges) && charges.ValueKind == JsonValueKind.Array && charges.GetArrayLength() > 0)
            chargeElement = charges[0];

        string chargeId = ReadStringProperty(chargeElement, "id") ?? ReadStringProperty(root, "id") ?? string.Empty;
        string status = ReadStringProperty(chargeElement, "status") ?? "pending";
        decimal amount = fallbackAmount;
        if (chargeElement.TryGetProperty("amount", out JsonElement amountEl) && amountEl.ValueKind == JsonValueKind.Number && amountEl.TryGetInt64(out long cents))
            amount = Math.Round(cents / 100m, 2, MidpointRounding.AwayFromZero);

        string? paymentLinkUrl = null;
        string? pixQrCode = null;
        string? pixCopyPaste = null;
        string? boletoBarcode = null;
        string? boletoUrl = null;

        if (chargeElement.TryGetProperty("last_transaction", out JsonElement lastTx) && lastTx.ValueKind == JsonValueKind.Object)
        {
            pixQrCode = ReadStringProperty(lastTx, "qr_code_url");
            pixCopyPaste = ReadStringProperty(lastTx, "qr_code");
            boletoBarcode = ReadStringProperty(lastTx, "line", "barcode");
            boletoUrl = ReadStringProperty(lastTx, "pdf", "url");
            paymentLinkUrl = ReadStringProperty(lastTx, "url") ?? boletoUrl;
        }

        DateTimeOffset? paidAt = null;
        string? rawPaidAt = ReadStringProperty(chargeElement, "paid_at");
        if (!string.IsNullOrWhiteSpace(rawPaidAt)
            && DateTimeOffset.TryParse(rawPaidAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset parsedPaidAt))
        {
            paidAt = parsedPaidAt;
        }

        return new PaymentChargeResult(
            chargeId,
            CanonicalProviderName,
            status,
            amount,
            paymentLinkUrl,
            pixQrCode,
            pixCopyPaste,
            boletoBarcode,
            boletoUrl,
            paidAt);
    }

    private static void ApplyAuthHeader(HttpRequestMessage request, string secretKey)
    {
        byte[] bytes = Encoding.UTF8.GetBytes($"{secretKey}:");
        string encoded = Convert.ToBase64String(bytes);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", encoded);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    private static int ToCents(decimal amount)
        => (int)Math.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);

    private static string NormalizePaymentMethod(string? method)
        => (method ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "boleto" => "boleto",
            "cartao" or "credit_card" or "card" => "credit_card",
            _ => "pix"
        };

    private static string NormalizeRailFromWebhook(string? method)
        => (method ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "pix" => PaymentRails.Pix,
            "boleto" => PaymentRails.Boleto,
            "credit_card" or "debit_card" or "card" => PaymentRails.Card,
            _ => PaymentRails.Other
        };

    private static string ExtractDigits(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        StringBuilder builder = new(input.Length);
        foreach (char c in input)
        {
            if (char.IsAsciiDigit(c))
                builder.Append(c);
        }

        return builder.ToString();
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

    private static string? ReadStringProperty(JsonElement obj, params string[] names)
    {
        foreach (string name in names)
        {
            if (obj.TryGetProperty(name, out JsonElement prop) && prop.ValueKind == JsonValueKind.String)
                return prop.GetString();
        }

        return null;
    }
}
