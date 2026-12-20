using MelloSilveiraTools;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Legal;
using MelloSilveiraTools.Legal.Endpoints;
using MelloSilveiraTools.Legal.Integrations;
using MelloSilveiraTools.Legal.Integrations.Endpoints;
using MelloSilveiraTools.MechanicsOfMaterials.Endpoints;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.Endpoints;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Endpoints;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Endpoints;
using MelloSilveiraTools.Plugins.Application.Endpoints;
using MelloSilveiraTools.WebApi;
using MelloSilveiraTools.WebApi.Application.Endpoints;
using MelloSilveiraTools.WebApi.Application.RateLimiting;
using MelloSilveiraTools.WebApi.Authentication.External;
using MelloSilveiraTools.WebApi.Host;
using MelloSilveiraTools.WebApi.Host.Commands;
using MelloSilveiraTools.WebApi.Host.Endpoints;
using MelloSilveiraTools.WebApi.Host.Services;
using Microsoft.AspNetCore.HttpOverrides;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

Settings settings = builder.Configuration.Get<Settings>() ?? throw new InvalidOperationException("Failed to bind root 'Settings' from configuration.");

Result settingsValidation = settings.Validate(builder.Environment.IsDevelopment());
if (!settingsValidation.Success)
    throw new InvalidOperationException($"Invalid WebApi.Host settings:{Environment.NewLine}{settingsValidation.JoinedMessages}");

long maxRequestBodySizeBytes = Math.Max(settings.ExperimentalData.MaxCsvSizeBytes * 2, settings.Plugins.MaxPluginSizeBytes);
builder.ConfigureRequestBodyLimits(maxRequestBodySizeBytes);

LegalSettings? effectiveLegalSettings = null;
LegalIntegrationsSettings? effectiveLegalIntegrationsSettings = null;
if (settings.Modules.EnableLegal)
{
    LegalSettings configuredLegal = settings.Legal ?? new LegalSettings();
    effectiveLegalSettings = configuredLegal with
    {
        EnableTraining = settings.Modules.EnableTraining,
        DocumentDownloadSigningKey = !string.IsNullOrWhiteSpace(configuredLegal.DocumentDownloadSigningKey)
            ? configuredLegal.DocumentDownloadSigningKey
            : settings.Jwt.SigningKey
    };

    LegalIntegrationsSettings configuredIntegrations = settings.LegalIntegrations ?? new LegalIntegrationsSettings
    {
        UseMockIntegrations = true,
        EnableDjenBackgroundSync = false
    };
    effectiveLegalIntegrationsSettings = configuredIntegrations with
    {
        EncryptionKey = !string.IsNullOrWhiteSpace(configuredIntegrations.EncryptionKey)
            ? configuredIntegrations.EncryptionKey
            : settings.Jwt.EncryptionKey
    };
}

builder.Services.AddSingleton(settings);
builder.Services.AddToolsServices(
    defaultResiliencePipelineSettings: settings.DefaultResiliencePipeline,
    databaseSettings: settings.Database,
    encryptionSettings: settings.Encryption,
    pluginSettings: settings.Plugins,
    emailSettings: settings.Email,
    fileStorageSettings: settings.FileStorage,
    loggerSettings: settings.Logger,
    curveFitterOptions: settings.CurveFitter,
    experimentalDataSettings: settings.ExperimentalData,
    parametricSweepSettings: settings.ParametricSweep,
    pipelineProgressNotifierSettings: settings.PipelineProgressNotifier,
    mathematicsSettings: settings.Mathematics,
    addMechanicalModels: settings.AddMechanicalModels,
    addLegal: settings.Modules.EnableLegal,
    legalSettings: effectiveLegalSettings,
    legalIntegrationsSettings: effectiveLegalIntegrationsSettings);

builder.Services.AddWebApiHealthChecks(settings.Database);
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});
builder.Services.AddJweAuthentication(settings.Jwt);
builder.Services.AddExternalAuthentication(
    settings.ExternalAuth ?? new ExternalAuthSettings { UseMockProviders = false },
    enableEngineering: settings.Modules.EnableEngineering);
builder.Services.AddDefaultRateLimiting();
builder.Services.AddDefaultCors(settings.AllowedCorsOrigins, builder.Environment.IsDevelopment());
builder.Services.ConfigureToolsHttpJsonOptions();

builder.Services.AddSingleton<GetSampleDatasetsCommand>();
builder.Services.AddHostedService<SampleDatasetsStartupSeeder>();
builder.Services.AddSwaggerWithBearerSecurity();

WebApplication app = builder.Build();

await app.EnsureDatabaseRlsSafetyAsync().ConfigureAwait(false);

app.UseForwardedHeaders();
app.UseCustomMiddlewares();
app.UseSwaggerDocs();
app.UseCors();
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();
app.UseWebApiSecurityPipeline();

app.MapHealthEndpoint();
app.MapAuthEndpoints().RequireRateLimiting(RateLimitPolicies.Auth);
app.MapMfaEndpoints().RequireRateLimiting(RateLimitPolicies.Auth);
app.MapAccountRecoveryEndpoints().RequireRateLimiting(RateLimitPolicies.Auth);
app.MapExternalAuthEndpoints().RequireRateLimiting(RateLimitPolicies.Auth);
app.MapCompaniesEndpoints();
app.MapAuditLogsEndpoints();
app.MapGet("/api/v1/auth/public-config", (Settings hostSettings, IExternalAuthService externalAuthService) => Results.Ok(new
{
    enableEngineering = hostSettings.Modules.EnableEngineering,
    enableLegal = hostSettings.Modules.EnableLegal,
    enableTraining = hostSettings.Modules.EnableTraining,
    externalAuthProviders = externalAuthService.GetAvailableProviders(),
    useMockExternalAuth = externalAuthService.UseMockProviders
}))
    .WithTags("Auth")
    .AllowAnonymous()
    .WithName("AuthPublicConfig")
    .WithSummary("Returns host module flags and enabled external authentication providers.");
app.MapStorageEntryMetadataEndpoints(requireAuthForMutations: true).RequireRateLimiting(RateLimitPolicies.AnonymousCompute);
app.MapPluginEndpoints(uploadRateLimitPolicy: RateLimitPolicies.PluginUpload);

if (settings.Modules.EnableEngineering)
{
    app.MapSamplesEndpoints();
    app.MapExperimentalDataEndpoints().RequireRateLimiting(RateLimitPolicies.AnonymousCompute);
    app.MapParametricSweepEndpoints().RequireRateLimiting(RateLimitPolicies.AnonymousCompute);
    app.MapPipelineProgressEndpoints();
    app.MapOptimizationsCrudEndpoints(requireAuthForMutations: true);
    app.MapMechanicsOfMaterialsEndpoints().RequireRateLimiting(RateLimitPolicies.AnonymousCompute);
}

if (settings.Modules.EnableLegal)
{
    app.MapLegalCoreEndpoints();
    app.MapLegalDocumentsEndpoints();
    app.MapLegalFinanceEndpoints();
    app.MapLegalIntegrationsEndpoints();
    if (settings.Modules.EnableTraining)
        app.MapLegalTrainingEndpoints();
}

app.MapFallbackToFile("index.html").AllowAnonymous();

await app.RunAsync();
