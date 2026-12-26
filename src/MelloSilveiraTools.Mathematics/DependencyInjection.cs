using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Models.NumericalMethods;
using MelloSilveiraTools.Mathematics.NumericalMethods.DifferentialEquation;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.Mathematics.Statistics;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using Microsoft.Extensions.DependencyInjection;

namespace MelloSilveiraTools.Mathematics;

/// <summary>
/// Provides extension methods to register services from the MelloSilveiraTools.Mathematics package.
/// </summary>
public static class MathematicsDependencyInjection
{
    /// <summary>
    /// Register numerical methods (Newmark, Newmark-β), root-finding algorithms, differential equation solvers,
    /// and optional <see cref="MathematicsSettings"/> default service bindings.
    /// </summary>
    /// <param name="services">Service collection that receives the registrations.</param>
    /// <param name="settings">Optional settings specifying the default <see cref="IRootFinding"/> and <see cref="IDifferentialEquationMethod"/> implementations.</param>
    /// <returns>The same <paramref name="services"/> instance to allow call chaining.</returns>
    public static IServiceCollection AddMathematicsServices(this IServiceCollection services, MathematicsSettings? settings = null)
    {
        if (settings is not null)
            services
                .AddSingleton(settings)
                .AddSingleton(provider => provider.GetRequiredKeyedService<IDifferentialEquationMethod>(settings.DefaultDifferentialEquationMethodType))
                .AddSingleton(provider => provider.GetRequiredKeyedService<IIntegration>(settings.DefaultIntegrationMethodType))
                .AddSingleton(provider => provider.GetRequiredKeyedService<IRootFinding>(settings.DefaultRootFindingAlgorithm));

        return services
            // Register numerical methods.
            .AddSingleton<IDifferentiation, Differentiation>()
            .AddKeyedSingleton<IDifferentialEquationMethod, NewmarkMethod>(DifferentialEquationMethodType.Newmark)
            .AddKeyedSingleton<IDifferentialEquationMethod, NewmarkBetaMethod>(DifferentialEquationMethodType.NewmarkBeta)
            .AddKeyedSingleton<IIntegration, SimpsonRuleIntegration>(IntegrationMethodType.Simpson)
            .AddKeyedSingleton<IIntegration, GaussLegendreIntegration>(IntegrationMethodType.GaussLegendre)
            .AddKeyedSingleton<IRootFinding, BisectionMethod>(RootFindingAlgorithm.BisectionMethod)
            .AddKeyedSingleton<IRootFinding, BrentMethod>(RootFindingAlgorithm.BrentMethod)
            .AddKeyedSingleton<IRootFinding, StepByStepMethod>(RootFindingAlgorithm.StepByStepMethod)
            // Register factories.
            .AddSingleton<FunctionFactory>()
            // Register calculators.
            .AddSingleton<IStatisticsCalculator, StatisticsCalculator>()
            .AddSingleton<IGoodnessOfFitCalculator, GoodnessOfFitCalculator>();
    }
}
