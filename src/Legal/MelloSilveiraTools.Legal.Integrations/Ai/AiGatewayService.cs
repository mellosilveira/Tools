using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Legal.Entities;
using MelloSilveiraTools.Legal.Filters;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MelloSilveiraTools.Legal.Integrations.Ai;

/// <summary>
/// Thread-safe, Native AOT-compatible BYOK AI gateway service supporting OpenAI-compatible providers,
/// Google Gemini, Anthropic, PII masking, confidentiality enforcement, Polly v8 resilience, and offline mock mode.
/// </summary>
/// <param name="logger">Logger for diagnostics and audit failure warnings.</param>
/// <param name="repository">Repository used to load tenant configs, legal resources, and persist audit logs.</param>
/// <param name="secretProtector">Reversible AES-256-GCM protector for tenant API keys.</param>
/// <param name="httpClientFactory">Factory creating the named <see cref="LegalHttpClientNames.AiGateway"/> client.</param>
/// <param name="timeProvider">Mandatory clock abstraction for timestamps and latency measurement.</param>
/// <param name="resiliencePipeline">Dedicated Polly v8 HTTP resilience pipeline.</param>
/// <param name="settings">Legal integration settings.</param>
public sealed partial class AiGatewayService(
    ILogger<AiGatewayService> logger,
    IRepository repository,
    ILegalSecretProtector secretProtector,
    IHttpClientFactory httpClientFactory,
    TimeProvider timeProvider,
    LegalHttpResiliencePipeline resiliencePipeline,
    LegalIntegrationsSettings settings) : IAiGatewayService
{
    private const string DefaultOpenAiBaseUrl = "https://api.openai.com/v1";
    private const string DefaultGroqBaseUrl = "https://api.groq.com/openai/v1";
    private const string DefaultOpenRouterBaseUrl = "https://openrouter.ai/api/v1";
    private const string DefaultGeminiBaseUrl = "https://generativelanguage.googleapis.com/v1beta";
    private const string DefaultAnthropicBaseUrl = "https://api.anthropic.com/v1";
    private const int DefaultTimeoutSeconds = 45;
    private const int MaxDraftSimplifyLength = 4000;
    private const int MaxDraftMinutaLength = 14000;

    /// <inheritdoc/>
    public async Task<Result<AiProviderConfigSummary>> GetConfigAsync(
        long companyId,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Identificador de empresa inválido.");

        AiProviderConfigEntity? config = await LoadActiveOrFirstConfigAsync(companyId, cancellationToken).ConfigureAwait(false);
        AiProviderConfigSummary summary = SummarizeConfig(config);
        return Result.CreateSuccessOk(summary);
    }

    /// <inheritdoc/>
    public async Task<Result<AiProviderConfigSummary>> SaveConfigAsync(
        SaveAiProviderConfigRequest request,
        long companyId,
        long actorUserId,
        CancellationToken cancellationToken = default,
        long? existingConfigId = null)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Identificador de empresa inválido.");

        string provider = (request.Provider ?? string.Empty).Trim().ToLowerInvariant();
        if (!IsSupportedProvider(provider))
            return Result.CreateBadRequest("Selecione um provedor válido.");

        string modelName = CleanWhitespace(request.ModelName);
        if (string.IsNullOrEmpty(modelName))
            return Result.CreateBadRequest("Informe o nome do modelo.");

        string customBaseUrl = CleanWhitespace(request.CustomBaseUrl);
        if (provider == AiGatewayConstants.ProviderCustomOpenAiCompatible && string.IsNullOrEmpty(customBaseUrl))
            return Result.CreateBadRequest("Informe a URL base do servidor compatível com OpenAI.");

        string plainApiKey = (request.ApiKey ?? string.Empty).Trim();
        AiProviderConfigFilter providerFilter = new() { CompanyId = companyId, Provider = provider };
        AiProviderConfigEntity? byProvider = await repository
            .GetFirstOrDefaultAsync<AiProviderConfigEntity, AiProviderConfigFilter>(providerFilter, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        AiProviderConfigEntity? existing;
        if (existingConfigId.HasValue && existingConfigId.Value > 0)
        {
            existing = await repository.GetAsync<AiProviderConfigEntity>(existingConfigId.Value, cancellationToken).ConfigureAwait(false);
            if (existing is null || existing.CompanyId != companyId)
                return Result.CreateNotFound($"Configuração de IA '{existingConfigId.Value}' não encontrada.");

            if (byProvider is not null && byProvider.Id != existing.Id)
                return Result.CreateConflict($"Já existe uma configuração de IA para o provedor '{provider}' nesta empresa.");
        }
        else
        {
            existing = byProvider;
        }

        if (string.IsNullOrEmpty(plainApiKey) && string.IsNullOrEmpty(existing?.ApiKeyEncrypted))
            return Result.CreateBadRequest("Informe a chave de API do provedor.");

        string? encryptedKey = existing?.ApiKeyEncrypted;
        string? last4 = existing?.ApiKeyLast4;
        if (!string.IsNullOrEmpty(plainApiKey))
        {
            encryptedKey = secretProtector.Encrypt(plainApiKey);
            last4 = plainApiKey.Length >= 4 ? plainApiKey[^4..] : plainApiKey;
        }

        string maxLevel = !string.IsNullOrWhiteSpace(request.MaxAllowedConfidentiality)
            && AiGatewayConstants.ConfidentialityLevels.Contains(request.MaxAllowedConfidentiality, StringComparer.Ordinal)
            ? request.MaxAllowedConfidentiality
            : "confidencial";

        DateTimeOffset now = timeProvider.GetUtcNow();
        AiProviderConfigEntity toSave = new()
        {
            Id = existing?.Id ?? 0,
            CreationTimestamp = existing?.CreationTimestamp ?? now,
            CompanyId = companyId,
            Provider = provider,
            ModelName = modelName,
            ApiKeyEncrypted = encryptedKey,
            ApiKeyLast4 = last4,
            CustomBaseUrl = provider == AiGatewayConstants.ProviderCustomOpenAiCompatible ? customBaseUrl : null,
            MaxAllowedConfidentiality = maxLevel,
            MaskPiiBeforeSend = request.MaskPiiBeforeSend ?? true,
            Active = request.Active ?? true,
            UpdatedAt = now,
            UpdatedByUserId = actorUserId > 0 ? actorUserId : null
        };

        if (existing is null)
        {
            long insertedId = await repository.InsertAsync(toSave, cancellationToken).ConfigureAwait(false);
            toSave = toSave with { Id = insertedId };
        }
        else
        {
            await repository.TryUpdateAsync(toSave, cancellationToken).ConfigureAwait(false);
        }

        AiProviderConfigSummary summary = SummarizeConfig(toSave);
        return Result.CreateSuccessOk(summary);
    }

    /// <inheritdoc/>
    public async Task<Result<AiConnectionTestResponse>> TestConnectionAsync(
        long companyId,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Identificador de empresa inválido.");

        long started = timeProvider.GetTimestamp();
        if (settings.UseMockIntegrations)
        {
            long mockLatency = (long)timeProvider.GetElapsedTime(started).TotalMilliseconds;
            AiConnectionTestResponse mockResponse = new("mock", "mock-legal-v1", mockLatency, "OK");
            return Result.CreateSuccessOk(mockResponse);
        }

        Result<ResolvedAiConfig> configResult = await ResolveRunnableConfigAsync(companyId, cancellationToken).ConfigureAwait(false);
        if (!configResult.Success || configResult.Data is null)
            return Result.CreateError(configResult.StatusCode, configResult.JoinedMessages);

        ResolvedAiConfig resolved = configResult.Data;
        Result<string> callResult = await CallProviderAsync(resolved, "Responda apenas com a palavra OK.", "Teste de conexão.", cancellationToken).ConfigureAwait(false);
        if (!callResult.Success)
            return Result.CreateError(callResult.StatusCode, callResult.JoinedMessages);

        long latencyMs = (long)timeProvider.GetElapsedTime(started).TotalMilliseconds;
        string cleanedReply = CleanWhitespace(callResult.Data);
        string replySnippet = cleanedReply.Length > 120 ? cleanedReply[..120] : cleanedReply;

        AiConnectionTestResponse response = new(resolved.Provider, resolved.ModelName, latencyMs, replySnippet);
        return Result.CreateSuccessOk(response);
    }

    /// <inheritdoc/>
    public async Task<Result<AiQuestionSearchResponse>> ExpandQuestionSearchAsync(
        string query,
        long companyId,
        CancellationToken cancellationToken = default)
    {
        string cleanedQuery = CleanWhitespace(query);
        if (cleanedQuery.Length > 300)
            cleanedQuery = cleanedQuery[..300];

        if (string.IsNullOrEmpty(cleanedQuery))
            return Result.CreateBadRequest("Digite o tema da busca.");

        if (settings.UseMockIntegrations)
        {
            List<string> mockTerms =
            [
                cleanedQuery,
                $"{cleanedQuery} jurisprudência",
                $"{cleanedQuery} legislação",
                $"{cleanedQuery} súmula"
            ];
            AiQuestionSearchResponse mockResponse = new(mockTerms, "mock", "mock-legal-v1");
            return Result.CreateSuccessOk(mockResponse);
        }

        Result<ResolvedAiConfig> configResult = await ResolveRunnableConfigAsync(companyId, cancellationToken).ConfigureAwait(false);
        if (!configResult.Success || configResult.Data is null)
            return Result.CreateError(configResult.StatusCode, configResult.JoinedMessages);

        ResolvedAiConfig resolved = configResult.Data;
        const string systemPrompt = "Você é especialista em direito e concursos públicos brasileiros. A partir do tema buscado, liste termos relacionados, sinônimos e conceitos jurídicos que apareceriam em questões sobre o assunto. Responda SOMENTE com JSON válido, sem markdown, no formato exato: {\"terms\":[\"termo 1\",\"termo 2\"]}. Máximo de 15 termos, em português, sem repetições.";
        Result<string> callResult = await CallProviderAsync(resolved, systemPrompt, $"Tema buscado: {cleanedQuery}", cancellationToken).ConfigureAwait(false);
        if (!callResult.Success)
            return Result.CreateError(callResult.StatusCode, callResult.JoinedMessages);

        string? jsonBlob = ExtractJsonObject(callResult.Data);
        List<string> terms = [];
        if (jsonBlob is not null)
        {
            try
            {
                AiQuestionTermsPayload? parsed = JsonSerializer.Deserialize(jsonBlob, LegalIntegrationsJsonContext.Default.AiQuestionTermsPayload);
                if (parsed?.Terms is not null)
                {
                    foreach (string item in parsed.Terms)
                    {
                        string cleanedItem = CleanWhitespace(item);
                        if (!string.IsNullOrEmpty(cleanedItem) && !terms.Contains(cleanedItem, StringComparer.OrdinalIgnoreCase))
                            terms.Add(cleanedItem);

                        if (terms.Count >= 15)
                            break;
                    }
                }
            }
            catch (JsonException)
            {
                terms.Clear();
            }
        }

        if (terms.Count == 0)
            terms.Add(cleanedQuery);

        AiQuestionSearchResponse response = new(terms, resolved.Provider, resolved.ModelName);
        return Result.CreateSuccessOk(response);
    }

    /// <inheritdoc/>
    public async Task<Result<AiTaskResponse>> ExecuteTaskAsync(
        AiTaskRequest request,
        long companyId,
        long actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Identificador de empresa inválido.");

        string taskType = (request.TaskType ?? string.Empty).Trim();
        if (!IsSupportedTask(taskType))
            return Result.CreateBadRequest("Tarefa de IA não suportada.");

        Result<AiResourcePayload> resourceResult = await LoadResourceAsync(request, taskType, companyId, cancellationToken).ConfigureAwait(false);
        if (!resourceResult.Success || resourceResult.Data is null)
            return Result.CreateError(resourceResult.StatusCode, resourceResult.JoinedMessages);

        AiResourcePayload resource = resourceResult.Data;
        long started = timeProvider.GetTimestamp();

        if (settings.UseMockIntegrations)
        {
            AiTaskResponse mockTask = BuildMockTaskResponse(taskType, resource, started);
            await TryWriteAuditLogAsync(taskType, request.ResourceId, resource, companyId, actorUserId, cancellationToken).ConfigureAwait(false);
            return Result.CreateSuccessOk(mockTask);
        }

        Result<ResolvedAiConfig> configResult = await ResolveRunnableConfigAsync(companyId, cancellationToken).ConfigureAwait(false);
        if (!configResult.Success || configResult.Data is null)
            return Result.CreateError(configResult.StatusCode, configResult.JoinedMessages);

        ResolvedAiConfig resolved = configResult.Data;
        int resourceLevelIdx = GetLevelIndex(resource.ConfidentialityLevel);
        int maxLevelIdx = GetLevelIndex(resolved.MaxAllowedConfidentiality);
        if (resourceLevelIdx > maxLevelIdx)
        {
            return Result.CreateForbidden(
                $"Este conteúdo é classificado como \"{resource.ConfidentialityLevel}\" e a política do escritório permite enviar à IA externa apenas até o nível \"{resolved.MaxAllowedConfidentiality}\".");
        }

        (string systemPrompt, string rawUserPrompt) = BuildPrompt(taskType, resource.Prompt);
        string safeUserPrompt = resolved.MaskPiiBeforeSend ? MaskPii(rawUserPrompt) : rawUserPrompt;

        Result<string> callResult = await CallProviderAsync(resolved, systemPrompt, safeUserPrompt, cancellationToken).ConfigureAwait(false);
        if (!callResult.Success)
            return Result.CreateError(callResult.StatusCode, callResult.JoinedMessages);

        long latencyMs = (long)timeProvider.GetElapsedTime(started).TotalMilliseconds;
        string trimmedText = (callResult.Data ?? string.Empty).Trim();
        string? structuredJson = ExtractJsonObject(trimmedText);

        await TryWriteAuditLogAsync(taskType, request.ResourceId, resource, companyId, actorUserId, cancellationToken).ConfigureAwait(false);

        AiTaskResponse response = new(
            trimmedText,
            structuredJson,
            resolved.Provider,
            resolved.ModelName,
            latencyMs,
            resolved.MaskPiiBeforeSend);

        return Result.CreateSuccessOk(response);
    }

    private async Task<AiProviderConfigEntity?> LoadActiveOrFirstConfigAsync(long companyId, CancellationToken cancellationToken)
    {
        AiProviderConfigFilter activeFilter = new() { CompanyId = companyId, Active = true };
        AiProviderConfigEntity? active = await repository
            .GetFirstOrDefaultAsync<AiProviderConfigEntity, AiProviderConfigFilter>(activeFilter, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (active is not null)
            return active;

        AiProviderConfigFilter anyFilter = new() { CompanyId = companyId };
        return await repository
            .GetFirstOrDefaultAsync<AiProviderConfigEntity, AiProviderConfigFilter>(anyFilter, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<Result<ResolvedAiConfig>> ResolveRunnableConfigAsync(long companyId, CancellationToken cancellationToken)
    {
        AiProviderConfigEntity? config = await LoadActiveOrFirstConfigAsync(companyId, cancellationToken).ConfigureAwait(false);
        if (config is null || !config.Active)
        {
            if (string.IsNullOrWhiteSpace(settings.FallbackAiApiKey))
                return Result.CreateServiceUnavailable("Nenhum provedor de IA ativo foi configurado para este escritório.");

            ResolvedAiConfig fallbackConfig = new(
                AiGatewayConstants.ProviderOpenAi,
                "gpt-4o-mini",
                settings.FallbackAiApiKey,
                null,
                "confidencial",
                true);
            return Result.CreateSuccessOk(fallbackConfig);
        }

        string apiKey;
        if (!string.IsNullOrWhiteSpace(config.ApiKeyEncrypted))
        {
            apiKey = secretProtector.Decrypt(config.ApiKeyEncrypted);
        }
        else if (!string.IsNullOrWhiteSpace(settings.FallbackAiApiKey))
        {
            apiKey = settings.FallbackAiApiKey;
        }
        else
        {
            return Result.CreateServiceUnavailable("Nenhum provedor de IA ativo foi configurado para este escritório.");
        }

        ResolvedAiConfig resolved = new(
            config.Provider,
            config.ModelName,
            apiKey,
            config.CustomBaseUrl,
            config.MaxAllowedConfidentiality,
            config.MaskPiiBeforeSend);
        return Result.CreateSuccessOk(resolved);
    }

    private async Task<Result<AiResourcePayload>> LoadResourceAsync(
        AiTaskRequest request,
        string taskType,
        long companyId,
        CancellationToken cancellationToken)
    {
        if (taskType == AiGatewayConstants.TaskSimplifyText)
        {
            string draft = (request.Text ?? string.Empty).Trim();
            if (draft.Length > MaxDraftSimplifyLength)
                draft = draft[..MaxDraftSimplifyLength];

            if (string.IsNullOrEmpty(draft))
                return Result.CreateBadRequest("Escreva a mensagem antes de pedir a simplificação.");

            AiResourcePayload payload = new("interno", "Mensagem para o cliente", draft);
            return Result.CreateSuccessOk(payload);
        }

        if (taskType is AiGatewayConstants.TaskMinutaReview or AiGatewayConstants.TaskMinutaRewrite)
        {
            string draft = (request.Content ?? string.Empty).Trim();
            if (draft.Length > MaxDraftMinutaLength)
                draft = draft[..MaxDraftMinutaLength];

            if (string.IsNullOrEmpty(draft))
                return Result.CreateBadRequest("Gere ou escreva o texto da minuta antes de usar a IA.");

            string level = !string.IsNullOrWhiteSpace(request.ConfidentialityLevel)
                && AiGatewayConstants.ConfidentialityLevels.Contains(request.ConfidentialityLevel, StringComparer.Ordinal)
                ? request.ConfidentialityLevel
                : "interno";
            string title = CleanWhitespace(request.Title);
            if (string.IsNullOrEmpty(title))
                title = "Minuta / contrato";

            AiResourcePayload payload = new(level, title, draft);
            return Result.CreateSuccessOk(payload);
        }

        if (!request.ResourceId.HasValue || request.ResourceId.Value <= 0)
            return Result.CreateBadRequest("Recurso não informado.");

        long resourceId = request.ResourceId.Value;

        if (taskType == AiGatewayConstants.TaskPublicationAnalysis)
        {
            OfficialPublicationEntity? publication = await repository
                .GetAsync<OfficialPublicationEntity>(resourceId, cancellationToken)
                .ConfigureAwait(false);
            if (publication is null || publication.CompanyId != companyId)
                return Result.CreateNotFound("Publicação não encontrada ou sem permissão de acesso.");

            string level = "interno";
            if (publication.CaseId.HasValue)
            {
                LegalCaseEntity? legalCase = await repository
                    .GetAsync<LegalCaseEntity>(publication.CaseId.Value, cancellationToken)
                    .ConfigureAwait(false);
                if (legalCase is not null && !string.IsNullOrWhiteSpace(legalCase.ConfidentialityLevel))
                    level = legalCase.ConfidentialityLevel;
            }

            string content = publication.ContentText ?? string.Empty;
            if (content.Length > 8000)
                content = content[..8000];

            string availableDate = publication.AvailableDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "não informada";
            string title = $"{publication.CommunicationType ?? "Publicação"}{(string.IsNullOrWhiteSpace(publication.CnjNumber) ? string.Empty : $" — {publication.CnjNumber}")}";
            string prompt = string.Join('\n',
            [
                $"Tribunal: {publication.CourtAcronym ?? "não informado"}",
                $"Data de disponibilização: {availableDate}",
                $"Tipo de comunicação: {publication.CommunicationType ?? "não informado"}",
                $"Processo: {publication.CnjNumber ?? "não informado"}",
                string.Empty,
                "Teor da publicação:",
                content
            ]);

            return Result.CreateSuccessOk(new AiResourcePayload(level, title, prompt));
        }

        if (taskType == AiGatewayConstants.TaskMovementsExplain)
        {
            LegalCaseEntity? legalCase = await repository
                .GetAsync<LegalCaseEntity>(resourceId, cancellationToken)
                .ConfigureAwait(false);
            if (legalCase is null || legalCase.CompanyId != companyId)
                return Result.CreateNotFound("Processo não encontrado ou sem permissão de acesso.");

            CaseMovementFilter movementFilter = new() { CompanyId = companyId, CaseId = legalCase.Id };
            Pagination pagination = new() { SortOrder = SortOrder.Desc, Limit = 12 };
            List<string> lines = [];
            await foreach (CaseMovementEntity movement in repository
                .GetAsync<CaseMovementEntity, CaseMovementFilter>(movementFilter, pagination, cancellationToken)
                .ConfigureAwait(false))
            {
                string when = movement.MovementDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                string complement = string.IsNullOrWhiteSpace(movement.ComplementsText) ? string.Empty : $" ({movement.ComplementsText})";
                lines.Add($"- {when}: {movement.MovementName}{complement}");
            }

            if (lines.Count == 0)
                return Result.CreateBadRequest("Este processo ainda não possui andamentos registrados para explicar.");

            string prompt = string.Join('\n',
            [
                $"Processo: {legalCase.Title}",
                $"Área: {legalCase.PracticeArea}",
                $"Tribunal: {legalCase.CourtOrOrgan ?? "não informado"}",
                string.Empty,
                "Andamentos mais recentes:",
                string.Join('\n', lines)
            ]);

            return Result.CreateSuccessOk(new AiResourcePayload(legalCase.ConfidentialityLevel, legalCase.Title, prompt));
        }

        DocumentEntity? document = await repository
            .GetAsync<DocumentEntity>(resourceId, cancellationToken)
            .ConfigureAwait(false);
        if (document is null || document.CompanyId != companyId)
            return Result.CreateNotFound("Documento não encontrado ou sem permissão de acesso.");

        DocumentCommentFilter commentFilter = new() { CompanyId = companyId, DocumentId = document.Id };
        Pagination commentPagination = new() { SortOrder = SortOrder.Desc, Limit = 8 };
        List<string> commentLines = [];
        await foreach (DocumentCommentEntity comment in repository
            .GetAsync<DocumentCommentEntity, DocumentCommentFilter>(commentFilter, commentPagination, cancellationToken)
            .ConfigureAwait(false))
        {
            commentLines.Add($"- Usuário {comment.UserId}: {comment.Text}");
        }

        string description = document.Description ?? "sem descrição cadastrada";
        if (description.Length > 6000)
            description = description[..6000];

        string expiry = document.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "não informada";
        string docPrompt = string.Join('\n',
        [
            $"Título: {document.Title}",
            $"Categoria: {document.Category}",
            $"Status: {document.Status}",
            $"Validade: {expiry}",
            $"Arquivo: {document.FileName ?? "não informado"}",
            $"Tags: {document.TagsJson ?? "nenhuma"}",
            string.Empty,
            "Descrição/teor disponível:",
            description,
            string.Empty,
            "Comentários internos:",
            commentLines.Count > 0 ? string.Join('\n', commentLines) : "nenhum"
        ]);

        return Result.CreateSuccessOk(new AiResourcePayload(document.Confidentiality, document.Title, docPrompt));
    }

    private async Task<Result<string>> CallProviderAsync(
        ResolvedAiConfig config,
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken)
    {
        HttpClient client = httpClientFactory.CreateClient(LegalHttpClientNames.AiGateway);
        TimeSpan timeout = TimeSpan.FromSeconds(settings.HttpTimeoutSeconds is > 0 ? settings.HttpTimeoutSeconds.Value : DefaultTimeoutSeconds);

        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            using HttpResponseMessage response = await resiliencePipeline.ExecuteAsync(
                async ct =>
                {
                    using HttpRequestMessage httpRequest = BuildHttpRequest(config, systemPrompt, userPrompt);
                    return await client.SendAsync(httpRequest, ct).ConfigureAwait(false);
                },
                cancellationToken: timeoutCts.Token).ConfigureAwait(false);

            string raw = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return Result.CreateServiceUnavailable(FormatProviderError(response.StatusCode, raw));

            string extracted = ExtractProviderText(config.Provider, raw);
            return Result.CreateSuccessOk(extracted);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.CreateRequestTimeout($"O provedor de IA demorou mais de {(int)timeout.TotalSeconds} segundos para responder.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "HTTP failure calling AI provider {Provider}.", config.Provider);
            return Result.CreateServiceUnavailable("Não foi possível conectar ao provedor de IA.");
        }
    }

    private HttpRequestMessage BuildHttpRequest(ResolvedAiConfig config, string systemPrompt, string userPrompt)
    {
        if (config.Provider == AiGatewayConstants.ProviderGemini)
        {
            string baseUrl = TrimTrailingSlash(settings.GeminiBaseUrl ?? DefaultGeminiBaseUrl);
            string url = $"{baseUrl}/models/{Uri.EscapeDataString(config.ModelName)}:generateContent?key={Uri.EscapeDataString(config.ApiKey)}";
            GeminiGenerateRequest payload = new(
                [new GeminiContent("user", [new GeminiPart($"{systemPrompt}\n\n{userPrompt}")])],
                new GeminiGenerationConfig(0.2, 1600));
            string json = JsonSerializer.Serialize(payload, LegalIntegrationsJsonContext.Default.GeminiGenerateRequest);
            HttpRequestMessage request = new(HttpMethod.Post, url)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            return request;
        }

        if (config.Provider == AiGatewayConstants.ProviderAnthropic)
        {
            string baseUrl = TrimTrailingSlash(settings.AnthropicBaseUrl ?? DefaultAnthropicBaseUrl);
            AnthropicMessagesRequest payload = new(
                config.ModelName,
                1600,
                0.2,
                systemPrompt,
                [new OpenAiMessage("user", userPrompt)]);
            string json = JsonSerializer.Serialize(payload, LegalIntegrationsJsonContext.Default.AnthropicMessagesRequest);
            HttpRequestMessage request = new(HttpMethod.Post, $"{baseUrl}/messages")
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            request.Headers.Add("x-api-key", config.ApiKey);
            request.Headers.Add("anthropic-version", "2023-06-01");
            return request;
        }

        string openAiBase = config.Provider switch
        {
            AiGatewayConstants.ProviderGroq => TrimTrailingSlash(settings.GroqBaseUrl ?? DefaultGroqBaseUrl),
            AiGatewayConstants.ProviderOpenRouter => TrimTrailingSlash(settings.OpenRouterBaseUrl ?? DefaultOpenRouterBaseUrl),
            AiGatewayConstants.ProviderCustomOpenAiCompatible => TrimTrailingSlash(config.CustomBaseUrl ?? string.Empty),
            _ => TrimTrailingSlash(settings.OpenAiBaseUrl ?? DefaultOpenAiBaseUrl)
        };

        OpenAiChatRequest openAiPayload = new(
            config.ModelName,
            0.2,
            1600,
            [
                new OpenAiMessage("system", systemPrompt),
                new OpenAiMessage("user", userPrompt)
            ]);
        string openAiJson = JsonSerializer.Serialize(openAiPayload, LegalIntegrationsJsonContext.Default.OpenAiChatRequest);
        HttpRequestMessage openAiRequest = new(HttpMethod.Post, $"{openAiBase}/chat/completions")
        {
            Content = new StringContent(openAiJson, Encoding.UTF8, "application/json")
        };
        openAiRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.ApiKey);
        if (config.Provider == AiGatewayConstants.ProviderOpenRouter)
            openAiRequest.Headers.Add("X-Title", "MelloSilveiraTools Legal");

        return openAiRequest;
    }

    private static string ExtractProviderText(string provider, string rawJson)
    {
        if (provider == AiGatewayConstants.ProviderGemini)
        {
            GeminiGenerateResponse? parsed = JsonSerializer.Deserialize(rawJson, LegalIntegrationsJsonContext.Default.GeminiGenerateResponse);
            IReadOnlyList<GeminiPart>? parts = parsed?.Candidates?.FirstOrDefault()?.Content?.Parts;
            return parts is null ? string.Empty : string.Concat(parts.Select(p => p.Text));
        }

        if (provider == AiGatewayConstants.ProviderAnthropic)
        {
            AnthropicMessagesResponse? parsed = JsonSerializer.Deserialize(rawJson, LegalIntegrationsJsonContext.Default.AnthropicMessagesResponse);
            return parsed?.Content is null ? string.Empty : string.Concat(parsed.Content.Select(c => c.Text ?? string.Empty));
        }

        OpenAiChatResponse? openAi = JsonSerializer.Deserialize(rawJson, LegalIntegrationsJsonContext.Default.OpenAiChatResponse);
        return openAi?.Choices?.FirstOrDefault()?.Message?.Content ?? string.Empty;
    }

    private async Task TryWriteAuditLogAsync(
        string taskType,
        long? resourceId,
        AiResourcePayload resource,
        long companyId,
        long actorUserId,
        CancellationToken cancellationToken)
    {
        try
        {
            AuditLogEntity entry = new()
            {
                CreationTimestamp = timeProvider.GetUtcNow(),
                CompanyId = companyId,
                UserId = actorUserId > 0 ? actorUserId : null,
                Action = "uso_ia",
                EntityName = taskType,
                EntityId = resourceId?.ToString(CultureInfo.InvariantCulture),
                DetailsJson = JsonSerializer.Serialize(
                    new List<string> { resource.Title, resource.ConfidentialityLevel },
                    LegalIntegrationsJsonContext.Default.ListString)
            };
            await repository.InsertAsync(entry, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to write AI usage audit log for company {CompanyId}, task {TaskType}.", companyId, taskType);
        }
    }

    private AiTaskResponse BuildMockTaskResponse(string taskType, AiResourcePayload resource, long started)
    {
        string text;
        if (taskType == AiGatewayConstants.TaskPublicationAnalysis)
        {
            AiPublicationAnalysisPayload payload = new(
                ["Comunicação oficial recebida (simulação offline).", "Prazo padrão estimado em dias úteis CPC.", "Revisar autos antes do protocolo."],
                "prazo",
                15,
                "dias_uteis_cpc",
                "Confirmar contagem de prazo no calendário do tribunal.");
            text = JsonSerializer.Serialize(payload, LegalIntegrationsJsonContext.Default.AiPublicationAnalysisPayload);
        }
        else if (taskType == AiGatewayConstants.TaskMinutaReview)
        {
            AiMinutaReviewPayload payload = new(
                ["Cláusula de foro ausente (simulação offline)."],
                ["Proteção de dados pessoais (LGPD)."],
                ["Adicionar prazo de notificação prévia para rescisão."]);
            text = JsonSerializer.Serialize(payload, LegalIntegrationsJsonContext.Default.AiMinutaReviewPayload);
        }
        else if (taskType == AiGatewayConstants.TaskDocumentSummary)
        {
            AiDocumentSummaryPayload payload = new(
                $"Resumo simulado offline para \"{resource.Title}\".",
                [],
                ["Validar assinaturas e datas de validade."]);
            text = JsonSerializer.Serialize(payload, LegalIntegrationsJsonContext.Default.AiDocumentSummaryPayload);
        }
        else if (taskType == AiGatewayConstants.TaskMovementsExplain)
        {
            text = "Olá! Tivemos movimentações recentes no seu processo e nossa equipe está acompanhando cada etapa. Seguimos acompanhando o caso.";
        }
        else if (taskType == AiGatewayConstants.TaskSimplifyText)
        {
            text = $"Versão simplificada (simulação offline): {CleanWhitespace(resource.Prompt)}";
        }
        else
        {
            text = resource.Prompt;
        }

        long latencyMs = (long)timeProvider.GetElapsedTime(started).TotalMilliseconds;
        string? jsonBlob = ExtractJsonObject(text);
        return new AiTaskResponse(text, jsonBlob, "mock", "mock-legal-v1", latencyMs, true);
    }

    private AiProviderConfigSummary SummarizeConfig(AiProviderConfigEntity? config)
    {
        if (config is null)
        {
            bool hasFallback = !string.IsNullOrWhiteSpace(settings.FallbackAiApiKey);
            return new AiProviderConfigSummary(hasFallback, string.Empty, string.Empty, null, "confidencial", true, false, null);
        }

        bool hasKey = !string.IsNullOrWhiteSpace(config.ApiKeyEncrypted) || !string.IsNullOrWhiteSpace(settings.FallbackAiApiKey);
        return new AiProviderConfigSummary(
            config.Active && hasKey,
            config.Provider,
            config.ModelName,
            config.CustomBaseUrl,
            config.MaxAllowedConfidentiality,
            config.MaskPiiBeforeSend,
            config.Active,
            config.ApiKeyLast4);
    }

    private static (string SystemPrompt, string UserPrompt) BuildPrompt(string taskType, string prompt)
    {
        if (taskType == AiGatewayConstants.TaskPublicationAnalysis)
        {
            return (
                "Você é assistente jurídico de um escritório de advocacia brasileiro. Analise a comunicação oficial publicada pelo tribunal e responda SOMENTE com JSON válido, sem markdown, no formato exato: {\"summary_points\":[\"ponto 1\",\"ponto 2\",\"ponto 3\"],\"act_type\":\"sentença|despacho|audiência|prazo|outro\",\"suggested_days\":15,\"counting_rule\":\"dias_uteis_cpc|dias_uteis_clt|dias_corridos|data_fixa\",\"next_step\":\"próximo passo recomendado\"}. Se não houver prazo identificável, use suggested_days 0. Não invente informações ausentes.",
                prompt);
        }

        if (taskType == AiGatewayConstants.TaskMovementsExplain)
        {
            return (
                "Você explica andamentos processuais para clientes leigos de um escritório de advocacia brasileiro. Escreva em português do Brasil, tom respeitoso e acolhedor, sem juridiquês, com no máximo 900 caracteres, pronto para envio por WhatsApp. Comece com \"Olá!\" e finalize dizendo que o escritório segue acompanhando o caso. Não invente prazos, decisões ou valores que não estejam no texto.",
                prompt);
        }

        if (taskType == AiGatewayConstants.TaskSimplifyText)
        {
            return (
                "Você reescreve mensagens de um escritório de advocacia brasileiro para clientes leigos. Preserve TODOS os fatos, datas, valores, nomes de documentos e pedidos do texto original, mas use linguagem simples, acolhedora e direta, sem juridiquês. Máximo de 700 caracteres. Responda apenas com a mensagem final, sem explicações, sem aspas e sem markdown.",
                prompt);
        }

        if (taskType == AiGatewayConstants.TaskMinutaReview)
        {
            return (
                "Você é revisor jurídico sênior de um escritório de advocacia brasileiro. Analise a minuta ou contrato fornecido e responda SOMENTE com JSON válido, sem markdown, no formato exato: {\"risks\":[\"risco jurídico 1\",\"risco jurídico 2\"],\"missing_clauses\":[\"cláusula ausente 1\"],\"suggestions\":[\"sugestão objetiva de melhoria 1\"]}. Considere a legislação brasileira (Código Civil, CPC, CDC, Lei 8.906/94, LGPD quando aplicável). Use apenas o que estiver no texto, sem inventar fatos, partes ou valores. Máximo de 5 itens por lista.",
                prompt);
        }

        if (taskType == AiGatewayConstants.TaskMinutaRewrite)
        {
            return (
                "Você revisa a redação de minutas e contratos de um escritório de advocacia brasileiro. Reescreva o texto com português jurídico claro, coeso e formal, preservando INTEGRALMENTE todas as partes, nomes, datas, valores, cláusulas e condições do original. Não inclua comentários, avisos, títulos novos ou explicações. Responda apenas com o texto final da minuta, mantendo quebras de linha e a estrutura original.",
                prompt);
        }

        return (
            "Você analisa documentos jurídicos de um escritório brasileiro. Responda SOMENTE com JSON válido, sem markdown, no formato exato: {\"executive_summary\":\"resumo executivo em até 5 linhas\",\"dates\":[\"datas ou prazos citados\"],\"attention_points\":[\"ponto de atenção 1\",\"ponto de atenção 2\"]}. Use apenas o que estiver no conteúdo fornecido.",
            prompt);
    }

    private static string MaskPii(string text)
    {
        int cnpjCounter = 0;
        int cpfCounter = 0;
        int emailCounter = 0;

        string masked = CnpjRegex().Replace(text, _ => $"[CNPJ_{++cnpjCounter}]");
        masked = CpfRegex().Replace(masked, _ => $"[CPF_{++cpfCounter}]");
        masked = EmailRegex().Replace(masked, _ => $"[EMAIL_{++emailCounter}]");
        return masked;
    }

    private static string? ExtractJsonObject(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        string stripped = text.Trim();
        if (stripped.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
            stripped = stripped[7..];
        else if (stripped.StartsWith("```", StringComparison.Ordinal))
            stripped = stripped[3..];

        if (stripped.EndsWith("```", StringComparison.Ordinal))
            stripped = stripped[..^3];

        stripped = stripped.Trim();
        int start = stripped.IndexOf('{');
        int end = stripped.LastIndexOf('}');
        if (start < 0 || end <= start)
            return null;

        string candidate = stripped[start..(end + 1)];
        try
        {
            using JsonDocument document = JsonDocument.Parse(candidate);
            return document.RootElement.ValueKind == JsonValueKind.Object ? candidate : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string FormatProviderError(HttpStatusCode statusCode, string rawBody)
    {
        if (statusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return "A chave de API foi recusada pelo provedor. Confira a chave e as permissões.";

        if (statusCode == HttpStatusCode.TooManyRequests)
            return "Limite de uso do provedor atingido. Tente novamente em instantes ou troque de provedor.";

        if (statusCode == HttpStatusCode.NotFound)
            return "Modelo não encontrado no provedor. Confira o nome do modelo.";

        string snippet = CleanWhitespace(rawBody);
        if (snippet.Length > 180)
            snippet = snippet[..180];

        int code = (int)statusCode;
        return string.IsNullOrEmpty(snippet)
            ? $"O provedor respondeu com erro {code}."
            : $"O provedor respondeu com erro {code}: {snippet}";
    }

    private static bool IsSupportedProvider(string provider)
        => provider is AiGatewayConstants.ProviderOpenAi
            or AiGatewayConstants.ProviderGroq
            or AiGatewayConstants.ProviderOpenRouter
            or AiGatewayConstants.ProviderCustomOpenAiCompatible
            or AiGatewayConstants.ProviderGemini
            or AiGatewayConstants.ProviderAnthropic;

    private static bool IsSupportedTask(string taskType)
        => taskType is AiGatewayConstants.TaskPublicationAnalysis
            or AiGatewayConstants.TaskMovementsExplain
            or AiGatewayConstants.TaskDocumentSummary
            or AiGatewayConstants.TaskSimplifyText
            or AiGatewayConstants.TaskMinutaReview
            or AiGatewayConstants.TaskMinutaRewrite;

    private static int GetLevelIndex(string level)
    {
        int index = Array.IndexOf(AiGatewayConstants.ConfidentialityLevels, level);
        return index < 0 ? 1 : index;
    }

    private static string CleanWhitespace(string? value)
        => string.IsNullOrWhiteSpace(value) ? string.Empty : WhitespaceRegex().Replace(value, " ").Trim();

    private static string TrimTrailingSlash(string url) => url.TrimEnd('/');

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"\b\d{2}\.\d{3}\.\d{3}/\d{4}-\d{2}\b|\b\d{14}\b")]
    private static partial Regex CnpjRegex();

    [GeneratedRegex(@"\b\d{3}\.\d{3}\.\d{3}-\d{2}\b|\b\d{11}\b")]
    private static partial Regex CpfRegex();

    [GeneratedRegex(@"[\w.+-]+@[\w-]+\.[\w.-]+")]
    private static partial Regex EmailRegex();

    private sealed record ResolvedAiConfig(
        string Provider,
        string ModelName,
        string ApiKey,
        string? CustomBaseUrl,
        string MaxAllowedConfidentiality,
        bool MaskPiiBeforeSend);

    private sealed record AiResourcePayload(
        string ConfidentialityLevel,
        string Title,
        string Prompt);
}
