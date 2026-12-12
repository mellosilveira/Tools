using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.Fung;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.SimplifiedFung;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Fung;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Factories;

/// <summary>
/// Implementation of <see cref="IMechanicalModelStepFactory"/> that instantiates
/// concrete <see cref="IMechanicalModelCurveFitterStep"/> instances for the requested mechanical model.
/// </summary>
/// <param name="loggerFactory">The logger factory for creating step-specific loggers.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="serviceLocator">The service locator for resolving model calculators and curve fitters.</param>
public sealed class MechanicalModelStepFactory(
    ILoggerFactory loggerFactory,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    ServiceLocator serviceLocator) : IMechanicalModelStepFactory
{
    /// <inheritdoc />
    public IMechanicalModelCurveFitterStep CreateCurveFitterStep(string mechanicalModelName, IReadOnlyList<SegmentType> targetSegments, CurveFitterType curveFitterType, double targetRSquared, double confidenceLevel = 0.95)
    {
        ICurveFitter curveFitter = serviceLocator.GetRequiredKeyedService<ICurveFitter>(curveFitterType);

        return mechanicalModelName switch
        {
            nameof(MechanicalModel.Maxwell) => new MaxwellCurveFitterStep(
                serviceLocator.GetRequiredService<IMaxwellModelCalculator>(),
                curveFitter,
                goodnessOfFitCalculator,
                targetSegments,
                targetRSquared,
                confidenceLevel),

            nameof(MechanicalModel.Fung) => new FungCurveFitterStep(
                serviceLocator.GetRequiredService<IFungModelCalculator>(),
                curveFitter,
                goodnessOfFitCalculator,
                targetSegments,
                targetRSquared,
                confidenceLevel),

            nameof(MechanicalModel.SimplifiedFung) => new SimplifiedFungCurveFitterStep(
                serviceLocator.GetRequiredService<ISimplifiedFungModelCalculator>(),
                curveFitter,
                goodnessOfFitCalculator,
                targetSegments,
                targetRSquared,
                confidenceLevel),

            nameof(MechanicalModel.Schapery) => new SchaperyCurveFitterStep(
                loggerFactory.CreateLogger<SchaperyCurveFitterStep>(),
                serviceLocator.GetRequiredService<ISchaperyModelCalculator>(),
                curveFitter,
                goodnessOfFitCalculator,
                targetSegments,
                serviceLocator.GetRequiredService<FunctionFactory>(),
                serviceLocator.GetRequiredService<FunctionCurveFitterFactory>(),
                targetRSquared,
                confidenceLevel),

            nameof(MechanicalModel.ModifiedSuperpositionMethod) => new ModifiedSuperpositionMethodCurveFitterStep(
                loggerFactory.CreateLogger<ModifiedSuperpositionMethodCurveFitterStep>(),
                serviceLocator.GetRequiredService<IModifiedSuperpositionMethodCalculator>(),
                curveFitter,
                goodnessOfFitCalculator,
                targetSegments,
                serviceLocator.GetRequiredService<FunctionFactory>(),
                serviceLocator.GetRequiredService<FunctionCurveFitterFactory>(),
                targetRSquared,
                confidenceLevel),

            _ => throw new ArgumentException($"Unknown mechanical model: '{mechanicalModelName}'.", nameof(mechanicalModelName))
        };
    }
}
