using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Legal.Entities;
using MelloSilveiraTools.Legal.Filters;
using MelloSilveiraTools.Legal.Integrations.Access;
using MelloSilveiraTools.Legal.Integrations.Ai;
using MelloSilveiraTools.Legal.Integrations.Bcb;
using MelloSilveiraTools.Legal.Integrations.BrasilApi;
using MelloSilveiraTools.Legal.Integrations.Datajud;
using MelloSilveiraTools.Legal.Integrations.Djen;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using MelloSilveiraTools.WebApi.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace MelloSilveiraTools.Legal.Integrations.Endpoints;

/// <summary>
/// Non-sensitive projection of <see cref="AiProviderConfigEntity"/> exposing <see cref="HasApiKey"/> instead of ciphertext or plaintext keys.
/// </summary>
public sealed record AiProviderConfigDto(
    long Id,
    DateTimeOffset CreationTimestamp,
    long CompanyId,
    string Provider,
    string ModelName,
    bool HasApiKey,
    string? ApiKeyLast4,
    string? CustomBaseUrl,
    string MaxAllowedConfidentiality,
    bool MaskPiiBeforeSend,
    bool Active,
    DateTimeOffset UpdatedAt,
    long? UpdatedByUserId);

/// <summary>
/// Request payload for creating or updating an AI provider configuration with optional plaintext <see cref="ApiKey"/> encryption.
/// </summary>
public sealed record UpsertAiProviderConfigRequest
{
    /// <summary>Provider identifier (<c>gemini</c>, <c>groq</c>, <c>openrouter</c>, <c>openai</c>, <c>anthropic</c>, or <c>custom_openai_compatible</c>).</summary>
    public required string Provider { get; init; }

    /// <summary>Selected model name.</summary>
    public required string ModelName { get; init; }

    /// <summary>Optional plaintext API key to encrypt via <see cref="ILegalSecretProtector"/>. Omitted preserves existing key on update.</summary>
    public string? ApiKey { get; init; }

    /// <summary>Optional custom base URL for OpenAI-compatible servers.</summary>
    public string? CustomBaseUrl { get; init; }

    /// <summary>Maximum confidentiality tier allowed for prompts sent to this provider.</summary>
    public string MaxAllowedConfidentiality { get; init; } = "confidencial";

    /// <summary>Indicates whether PII should be masked before sending prompts.</summary>
    public bool MaskPiiBeforeSend { get; init; } = true;

    /// <summary>Indicates whether this provider configuration is active.</summary>
    public bool Active { get; init; } = true;
}

/// <summary>
/// Non-sensitive projection of <see cref="IntegrationSettingEntity"/> exposing <see cref="HasDatajudApiKey"/> instead of ciphertext or plaintext keys.
/// </summary>
public sealed record IntegrationSettingDto(
    long Id,
    DateTimeOffset CreationTimestamp,
    long CompanyId,
    bool HasDatajudApiKey,
    DateTimeOffset UpdatedAt,
    long? UpdatedByUserId);

/// <summary>
/// Request payload for creating or updating tenant integration settings with optional plaintext DataJud key encryption.
/// </summary>
public sealed record UpsertIntegrationSettingRequest
{
    /// <summary>Optional plaintext DataJud API key to encrypt via <see cref="ILegalSecretProtector"/>. Omitted preserves existing key on update.</summary>
    public string? DatajudApiKey { get; init; }
}

/// <summary>
/// Optional request body for manually triggering company DJEN publication synchronization.
/// </summary>
public sealed record TriggerDjenSyncRequest
{
    /// <summary>Optional inclusive start date override.</summary>
    public DateOnly? StartDate { get; init; }

    /// <summary>Optional inclusive end date override.</summary>
    public DateOnly? EndDate { get; init; }
}

/// <summary>
/// Request payload for expanding a legal study question search query into related terms via AI.
/// </summary>
public sealed record ExpandQuestionSearchRequest
{
    /// <summary>User search topic to expand into related Portuguese legal terms and synonyms.</summary>
    public required string Query { get; init; }
}

