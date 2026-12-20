using Microsoft.Extensions.DependencyInjection;

namespace MelloSilveiraTools.Legal;

/// <summary>
/// Provides dependency injection registration extensions for <c>MelloSilveiraTools.Legal</c>.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers <see cref="LegalSettings"/> and core legal domain services.
    /// </summary>
    /// <param name="services">Service collection receiving registrations.</param>
    /// <param name="legalSettings">Optional legal domain configuration settings.</param>
    /// <returns>The same <paramref name="services"/> instance to allow call chaining.</returns>
    public static IServiceCollection AddLegalServices(
        this IServiceCollection services,
        LegalSettings? legalSettings = null)
    {
        LegalSettings resolvedSettings = legalSettings ?? new LegalSettings();
        return services.AddSingleton(resolvedSettings);
    }
}
