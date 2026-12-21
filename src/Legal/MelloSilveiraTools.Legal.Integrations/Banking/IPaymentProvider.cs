using MelloSilveiraTools.Core.Models;

namespace MelloSilveiraTools.Legal.Integrations.Banking;

/// <summary>
/// Provider-agnostic abstraction for emitting charges, managing recurring subscriptions,
/// verifying webhook HMAC signatures, and parsing inbound payment events.
/// </summary>
public interface IPaymentProvider
{
    /// <summary>
    /// Canonical provider key (e.g., <c>pagarme</c>).
    /// </summary>
    string ProviderName { get; }

    /// <summary>
    /// When <see langword="true"/>, webhook ingestion returns HTTP <c>200 OK</c> instead of the default <c>202 Accepted</c>.
    /// </summary>
    bool Return200OkOnWebhook { get; }

    /// <summary>
    /// Creates a PIX, Boleto, or Card charge for a single financial transaction (e.g., <c>fixo_parcelado</c>).
    /// </summary>
    /// <param name="request">Charge parameters.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Normalized charge metadata including PIX QR/copy-paste or Boleto barcode/URL when available.</returns>
    Task<Result<PaymentChargeResult>> CreateChargeAsync(
        CreatePaymentChargeProviderRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a recurring subscription for a <c>partido_mensal</c> fee agreement.
    /// </summary>
    /// <param name="request">Subscription parameters.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Normalized subscription identifier and billing status.</returns>
    Task<Result<PaymentSubscriptionResult>> CreateSubscriptionAsync(
        CreatePaymentSubscriptionProviderRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves the latest charge status and metadata by provider charge identifier.
    /// </summary>
    /// <param name="externalChargeId">Provider charge identifier.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Normalized charge details.</returns>
    Task<Result<PaymentChargeResult>> GetChargeAsync(
        string externalChargeId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cancels an open charge by provider charge identifier.
    /// </summary>
    /// <param name="externalChargeId">Provider charge identifier.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns><see langword="true"/> when the charge was cancelled.</returns>
    Task<Result<bool>> CancelChargeAsync(
        string externalChargeId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies the inbound webhook signature using constant-time HMAC-SHA256 comparison.
    /// </summary>
    /// <param name="rawPayload">Verbatim raw HTTP request body.</param>
    /// <param name="signatureHeader">Signature header sent by the provider.</param>
    /// <returns><see langword="true"/> when the signature is valid.</returns>
    bool VerifyWebhookSignature(string rawPayload, string? signatureHeader);

    /// <summary>
    /// Parses a raw webhook JSON payload into a normalized event record.
    /// </summary>
    /// <param name="rawPayload">Verbatim raw HTTP request body.</param>
    /// <returns>The parsed normalized event or a bad-request result.</returns>
    Result<ParsedWebhookEvent> ParseWebhookEvent(string rawPayload);
}
