using System.Text.Json.Serialization;

namespace MelloSilveiraTools.Legal.Integrations.Ai;

/// <summary>
/// Supported AI gateway provider identifiers and task constants.
/// </summary>
public static class AiGatewayConstants
{
    /// <summary>OpenAI provider identifier.</summary>
    public const string ProviderOpenAi = "openai";

    /// <summary>Groq OpenAI-compatible provider identifier.</summary>
    public const string ProviderGroq = "groq";

    /// <summary>OpenRouter OpenAI-compatible provider identifier.</summary>
    public const string ProviderOpenRouter = "openrouter";

    /// <summary>Custom OpenAI-compatible server provider identifier.</summary>
    public const string ProviderCustomOpenAiCompatible = "custom_openai_compatible";

    /// <summary>Google Gemini provider identifier.</summary>
    public const string ProviderGemini = "gemini";

    /// <summary>Anthropic Messages provider identifier.</summary>
    public const string ProviderAnthropic = "anthropic";

    /// <summary>Task identifier for official publication analysis.</summary>
    public const string TaskPublicationAnalysis = "publication_analysis";

    /// <summary>Task identifier for explaining court movements to clients.</summary>
    public const string TaskMovementsExplain = "movements_explain";

    /// <summary>Task identifier for summarizing a vaulted document.</summary>
    public const string TaskDocumentSummary = "document_summary";

    /// <summary>Task identifier for simplifying legal text for clients.</summary>
    public const string TaskSimplifyText = "simplify_text";

    /// <summary>Task identifier for reviewing a draft contract or legal minute.</summary>
    public const string TaskMinutaReview = "minuta_review";

    /// <summary>Task identifier for rewriting a draft contract or legal minute.</summary>
    public const string TaskMinutaRewrite = "minuta_rewrite";

    /// <summary>Ordered confidentiality tiers from least sensitive to most restricted.</summary>
    public static readonly string[] ConfidentialityLevels = ["público", "interno", "confidencial", "restrito"];
}

/// <summary>
/// Non-sensitive summary of a tenant's BYOK AI provider configuration.
/// </summary>
/// <param name="Configured">Indicates whether an active provider and API key (tenant or fallback) are available.</param>
/// <param name="Provider">Configured provider identifier.</param>
/// <param name="ModelName">Configured model name.</param>
/// <param name="CustomBaseUrl">Optional custom base URL for OpenAI-compatible servers.</param>
/// <param name="MaxAllowedConfidentiality">Maximum confidentiality tier permitted for external AI transmission.</param>
/// <param name="MaskPiiBeforeSend">Indicates whether CPF, CNPJ, and email values are masked before sending prompts.</param>
/// <param name="Active">Indicates whether the configuration is active.</param>
/// <param name="ApiKeyLast4">Last four characters of the stored tenant API key, when present.</param>
public sealed record AiProviderConfigSummary(
    bool Configured,
    string Provider,
    string ModelName,
    string? CustomBaseUrl,
    string MaxAllowedConfidentiality,
    bool MaskPiiBeforeSend,
    bool Active,
    string? ApiKeyLast4);

/// <summary>
/// Request payload to create or update a tenant's BYOK AI provider configuration.
/// </summary>
public sealed record SaveAiProviderConfigRequest
{
    /// <summary>Provider identifier (<c>openai</c>, <c>groq</c>, <c>openrouter</c>, <c>custom_openai_compatible</c>, <c>gemini</c>, or <c>anthropic</c>).</summary>
    public required string Provider { get; init; }

    /// <summary>Target model name on the selected provider.</summary>
    public required string ModelName { get; init; }

    /// <summary>Optional base URL required only when <see cref="Provider"/> is <c>custom_openai_compatible</c>.</summary>
    public string? CustomBaseUrl { get; init; }

    /// <summary>Optional plaintext API key to encrypt and persist; omitted to preserve an existing key.</summary>
    public string? ApiKey { get; init; }

    /// <summary>Maximum confidentiality level allowed to be sent to the provider.</summary>
    public string? MaxAllowedConfidentiality { get; init; }

    /// <summary>Indicates whether PII masking is enabled prior to transmission.</summary>
    public bool? MaskPiiBeforeSend { get; init; }

    /// <summary>Indicates whether the provider configuration is active.</summary>
    public bool? Active { get; init; }
}

/// <summary>
/// Request payload to execute an AI legal assistance task.
/// </summary>
public sealed record AiTaskRequest
{
    /// <summary>Task type identifier (see <see cref="AiGatewayConstants"/>).</summary>
    public required string TaskType { get; init; }

    /// <summary>Optional database identifier of the resource (publication, case, or document).</summary>
    public long? ResourceId { get; init; }

    /// <summary>Optional draft message text used by <c>simplify_text</c>.</summary>
    public string? Text { get; init; }

    /// <summary>Optional contract/minute content used by <c>minuta_review</c> and <c>minuta_rewrite</c>.</summary>
    public string? Content { get; init; }

    /// <summary>Optional title associated with <see cref="Content"/>.</summary>
    public string? Title { get; init; }

