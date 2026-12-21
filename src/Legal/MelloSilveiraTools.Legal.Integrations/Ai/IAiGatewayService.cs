using MelloSilveiraTools.Core.Models;

namespace MelloSilveiraTools.Legal.Integrations.Ai;

/// <summary>
/// Multi-tenant BYOK AI gateway service ported from the <c>aiGateway</c> edge function.
/// Supports OpenAI, Groq, OpenRouter, custom OpenAI-compatible servers, Google Gemini, and Anthropic.
/// </summary>
public interface IAiGatewayService
{
    /// <summary>
    /// Returns a non-sensitive summary of the active AI provider configuration for <paramref name="companyId"/>.
    /// </summary>
    /// <param name="companyId">Tenant company identifier.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Summary of the tenant's configured AI provider.</returns>
    Task<Result<AiProviderConfigSummary>> GetConfigAsync(
        long companyId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates, encrypts credentials for, and persists a tenant's BYOK AI provider configuration.
    /// When <paramref name="existingConfigId"/> is provided, updates that record in place (including provider renames)
    /// and returns a conflict if another record already uses the target provider for the same company.
    /// </summary>
    /// <param name="request">Provider configuration details.</param>
    /// <param name="companyId">Tenant company identifier.</param>
    /// <param name="actorUserId">Identifier of the administrator performing the update.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <param name="existingConfigId">Optional identifier of an existing configuration record to update in place.</param>
    /// <returns>Summary of the saved AI provider configuration.</returns>
    Task<Result<AiProviderConfigSummary>> SaveConfigAsync(
        SaveAiProviderConfigRequest request,
        long companyId,
        long actorUserId,
        CancellationToken cancellationToken = default,
        long? existingConfigId = null);

    /// <summary>
    /// Performs a lightweight connectivity check against the tenant's active AI provider.
    /// </summary>
    /// <param name="companyId">Tenant company identifier.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Connectivity diagnostic payload including measured latency.</returns>
    Task<Result<AiConnectionTestResponse>> TestConnectionAsync(
        long companyId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Expands a legal study query into related Portuguese legal terms and synonyms.
    /// </summary>
    /// <param name="query">User search topic.</param>
    /// <param name="companyId">Tenant company identifier.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Expanded search terms list.</returns>
    Task<Result<AiQuestionSearchResponse>> ExpandQuestionSearchAsync(
        string query,
        long companyId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes a supported legal AI task while enforcing confidentiality tiers, PII masking, and audit logging.
    /// </summary>
    /// <param name="request">AI task execution request.</param>
    /// <param name="companyId">Tenant company identifier.</param>
    /// <param name="actorUserId">Identifier of the authenticated user invoking AI.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Generated text and optional extracted structured JSON payload.</returns>
    Task<Result<AiTaskResponse>> ExecuteTaskAsync(
        AiTaskRequest request,
        long companyId,
        long actorUserId,
        CancellationToken cancellationToken = default);
}
