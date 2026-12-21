using MelloSilveiraTools.Legal.Integrations.Ai;
using MelloSilveiraTools.Legal.Integrations.Banking;
using MelloSilveiraTools.Legal.Integrations.Bcb;
using MelloSilveiraTools.Legal.Integrations.BrasilApi;
using MelloSilveiraTools.Legal.Integrations.Datajud;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MelloSilveiraTools.Legal.Integrations.Infrastructure;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> covering all wire payloads and internal JSON blobs
/// used by <c>MelloSilveiraTools.Legal.Integrations</c> for full Native AOT compatibility.
/// </summary>
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(OpenAiChatRequest))]
[JsonSerializable(typeof(OpenAiChatResponse))]
[JsonSerializable(typeof(GeminiGenerateRequest))]
[JsonSerializable(typeof(GeminiGenerateResponse))]
[JsonSerializable(typeof(AnthropicMessagesRequest))]
[JsonSerializable(typeof(AnthropicMessagesResponse))]
[JsonSerializable(typeof(AiQuestionTermsPayload))]
[JsonSerializable(typeof(AiPublicationAnalysisPayload))]
[JsonSerializable(typeof(AiMinutaReviewPayload))]
[JsonSerializable(typeof(AiDocumentSummaryPayload))]
[JsonSerializable(typeof(List<BcbRawRow>))]
[JsonSerializable(typeof(BrasilApiRawCnpj))]
[JsonSerializable(typeof(BrasilApiRawCep))]
[JsonSerializable(typeof(List<BrasilApiRawBank>))]
[JsonSerializable(typeof(List<BrasilApiRawHoliday>))]
[JsonSerializable(typeof(BrasilApiRawState))]
[JsonSerializable(typeof(DatajudSearchRequest))]
[JsonSerializable(typeof(PagarMeCreateOrderRequest))]
[JsonSerializable(typeof(PagarMeCreateSubscriptionRequest))]
[JsonSerializable(typeof(BankingAuditDetails))]
[JsonSerializable(typeof(OfxRawLinePayload))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(UserAccessAuditDetails))]
internal sealed partial class LegalIntegrationsJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Internal audit details payload persisted to <c>audit_logs.details_json</c> during user access updates.
/// </summary>
/// <param name="TargetUserId">Target user identifier updated.</param>
/// <param name="Role">Assigned tenant role.</param>
/// <param name="AccessLevel">Assigned coarse access level.</param>
/// <param name="Status">Assigned membership status.</param>
/// <param name="AllowedLevels">Assigned confidentiality levels.</param>
/// <param name="LinkedClientId">Optional linked client identifier for <c>ClientPortal</c>.</param>
internal sealed record UserAccessAuditDetails(
    long TargetUserId,
    string Role,
    string AccessLevel,
    string Status,
    IReadOnlyList<string>? AllowedLevels,
    long? LinkedClientId);
