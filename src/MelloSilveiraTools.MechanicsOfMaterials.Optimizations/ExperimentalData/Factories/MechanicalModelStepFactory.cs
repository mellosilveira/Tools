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
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Schapery;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Factories;

/// <summary>
/// Factory responsible for instantiating concrete <see cref="IMechanicalModelCurveFitterStep"/> implementations
/// for the requested mechanical constitutive model.
/// </summary>
/// <param name="loggerFactory">The logger factory for creating step-specific loggers.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="serviceLocator">The service locator for resolving model calculators and curve fitters.</param>
public sealed class MechanicalModelStepFactory(ILoggerFactory loggerFactory, IGoodnessOfFitCalculator goodnessOfFitCalculator, ServiceLocator serviceLocator)
{
    /// <summary>
    /// Creates a concrete <see cref="IMechanicalModelCurveFitterStep"/> implementation matching the requested mechanical model.
    /// </summary>
    /// <param name="mechanicalModelName">The mechanical model identifier (e.g. <c>"Schapery"</c>, <c>"Fung"</c>, <c>"SimplifiedFung"</c>).</param>
    /// <param name="curveFitterType">The curve fitting algorithm type to resolve.</param>
    /// <param name="targetRSquared">Mandatory target R² determination coefficient requested by the user.</param>
    /// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
    /// <param name="coarseTimeStepScales">Optional coarse-to-fine time-step scale multipliers. When <see langword="null"/>, defaults to the step base values.</param>
    /// <returns>The created curve fitter step.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="mechanicalModelName"/> does not identify a registered constitutive model.</exception>
    public IMechanicalModelCurveFitterStep CreateCurveFitterStep(string mechanicalModelName, CurveFitterType curveFitterType, double targetRSquared, double confidenceLevel = 0.95, IReadOnlyList<double>? coarseTimeStepScales = null)
    {
        ICurveFitter curveFitter = serviceLocator.GetRequiredKeyedService<ICurveFitter>(curveFitterType);

        return mechanicalModelName switch
        {
            nameof(MechanicalModel.Maxwell) => CreateMaxwellStep(curveFitter, targetRSquared, confidenceLevel, coarseTimeStepScales),
            nameof(MechanicalModel.Fung) => CreateFungStep(curveFitter, targetRSquared, confidenceLevel, coarseTimeStepScales),
            nameof(MechanicalModel.SimplifiedFung) => CreateSimplifiedFungStep(curveFitter, targetRSquared, confidenceLevel, coarseTimeStepScales),
            nameof(MechanicalModel.Schapery) => CreateSchaperyStep(curveFitter, targetRSquared, confidenceLevel, coarseTimeStepScales),
            nameof(MechanicalModel.ModifiedSuperpositionMethod) => CreateModifiedSuperpositionMethodStep(curveFitter, targetRSquared, confidenceLevel, coarseTimeStepScales),
            _ => throw new ArgumentException($"Unknown mechanical model: '{mechanicalModelName}'.", nameof(mechanicalModelName))
        };
    }

    private MaxwellCurveFitterStep CreateMaxwellStep(ICurveFitter curveFitter, double targetRSquared, double confidenceLevel, IReadOnlyList<double>? coarseTimeStepScales) => new(
        serviceLocator.GetRequiredService<IMaxwellModelCalculator>(),
        curveFitter,
        goodnessOfFitCalculator,
        targetRSquared,
        confidenceLevel,
        coarseTimeStepScales);

    private FungCurveFitterStep CreateFungStep(ICurveFitter curveFitter, double targetRSquared, double confidenceLevel, IReadOnlyList<double>? coarseTimeStepScales) => new(
        serviceLocator.GetRequiredService<IFungModelCalculator>(),
        curveFitter,
        goodnessOfFitCalculator,
        targetRSquared,
        confidenceLevel,
        coarseTimeStepScales);

    private SimplifiedFungCurveFitterStep CreateSimplifiedFungStep(ICurveFitter curveFitter, double targetRSquared, double confidenceLevel, IReadOnlyList<double>? coarseTimeStepScales) => new(
        serviceLocator.GetRequiredService<ISimplifiedFungModelCalculator>(),
        curveFitter,
        goodnessOfFitCalculator,
        targetRSquared,
        confidenceLevel,
        coarseTimeStepScales);

    private SchaperyCurveFitterStep CreateSchaperyStep(ICurveFitter curveFitter, double targetRSquared, double confidenceLevel, IReadOnlyList<double>? coarseTimeStepScales) => new(
        loggerFactory.CreateLogger<SchaperyCurveFitterStep>(),
        serviceLocator.GetRequiredService<ISchaperyModelCalculator>(),
        curveFitter,
        goodnessOfFitCalculator,
        serviceLocator.GetRequiredService<FunctionFactory>(),
        serviceLocator.GetRequiredService<FunctionCurveFitterFactory>(),
        targetRSquared,
        confidenceLevel,
        coarseTimeStepScales);

    private ModifiedSuperpositionMethodCurveFitterStep CreateModifiedSuperpositionMethodStep(ICurveFitter curveFitter, double targetRSquared, double confidenceLevel, IReadOnlyList<double>? coarseTimeStepScales) => new(
        loggerFactory.CreateLogger<ModifiedSuperpositionMethodCurveFitterStep>(),
        serviceLocator.GetRequiredService<IModifiedSuperpositionMethodCalculator>(),
        curveFitter,
        goodnessOfFitCalculator,
        serviceLocator.GetRequiredService<FunctionFactory>(),
        serviceLocator.GetRequiredService<FunctionCurveFitterFactory>(),
        targetRSquared,
        confidenceLevel,
        coarseTimeStepScales);
}
