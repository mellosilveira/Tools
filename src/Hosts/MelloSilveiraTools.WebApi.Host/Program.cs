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
using Microsoft.Extensions.FileProviders;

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
app.Use(async (HttpContext context, RequestDelegate next) =>
{
    string? path = context.Request.Path.Value;
    if (settings.Modules.EnableLegal && string.Equals(path, "/legal", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Redirect("/legal/", permanent: false);
        return;
    }

    if (settings.Modules.EnableEngineering && string.Equals(path, "/engineering", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Redirect("/engineering/", permanent: false);
        return;
    }

    await next(context).ConfigureAwait(false);
});
app.UseBlazorFrameworkFiles("/engineering");
app.UseStaticFiles();

string webRootPath = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
string legalWebRootPath = Path.Combine(webRootPath, "legal");
bool hasLegalStaticAssets = Directory.Exists(legalWebRootPath);
if (hasLegalStaticAssets)
{
    PhysicalFileProvider legalFileProvider = new(legalWebRootPath);
    app.Lifetime.ApplicationStopped.Register(legalFileProvider.Dispose);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = legalFileProvider,
        RequestPath = "/legal"
    });
}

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
    app.MapLegalBankingEndpoints();
    if (settings.Modules.EnableTraining)
        app.MapLegalTrainingEndpoints();
}

if (settings.Modules.EnableLegal)
{
    string legalIndexFilePath = Path.Combine(legalWebRootPath, "index.html");
    if (File.Exists(legalIndexFilePath))
    {
        app.MapGet("/legal/", () => Results.File(legalIndexFilePath, "text/html; charset=utf-8"))
            .AllowAnonymous()
            .ExcludeFromDescription();
        app.MapFallback("/legal/{*path:nonfile}", () => Results.File(legalIndexFilePath, "text/html; charset=utf-8"))
            .AllowAnonymous();
    }
    else
    {
        app.MapGet("/legal/{*path:nonfile}", () => Results.Problem(
            title: "Legal WebUI not built",
            detail: "Static assets were not found under 'wwwroot/legal'. Build 'src/Hosts/MelloSilveiraTools.Legal.WebUi' or run via Docker.",
            statusCode: StatusCodes.Status404NotFound))
            .AllowAnonymous()
            .ExcludeFromDescription();
    }
}

if (settings.Modules.EnableEngineering)
    app.MapFallbackToFile("/engineering/{*path:nonfile}", "engineering/index.html").AllowAnonymous();

app.MapGet("/", () =>
{
    if (settings.Modules.EnableLegal && settings.Modules.EnableEngineering)
    {
        const string portalHtml = """
            <!DOCTYPE html>
            <html lang="en">
            <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1.0" />
                <title>MelloSilveiraTools — Application Portal</title>
                <style>
                    :root { color-scheme: light dark; font-family: system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif; }
                    body { margin: 0; min-height: 100vh; display: grid; place-items: center; background: #0f172a; color: #f8fafc; padding: 1.5rem; }
                    main { width: 100%; max-width: 720px; background: #1e293b; border: 1px solid #334155; border-radius: 16px; padding: 2rem; box-shadow: 0 20px 40px rgba(0, 0, 0, 0.35); }
                    h1 { margin: 0 0 0.5rem; font-size: 1.75rem; }
                    p { margin: 0 0 1.5rem; color: #cbd5e1; }
                    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 1rem; }
                    a.card { display: block; text-decoration: none; color: inherit; background: #0f172a; border: 1px solid #334155; border-radius: 12px; padding: 1.25rem; transition: border-color 0.15s ease, transform 0.15s ease; }
                    a.card:hover { border-color: #38bdf8; transform: translateY(-2px); }
                    a.card strong { display: block; font-size: 1.1rem; margin-bottom: 0.35rem; color: #38bdf8; }
                    a.card span { font-size: 0.9rem; color: #94a3b8; }
                    footer { margin-top: 1.5rem; display: flex; gap: 1rem; font-size: 0.875rem; }
                    footer a { color: #93c5fd; text-decoration: none; }
                    footer a:hover { text-decoration: underline; }
                </style>
            </head>
            <body>
                <main>
                    <h1>MelloSilveiraTools</h1>
                    <p>Select a module workbench hosted on this instance.</p>
                    <div class="grid">
                        <a class="card" href="/legal/">
                            <strong>Legal Workbench</strong>
                            <span>Multi-tenant law office management, cases, documents, finance, and integrations.</span>
                        </a>
                        <a class="card" href="/engineering/">
                            <strong>Engineering Workbench</strong>
                            <span>Viscoelastic constitutive modeling, curve fitting, and parametric sweeps.</span>
                        </a>
                    </div>
                    <footer>
                        <a href="/swagger">Swagger API Docs</a>
                        <a href="/api/health">API Health</a>
                    </footer>
                </main>
            </body>
            </html>
            """;
        return Results.Content(portalHtml, "text/html; charset=utf-8");
    }

    if (settings.Modules.EnableLegal)
        return Results.Redirect("/legal/", permanent: false);

    if (settings.Modules.EnableEngineering)
        return Results.Redirect("/engineering/", permanent: false);

    return Results.Redirect("/swagger", permanent: false);
})
    .AllowAnonymous()
    .ExcludeFromDescription();

await app.RunAsync();