/// <summary>
/// Maps secret-safe tenant integration config endpoints (<c>/api/v1/legal/ai-configs</c>,
/// <c>/api/v1/legal/integration-settings</c>) and all external integration routes under
/// <c>/api/v1/legal/integrations/...</c>.
/// </summary>
public static class LegalIntegrationsEndpoints
{
    /// <summary>
    /// Maps all Legal integration, secret-protected config, and administrative access endpoints.
    /// </summary>
    /// <param name="builder">Endpoint route builder receiving the routes.</param>
    /// <returns>The same <paramref name="builder"/> instance to allow chaining.</returns>
    public static IEndpointRouteBuilder MapLegalIntegrationsEndpoints(this IEndpointRouteBuilder builder)
    {
        MapAiConfigs(builder);
        MapIntegrationSettings(builder);
        MapIntegrationActions(builder);
        return builder;
    }

    private static void MapAiConfigs(IEndpointRouteBuilder builder)
    {
        RouteGroupBuilder group = builder
            .MapGroup("/api/v1/legal/ai-configs")
            .WithTags("Legal - AI Configs")
            .RequireAuthorization(AuthorizationPolicies.CompanyAdmin);

        group
            .MapGet("/", async (
                HttpContext httpContext,
                [FromServices] IRepository repository) =>
            {
                List<AiProviderConfigEntity> entities = await repository
                    .GetAsync<AiProviderConfigEntity, AiProviderConfigFilter>(new AiProviderConfigFilter(), null, httpContext.RequestAborted)
                    .ToListAsync(httpContext.RequestAborted)
                    .ConfigureAwait(false);
                List<AiProviderConfigDto> dtos = entities.Select(ToDto).ToList();
                return await Task.FromResult(Result.CreateSuccessOk<IReadOnlyList<AiProviderConfigDto>>(dtos)).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<IReadOnlyList<AiProviderConfigDto>>>(StatusCodes.Status200OK)
            .WithName("LegalAiConfigsList")
            .WithSummary("Lists tenant BYOK AI provider configs without exposing decrypted or encrypted API keys.");

        group
            .MapGet("/{id:long}", async (
                HttpContext httpContext,
                [FromServices] IRepository repository,
                long id) =>
            {
                AiProviderConfigEntity? entity = await repository.GetAsync<AiProviderConfigEntity>(id, httpContext.RequestAborted).ConfigureAwait(false);
                if (entity is null)
                    return await Task.FromResult<Result>(Result.CreateNotFound($"AI config '{id}' was not found.")).ToHttpResultAsync().ConfigureAwait(false);

                return await Task.FromResult(Result.CreateSuccessOk(ToDto(entity))).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<AiProviderConfigDto>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalAiConfigsGetById")
            .WithSummary("Retrieves a tenant BYOK AI provider config without exposing its API key.");

        group
            .MapPost("/", async (
                HttpContext httpContext,
                [FromServices] IAiGatewayService aiGateway,
                [FromServices] IRepository repository,
                [FromServices] ICurrentUserProvider currentUserProvider,
                [FromBody] UpsertAiProviderConfigRequest request) =>
            {
                long? companyId = currentUserProvider.GetCurrentCompanyId();
                if (!companyId.HasValue || companyId.Value <= 0)
                    return await Task.FromResult<Result>(Result.CreateBadRequest("Active company context is required.")).ToHttpResultAsync().ConfigureAwait(false);

                SaveAiProviderConfigRequest saveRequest = new()
                {
                    Provider = request.Provider,
                    ModelName = request.ModelName,
                    CustomBaseUrl = request.CustomBaseUrl,
                    ApiKey = request.ApiKey,
                    MaxAllowedConfidentiality = request.MaxAllowedConfidentiality,
                    MaskPiiBeforeSend = request.MaskPiiBeforeSend,
                    Active = request.Active
                };

                long actorUserId = currentUserProvider.GetCurrentUserId() ?? 0L;
                Result<AiProviderConfigSummary> saveResult = await aiGateway
                    .SaveConfigAsync(saveRequest, companyId.Value, actorUserId, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                if (!saveResult.Success || saveResult.Data is null)
                    return await Task.FromResult<Result>(Result.CreateError(saveResult.StatusCode, saveResult.JoinedMessages)).ToHttpResultAsync().ConfigureAwait(false);

                AiProviderConfigFilter savedFilter = new() { CompanyId = companyId.Value, Provider = saveResult.Data.Provider };
                AiProviderConfigEntity? persisted = await repository
                    .GetFirstOrDefaultAsync<AiProviderConfigEntity, AiProviderConfigFilter>(savedFilter, cancellationToken: httpContext.RequestAborted)
                    .ConfigureAwait(false);
                if (persisted is null)
                    return await Task.FromResult<Result>(Result.CreateUnknownError("Saved AI config could not be loaded.")).ToHttpResultAsync().ConfigureAwait(false);

                return await Task.FromResult(Result.CreateSuccessCreated(ToDto(persisted))).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<AiProviderConfigDto>>(StatusCodes.Status201Created)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .WithName("LegalAiConfigsCreate")
            .WithSummary("Creates a tenant BYOK AI provider config encrypting the API key via AES-256-GCM.");

        group
            .MapPut("/{id:long}", async (
                HttpContext httpContext,
                [FromServices] IAiGatewayService aiGateway,
                [FromServices] IRepository repository,
                [FromServices] ICurrentUserProvider currentUserProvider,
                long id,
                [FromBody] UpsertAiProviderConfigRequest request) =>
            {
                AiProviderConfigEntity? existing = await repository.GetAsync<AiProviderConfigEntity>(id, httpContext.RequestAborted).ConfigureAwait(false);
                if (existing is null)
                    return await Task.FromResult<Result>(Result.CreateNotFound($"AI config '{id}' was not found.")).ToHttpResultAsync().ConfigureAwait(false);

                SaveAiProviderConfigRequest saveRequest = new()
                {
                    Provider = request.Provider,
                    ModelName = request.ModelName,
                    CustomBaseUrl = request.CustomBaseUrl,
                    ApiKey = request.ApiKey,
                    MaxAllowedConfidentiality = request.MaxAllowedConfidentiality,
                    MaskPiiBeforeSend = request.MaskPiiBeforeSend,
                    Active = request.Active
                };

                long actorUserId = currentUserProvider.GetCurrentUserId() ?? 0L;
                Result<AiProviderConfigSummary> saveResult = await aiGateway
                    .SaveConfigAsync(saveRequest, existing.CompanyId, actorUserId, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                if (!saveResult.Success || saveResult.Data is null)
                    return await Task.FromResult<Result>(Result.CreateError(saveResult.StatusCode, saveResult.JoinedMessages)).ToHttpResultAsync().ConfigureAwait(false);

                AiProviderConfigEntity? persisted = string.Equals(saveResult.Data.Provider, existing.Provider, StringComparison.OrdinalIgnoreCase)
                    ? await repository.GetAsync<AiProviderConfigEntity>(id, httpContext.RequestAborted).ConfigureAwait(false)
                    : await repository
                        .GetFirstOrDefaultAsync<AiProviderConfigEntity, AiProviderConfigFilter>(
                            new AiProviderConfigFilter { CompanyId = existing.CompanyId, Provider = saveResult.Data.Provider },
                            cancellationToken: httpContext.RequestAborted)
                        .ConfigureAwait(false);
                if (persisted is null)
                    return await Task.FromResult<Result>(Result.CreateNotFound($"AI config '{id}' was not found.")).ToHttpResultAsync().ConfigureAwait(false);

                return await Task.FromResult(Result.CreateSuccessOk(ToDto(persisted))).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<AiProviderConfigDto>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalAiConfigsUpdate")
            .WithSummary("Updates a tenant BYOK AI provider config, re-encrypting the API key when provided.");

        group
            .MapDelete("/{id:long}", async (
                HttpContext httpContext,
                [FromServices] IRepository repository,
                long id) =>
            {
                await repository.DeleteAsync<AiProviderConfigEntity>(id, httpContext.RequestAborted).ConfigureAwait(false);
                return await Task.FromResult(Result.CreateSuccessOk()).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result>(StatusCodes.Status200OK)
            .WithName("LegalAiConfigsDelete")
            .WithSummary("Deletes a tenant BYOK AI provider config.");
    }

    private static void MapIntegrationSettings(IEndpointRouteBuilder builder)
    {
        RouteGroupBuilder group = builder
            .MapGroup("/api/v1/legal/integration-settings")
            .WithTags("Legal - Integration Settings")
            .RequireAuthorization(AuthorizationPolicies.CompanyAdmin);

        group
            .MapGet("/", async (
                HttpContext httpContext,
                [FromServices] IRepository repository) =>
            {
                List<IntegrationSettingEntity> entities = await repository
                    .GetAsync<IntegrationSettingEntity, IntegrationSettingFilter>(new IntegrationSettingFilter(), null, httpContext.RequestAborted)
                    .ToListAsync(httpContext.RequestAborted)
                    .ConfigureAwait(false);
                List<IntegrationSettingDto> dtos = entities.Select(ToDto).ToList();
                return await Task.FromResult(Result.CreateSuccessOk<IReadOnlyList<IntegrationSettingDto>>(dtos)).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<IReadOnlyList<IntegrationSettingDto>>>(StatusCodes.Status200OK)
            .WithName("LegalIntegrationSettingsList")
            .WithSummary("Lists tenant integration settings without exposing encrypted or decrypted DataJud keys.");

        group
            .MapGet("/{id:long}", async (
                HttpContext httpContext,
                [FromServices] IRepository repository,
                long id) =>
            {
                IntegrationSettingEntity? entity = await repository.GetAsync<IntegrationSettingEntity>(id, httpContext.RequestAborted).ConfigureAwait(false);
                if (entity is null)
                    return await Task.FromResult<Result>(Result.CreateNotFound($"Integration setting '{id}' was not found.")).ToHttpResultAsync().ConfigureAwait(false);

                return await Task.FromResult(Result.CreateSuccessOk(ToDto(entity))).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<IntegrationSettingDto>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalIntegrationSettingsGetById")
            .WithSummary("Retrieves a tenant integration setting without exposing its DataJud key.");

        group
            .MapPost("/", async (
                HttpContext httpContext,
                [FromServices] IRepository repository,
                [FromServices] ILegalSecretProtector secretProtector,
                [FromServices] ICurrentUserProvider currentUserProvider,
                [FromServices] TimeProvider timeProvider,
                [FromBody] UpsertIntegrationSettingRequest request) =>
            {
                long? companyId = currentUserProvider.GetCurrentCompanyId();
                if (!companyId.HasValue || companyId.Value <= 0)
                    return await Task.FromResult<Result>(Result.CreateBadRequest("Active company context is required.")).ToHttpResultAsync().ConfigureAwait(false);

                string? encryptedKey = !string.IsNullOrWhiteSpace(request.DatajudApiKey)
                    ? secretProtector.Encrypt(request.DatajudApiKey.Trim())
                    : null;

                DateTimeOffset now = timeProvider.GetUtcNow();
                IntegrationSettingEntity entity = new()
                {
                    CreationTimestamp = now,
                    CompanyId = companyId.Value,
                    DatajudApiKeyEncrypted = encryptedKey,
                    UpdatedAt = now,
                    UpdatedByUserId = currentUserProvider.GetCurrentUserId()
                };

                long id = await repository.InsertAsync(entity, httpContext.RequestAborted).ConfigureAwait(false);
                IntegrationSettingEntity persisted = entity with { Id = id };
                return await Task.FromResult(Result.CreateSuccessCreated(ToDto(persisted))).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<IntegrationSettingDto>>(StatusCodes.Status201Created)
            .WithName("LegalIntegrationSettingsCreate")
            .WithSummary("Creates tenant integration settings encrypting the DataJud API key via AES-256-GCM.");

        group
            .MapPut("/{id:long}", async (
                HttpContext httpContext,
                [FromServices] IRepository repository,
                [FromServices] ILegalSecretProtector secretProtector,
                [FromServices] ICurrentUserProvider currentUserProvider,
                [FromServices] TimeProvider timeProvider,
                long id,
                [FromBody] UpsertIntegrationSettingRequest request) =>
            {
                IntegrationSettingEntity? existing = await repository.GetAsync<IntegrationSettingEntity>(id, httpContext.RequestAborted).ConfigureAwait(false);
                if (existing is null)
                    return await Task.FromResult<Result>(Result.CreateNotFound($"Integration setting '{id}' was not found.")).ToHttpResultAsync().ConfigureAwait(false);

                string? encryptedKey = !string.IsNullOrWhiteSpace(request.DatajudApiKey)
                    ? secretProtector.Encrypt(request.DatajudApiKey.Trim())
                    : existing.DatajudApiKeyEncrypted;

                IntegrationSettingEntity updated = existing with
                {
                    DatajudApiKeyEncrypted = encryptedKey,
                    UpdatedAt = timeProvider.GetUtcNow(),
                    UpdatedByUserId = currentUserProvider.GetCurrentUserId()
                };

                bool saved = await repository.TryUpdateAsync(updated, httpContext.RequestAborted).ConfigureAwait(false);
                if (!saved)
                    return await Task.FromResult<Result>(Result.CreateNotFound($"Integration setting '{id}' was not found.")).ToHttpResultAsync().ConfigureAwait(false);

                return await Task.FromResult(Result.CreateSuccessOk(ToDto(updated))).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<IntegrationSettingDto>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalIntegrationSettingsUpdate")
            .WithSummary("Updates tenant integration settings, re-encrypting the DataJud API key when provided.");

        group
            .MapDelete("/{id:long}", async (
                HttpContext httpContext,
                [FromServices] IRepository repository,
                long id) =>
            {
                await repository.DeleteAsync<IntegrationSettingEntity>(id, httpContext.RequestAborted).ConfigureAwait(false);
                return await Task.FromResult(Result.CreateSuccessOk()).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result>(StatusCodes.Status200OK)
            .WithName("LegalIntegrationSettingsDelete")
            .WithSummary("Deletes tenant integration settings.");
    }

    private static void MapIntegrationActions(IEndpointRouteBuilder builder)
    {
        RouteGroupBuilder group = builder
            .MapGroup("/api/v1/legal/integrations")
            .WithTags("Legal - Integrations")
            .RequireAuthorization();

        group
            .MapPost("/ai/execute", async (
                HttpContext httpContext,
                [FromServices] IAiGatewayService aiGateway,
                [FromServices] ICurrentUserProvider currentUserProvider,
                [FromBody] AiTaskRequest request) =>
            {
                long? companyId = currentUserProvider.GetCurrentCompanyId();
                long? userId = currentUserProvider.GetCurrentUserId();
                if (!companyId.HasValue || !userId.HasValue)
                    return await Task.FromResult<Result>(Result.CreateBadRequest("Active user and company context are required.")).ToHttpResultAsync().ConfigureAwait(false);

                return await aiGateway
                    .ExecuteTaskAsync(request, companyId.Value, userId.Value, httpContext.RequestAborted)
                    .ToHttpResultAsync()
                    .ConfigureAwait(false);
            })
            .RequireAuthorization(AuthorizationPolicies.CompanyStaff)
            .Produces<Result<AiTaskResponse>>(StatusCodes.Status200OK)
            .WithName("LegalIntegrationsAiExecute")
            .WithSummary("Executes a tenant-scoped BYOK AI legal task with confidentiality and PII masking enforcement.");

        group
            .MapPost("/ai/test", async (
                HttpContext httpContext,
                [FromServices] IAiGatewayService aiGateway,
                [FromServices] ICurrentUserProvider currentUserProvider) =>
            {
                long? companyId = currentUserProvider.GetCurrentCompanyId();
                if (!companyId.HasValue)
                    return await Task.FromResult<Result>(Result.CreateBadRequest("Active company context is required.")).ToHttpResultAsync().ConfigureAwait(false);

                return await aiGateway
                    .TestConnectionAsync(companyId.Value, httpContext.RequestAborted)
                    .ToHttpResultAsync()
                    .ConfigureAwait(false);
            })
            .RequireAuthorization(AuthorizationPolicies.CompanyAdmin)
            .Produces<Result<AiConnectionTestResponse>>(StatusCodes.Status200OK)
            .WithName("LegalIntegrationsAiTest")
            .WithSummary("Tests connectivity with the tenant's active BYOK AI provider.");

        group
            .MapPost("/ai/expand-question-search", async (
                HttpContext httpContext,
                [FromServices] IAiGatewayService aiGateway,
                [FromServices] ICurrentUserProvider currentUserProvider,
                [FromBody] ExpandQuestionSearchRequest request) =>
            {
                long? companyId = currentUserProvider.GetCurrentCompanyId();
                if (!companyId.HasValue || companyId.Value <= 0)
                    return await Task.FromResult<Result>(Result.CreateBadRequest("Active company context is required.")).ToHttpResultAsync().ConfigureAwait(false);

                return await aiGateway
                    .ExpandQuestionSearchAsync(request.Query, companyId.Value, httpContext.RequestAborted)
                    .ToHttpResultAsync()
                    .ConfigureAwait(false);
            })
            .RequireAuthorization(AuthorizationPolicies.CompanyMember)
            .Produces<Result<AiQuestionSearchResponse>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .WithName("LegalIntegrationsAiExpandQuestionSearch")
            .WithSummary("Expands a legal study query into related Portuguese legal terms and synonyms.");

        group
            .MapGet("/bcb/indices", async (
                HttpContext httpContext,
                [FromServices] IBcbIndicesService bcbService,
                [FromQuery] string index,
                [FromQuery] DateOnly startDate,
                [FromQuery] DateOnly endDate) => await bcbService
                .GetSeriesAsync(index, startDate, endDate, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyMember)
            .Produces<Result<IReadOnlyList<BcbSeriesEntry>>>(StatusCodes.Status200OK)
            .WithName("LegalIntegrationsBcbIndices")
            .WithSummary("Queries Banco Central SGS economic index series (IPCA, IGP-M, Selic, CDI).");

        group
            .MapPost("/bcb/calculate", async (
                HttpContext httpContext,
                [FromServices] IBcbIndicesService bcbService,
                [FromBody] BcbCorrectionRequest request) => await bcbService
                .CalculateMonetaryCorrectionAsync(request, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyMember)
            .Produces<Result<BcbCorrectionResponse>>(StatusCodes.Status200OK)
            .WithName("LegalIntegrationsBcbCalculate")
            .WithSummary("Calculates compounded monetary correction and simple monthly interest using BCB SGS indices.");

        group
            .MapGet("/brasil-api/cnpj/{cnpj}", async (
                HttpContext httpContext,
                [FromServices] IBrasilApiService brasilApi,
                string cnpj) => await brasilApi
                .LookupCnpjAsync(cnpj, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyStaff)
            .Produces<Result<BrasilApiCnpjResponse>>(StatusCodes.Status200OK)
            .WithName("LegalIntegrationsBrasilApiCnpj")
            .WithSummary("Looks up a Brazilian company by CNPJ via BrasilAPI.");

        group
            .MapGet("/brasil-api/cep/{cep}", async (
                HttpContext httpContext,
                [FromServices] IBrasilApiService brasilApi,
                string cep) => await brasilApi
                .LookupCepAsync(cep, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyStaff)
            .Produces<Result<BrasilApiCepResponse>>(StatusCodes.Status200OK)
            .WithName("LegalIntegrationsBrasilApiCep")
            .WithSummary("Looks up a Brazilian postal address by CEP via BrasilAPI.");

        group
            .MapGet("/brasil-api/banks", async (
                HttpContext httpContext,
                [FromServices] IBrasilApiService brasilApi) => await brasilApi
                .GetBanksAsync(httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyMember)
            .Produces<Result<IReadOnlyList<BrasilApiBankResponse>>>(StatusCodes.Status200OK)
            .WithName("LegalIntegrationsBrasilApiBanks")
            .WithSummary("Lists Brazilian banks via BrasilAPI.");

        group
            .MapGet("/brasil-api/holidays/{year:int}", async (
                HttpContext httpContext,
                [FromServices] IBrasilApiService brasilApi,
                int year) => await brasilApi
                .GetHolidaysAsync(year, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyMember)
            .Produces<Result<IReadOnlyList<BrasilApiHolidayResponse>>>(StatusCodes.Status200OK)
            .WithName("LegalIntegrationsBrasilApiHolidays")
            .WithSummary("Lists Brazilian national holidays for a given year via BrasilAPI.");

        group
            .MapPost("/datajud/query", async (
                HttpContext httpContext,
                [FromServices] IDatajudService datajudService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                [FromBody] DatajudQueryRequest request) => await datajudService
                .QueryByCnjAsync(request, currentUserProvider.GetCurrentCompanyId(), httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyStaff)
            .Produces<Result<DatajudQueryResponse>>(StatusCodes.Status200OK)
            .WithName("LegalIntegrationsDatajudQuery")
            .WithSummary("Queries lawsuit metadata and movements on CNJ DataJud.");

        group
            .MapPost("/djen/query", async (
                HttpContext httpContext,
                [FromServices] IDjenSyncService djenService,
                [FromBody] DjenQueryRequest request) => await djenService
                .QueryAsync(request, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyStaff)
            .Produces<Result<DjenQueryResponse>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .WithName("LegalIntegrationsDjenQuery")
            .WithSummary("Queries official CNJ DJEN communications by OAB, CNJ number, or date range.");

        group
            .MapPost("/djen/sync", async (
                HttpContext httpContext,
                [FromServices] IDjenSyncService djenService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                [FromBody] TriggerDjenSyncRequest? request) =>
            {
                long? companyId = currentUserProvider.GetCurrentCompanyId();
                if (!companyId.HasValue)
                    return await Task.FromResult<Result>(Result.CreateBadRequest("Active company context is required.")).ToHttpResultAsync().ConfigureAwait(false);

                return await djenService
                    .SyncCompanyOabsAsync(companyId.Value, request?.StartDate, request?.EndDate, httpContext.RequestAborted)
                    .ToHttpResultAsync()
                    .ConfigureAwait(false);
            })
            .RequireAuthorization(AuthorizationPolicies.CompanyStaff)
            .Produces<Result<DjenSyncSummary>>(StatusCodes.Status200OK)
            .WithName("LegalIntegrationsDjenSync")
            .WithSummary("Synchronizes all active monitored OABs for the current company against CNJ DJEN.");

        group
            .MapPost("/access/set", async (
                HttpContext httpContext,
                [FromServices] IUserAccessService accessService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                [FromBody] SetUserAccessRequest request) =>
            {
                bool isSuperuser = currentUserProvider.IsSuperuser();
                long? activeCompanyId = currentUserProvider.GetCurrentCompanyId();
                if (!isSuperuser && (!activeCompanyId.HasValue || activeCompanyId.Value <= 0 || request.CompanyId != activeCompanyId.Value))
                    return await Task.FromResult<Result>(Result.CreateForbidden("You are not allowed to manage access for another company.")).ToHttpResultAsync().ConfigureAwait(false);

                long actorUserId = currentUserProvider.GetCurrentUserId() ?? 0L;
                return await accessService
                    .SetUserAccessAsync(request, actorUserId, httpContext.RequestAborted)
                    .ToHttpResultAsync()
                    .ConfigureAwait(false);
            })
            .RequireAuthorization(AuthorizationPolicies.CompanyAdmin)
            .Produces<Result<SetUserAccessResponse>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status403Forbidden)
            .WithName("LegalIntegrationsSetUserAccess")
            .WithSummary("Transactionally updates a user's company role, confidentiality tiers, and ClientPortal link.");
    }

    private static AiProviderConfigDto ToDto(AiProviderConfigEntity entity) => new(
        entity.Id,
        entity.CreationTimestamp,
        entity.CompanyId,
        entity.Provider,
        entity.ModelName,
        !string.IsNullOrWhiteSpace(entity.ApiKeyEncrypted),
        entity.ApiKeyLast4,
        entity.CustomBaseUrl,
        entity.MaxAllowedConfidentiality,
        entity.MaskPiiBeforeSend,
        entity.Active,
        entity.UpdatedAt,
        entity.UpdatedByUserId);

    private static IntegrationSettingDto ToDto(IntegrationSettingEntity entity) => new(
        entity.Id,
        entity.CreationTimestamp,
        entity.CompanyId,
        !string.IsNullOrWhiteSpace(entity.DatajudApiKeyEncrypted),
        entity.UpdatedAt,
        entity.UpdatedByUserId);
}