    /// <summary>Optional confidentiality level override for inline draft tasks.</summary>
    public string? ConfidentialityLevel { get; init; }
}

/// <summary>
/// Result payload produced by an AI provider connectivity test.
/// </summary>
/// <param name="Provider">Provider identifier tested.</param>
/// <param name="ModelName">Model name tested.</param>
/// <param name="LatencyMs">Round-trip latency in milliseconds.</param>
/// <param name="Reply">Trimmed snippet of the provider's response.</param>
public sealed record AiConnectionTestResponse(
    string Provider,
    string ModelName,
    long LatencyMs,
    string Reply);

/// <summary>
/// Result payload produced by legal question search term expansion.
/// </summary>
/// <param name="Terms">Expanded Portuguese legal terms and synonyms.</param>
/// <param name="Provider">Provider identifier used.</param>
/// <param name="ModelName">Model name used.</param>
public sealed record AiQuestionSearchResponse(
    IReadOnlyList<string> Terms,
    string Provider,
    string ModelName);

/// <summary>
/// Result payload produced by <c>IAiGatewayService.ExecuteTaskAsync</c>.
/// </summary>
/// <param name="Text">Raw trimmed textual response from the provider.</param>
/// <param name="StructuredJson">Extracted JSON object substring when the response contains valid JSON; otherwise <see langword="null"/>.</param>
/// <param name="Provider">Provider identifier used.</param>
/// <param name="ModelName">Model name used.</param>
/// <param name="LatencyMs">Round-trip latency in milliseconds.</param>
/// <param name="Masked">Indicates whether PII masking was applied before sending the prompt.</param>
public sealed record AiTaskResponse(
    string Text,
    string? StructuredJson,
    string Provider,
    string ModelName,
    long LatencyMs,
    bool Masked);

internal sealed record OpenAiChatRequest(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("temperature")] double Temperature,
    [property: JsonPropertyName("max_tokens")] int MaxTokens,
    [property: JsonPropertyName("messages")] IReadOnlyList<OpenAiMessage> Messages);

internal sealed record OpenAiMessage(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content);

internal sealed record OpenAiChatResponse(
    [property: JsonPropertyName("choices")] IReadOnlyList<OpenAiChoice>? Choices);

internal sealed record OpenAiChoice(
    [property: JsonPropertyName("message")] OpenAiMessage? Message);

internal sealed record GeminiGenerateRequest(
    [property: JsonPropertyName("contents")] IReadOnlyList<GeminiContent> Contents,
    [property: JsonPropertyName("generationConfig")] GeminiGenerationConfig GenerationConfig);

internal sealed record GeminiContent(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("parts")] IReadOnlyList<GeminiPart> Parts);

internal sealed record GeminiPart(
    [property: JsonPropertyName("text")] string Text);

internal sealed record GeminiGenerationConfig(
    [property: JsonPropertyName("temperature")] double Temperature,
    [property: JsonPropertyName("maxOutputTokens")] int MaxOutputTokens);

internal sealed record GeminiGenerateResponse(
    [property: JsonPropertyName("candidates")] IReadOnlyList<GeminiCandidate>? Candidates);

internal sealed record GeminiCandidate(
    [property: JsonPropertyName("content")] GeminiContent? Content);

internal sealed record AnthropicMessagesRequest(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("max_tokens")] int MaxTokens,
    [property: JsonPropertyName("temperature")] double Temperature,
    [property: JsonPropertyName("system")] string System,
    [property: JsonPropertyName("messages")] IReadOnlyList<OpenAiMessage> Messages);

internal sealed record AnthropicMessagesResponse(
    [property: JsonPropertyName("content")] IReadOnlyList<AnthropicContentBlock>? Content);

internal sealed record AnthropicContentBlock(
    [property: JsonPropertyName("text")] string? Text);

internal sealed record AiQuestionTermsPayload(
    [property: JsonPropertyName("terms")] IReadOnlyList<string>? Terms);

internal sealed record AiPublicationAnalysisPayload(
    [property: JsonPropertyName("summary_points")] IReadOnlyList<string> SummaryPoints,
    [property: JsonPropertyName("act_type")] string ActType,
    [property: JsonPropertyName("suggested_days")] int SuggestedDays,
    [property: JsonPropertyName("counting_rule")] string CountingRule,
    [property: JsonPropertyName("next_step")] string NextStep);

internal sealed record AiMinutaReviewPayload(
    [property: JsonPropertyName("risks")] IReadOnlyList<string> Risks,
    [property: JsonPropertyName("missing_clauses")] IReadOnlyList<string> MissingClauses,
    [property: JsonPropertyName("suggestions")] IReadOnlyList<string> Suggestions);

internal sealed record AiDocumentSummaryPayload(
    [property: JsonPropertyName("executive_summary")] string ExecutiveSummary,
    [property: JsonPropertyName("dates")] IReadOnlyList<string> Dates,
    [property: JsonPropertyName("attention_points")] IReadOnlyList<string> AttentionPoints);
