using MelloSilveiraTools.Core.Caching;
using MelloSilveiraTools.Legal.Integrations.Access;
using MelloSilveiraTools.Legal.Integrations.Ai;
using MelloSilveiraTools.Legal.Integrations.Banking;
using MelloSilveiraTools.Legal.Integrations.Bcb;
using MelloSilveiraTools.Legal.Integrations.BrasilApi;
using MelloSilveiraTools.Legal.Integrations.Datajud;
using MelloSilveiraTools.Legal.Integrations.Djen;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using MelloSilveiraTools.WebApi.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.Legal.Integrations;

/// <summary>
/// Provides dependency injection registration extensions for <c>MelloSilveiraTools.Legal.Integrations</c>.
/// </summary>
public static class DependencyInjection
{
    private const string DefaultUserAgent = "Mozilla/5.0 (compatible; MelloSilveiraTools.Legal/1.0)";

    /// <summary>
    /// Registers <see cref="LegalIntegrationsSettings"/>, resilience pipelines, secret protection,
    /// typed HTTP clients, and all six legal integration services.
    /// </summary>
    /// <param name="services">Service collection receiving registrations.</param>
    /// <param name="legalIntegrationsSettings">Optional external integration configuration settings.</param>
    /// <returns>The same <paramref name="services"/> instance to allow call chaining.</returns>
    public static IServiceCollection AddLegalIntegrationsServices(
        this IServiceCollection services,
        LegalIntegrationsSettings? legalIntegrationsSettings = null)
    {
        LegalIntegrationsSettings resolvedSettings = legalIntegrationsSettings ?? new LegalIntegrationsSettings();
        services.AddSingleton(resolvedSettings);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ISingleLevelCache, InMemorySingleLevelCache>();

        services.TryAddSingleton(serviceProvider =>
        {
            ILogger<LegalHttpResiliencePipeline> logger = serviceProvider.GetRequiredService<ILogger<LegalHttpResiliencePipeline>>();
            return new LegalHttpResiliencePipeline(logger, resolvedSettings.ResiliencePipeline);
        });

        services.TryAddSingleton<ILegalSecretProtector>(serviceProvider =>
        {
            string? masterKey = resolvedSettings.EncryptionKey;
            if (string.IsNullOrWhiteSpace(masterKey))
                masterKey = serviceProvider.GetService<JwtSettings>()?.EncryptionKey;

            return new LegalSecretProtector(masterKey);
        });

        RegisterNamedHttpClient(services, LegalHttpClientNames.AiGateway);
        RegisterNamedHttpClient(services, LegalHttpClientNames.Bcb);
        RegisterNamedHttpClient(services, LegalHttpClientNames.BrasilApi);
        RegisterNamedHttpClient(services, LegalHttpClientNames.Datajud);
        RegisterNamedHttpClient(services, LegalHttpClientNames.Djen);
        RegisterNamedHttpClient(services, LegalHttpClientNames.StoneBanking);
        RegisterNamedHttpClient(services, LegalHttpClientNames.PagarMe);

        services.TryAddSingleton<IAiGatewayService, AiGatewayService>();
        services.TryAddSingleton<IBcbIndicesService, BcbIndicesService>();
        services.TryAddSingleton<IBrasilApiService, BrasilApiService>();
        services.TryAddSingleton<IDatajudService, DatajudService>();
        services.TryAddSingleton<IDjenSyncService, DjenSyncService>();
        services.TryAddSingleton<IUserAccessService, UserAccessService>();

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IBankProvider, StoneBankProvider>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPaymentProvider, PagarMePaymentProvider>());
        services.TryAddSingleton<IBankingReconciliationService, BankingReconciliationService>();

        if (resolvedSettings.EnableDjenBackgroundSync && resolvedSettings.DjenSyncIntervalMinutes is > 0)
            services.AddHostedService<DjenSyncBackgroundService>();

        if (resolvedSettings.Banking is { EnableWebhookInboxProcessor: true, WebhookInboxIntervalSeconds: > 0 })
            services.AddHostedService<WebhookInboxProcessorBackgroundService>();

        if (resolvedSettings.Banking is { EnableBankSyncFallback: true, BankSyncFallbackIntervalMinutes: > 0 })
            services.AddHostedService<BankSyncFallbackBackgroundService>();

        return services;
    }

    private static void RegisterNamedHttpClient(IServiceCollection services, string name)
    {
        services.AddHttpClient(name, static client =>
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", DefaultUserAgent);
            // Individual service calls enforce exact per-endpoint linked cancellation timeouts.
            client.Timeout = Timeout.InfiniteTimeSpan;
        });
    }
}
