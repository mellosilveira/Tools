using System.Security.Cryptography;
using MelloSilveiraTools.Legal.Finance.Services;
using MelloSilveiraTools.Legal.Services;
using MelloSilveiraTools.WebApi.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MelloSilveiraTools.Legal;

/// <summary>
/// Provides dependency injection registration extensions for <c>MelloSilveiraTools.Legal</c>.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers <see cref="LegalSettings"/>, transactional finance engine, joined query service,
    /// and signed document download token service.
    /// </summary>
    /// <param name="services">Service collection receiving registrations.</param>
    /// <param name="legalSettings">Optional legal domain configuration settings.</param>
    /// <returns>The same <paramref name="services"/> instance to allow call chaining.</returns>
    public static IServiceCollection AddLegalServices(
        this IServiceCollection services,
        LegalSettings? legalSettings = null)
    {
        LegalSettings resolvedSettings = legalSettings ?? new LegalSettings();
        services.AddSingleton(resolvedSettings);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ILegalFinanceService, LegalFinanceService>();
        services.TryAddSingleton<ILegalQueryService, LegalQueryService>();
        services.TryAddSingleton<IDocumentDownloadTokenService>(serviceProvider =>
        {
            TimeProvider timeProvider = serviceProvider.GetRequiredService<TimeProvider>();
            string? signingKey = resolvedSettings.DocumentDownloadSigningKey;
            if (string.IsNullOrWhiteSpace(signingKey))
                signingKey = serviceProvider.GetService<JwtSettings>()?.SigningKey;

            if (string.IsNullOrWhiteSpace(signingKey))
                signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

            return new DocumentDownloadTokenService(timeProvider, signingKey, resolvedSettings.DocumentDownloadTokenTtlSeconds);
        });

        return services;
    }
}
