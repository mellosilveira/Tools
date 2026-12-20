using Microsoft.Extensions.DependencyInjection;

namespace MelloSilveiraTools.Legal.Integrations;

/// <summary>
/// Provides dependency injection registration extensions for <c>MelloSilveiraTools.Legal.Integrations</c>.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers <see cref="LegalIntegrationsSettings"/> and legal external integration services.
    /// </summary>
    /// <param name="services">Service collection receiving registrations.</param>
    /// <param name="legalIntegrationsSettings">Optional external integration configuration settings.</param>
    /// <returns>The same <paramref name="services"/> instance to allow call chaining.</returns>
    public static IServiceCollection AddLegalIntegrationsServices(
        this IServiceCollection services,
        LegalIntegrationsSettings? legalIntegrationsSettings = null)
    {
        LegalIntegrationsSettings resolvedSettings = legalIntegrationsSettings ?? new LegalIntegrationsSettings();
        return services.AddSingleton(resolvedSettings);
    }
}
