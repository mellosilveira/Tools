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
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.SimplifiedFung;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Factories;

/// <summary>
/// Factory responsible for instantiating concrete <see cref="IMechanicalModelCurveFitterStep"/> implementations
/// and the corresponding segment-aggregation function for the requested mechanical model and target segments.
/// </summary>
/// <param name="loggerFactory">The logger factory for creating step-specific loggers.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="serviceLocator">The service locator for resolving model calculators and curve fitters.</param>
public sealed class MechanicalModelStepFactory(
    ILoggerFactory loggerFactory,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    ServiceLocator serviceLocator)
{
    /// <summary>
    /// Creates a concrete <see cref="IMechanicalModelCurveFitterStep"/> implementation matching the requested
    /// mechanical model and target segments, along with a mapping function that aggregates incoming
    /// <see cref="CurveSegment"/> items into <see cref="CurveSegment"/> arrays ready for fitting.
    /// </summary>
    /// <param name="mechanicalModelName">The mechanical model identifier (e.g. <c>"Schapery"</c>, <c>"Fung"</c>, <c>"SimplifiedFung"</c>).</param>
    /// <param name="targetSegments">The segment types to fit in chronological order.</param>
    /// <param name="curveFitterType">The curve fitting algorithm type to resolve.</param>
    /// <param name="targetRSquared">Mandatory target R² determination coefficient requested by the user.</param>
    /// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
    /// <returns>The created curve fitter step and its segment-aggregation mapping function.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="mechanicalModelName"/> does not identify a registered constitutive model.</exception>
    public (IMechanicalModelCurveFitterStep Step, Func<CurveSegment, CurveSegment[]?> AggregateSegments) CreateCurveFitterStep(string mechanicalModelName, IReadOnlyList<SegmentType> targetSegments, CurveFitterType curveFitterType, double targetRSquared, double confidenceLevel = 0.95)
    {
        ICurveFitter curveFitter = serviceLocator.GetRequiredKeyedService<ICurveFitter>(curveFitterType);

        IMechanicalModelCurveFitterStep step = mechanicalModelName switch
        {
            nameof(MechanicalModel.Maxwell) => CreateMaxwellStep(curveFitter, targetRSquared, confidenceLevel),
            nameof(MechanicalModel.Fung) => CreateFungStep(curveFitter, targetRSquared, confidenceLevel),
            nameof(MechanicalModel.SimplifiedFung) => CreateSimplifiedFungStep(curveFitter, targetRSquared, confidenceLevel),
            nameof(MechanicalModel.Schapery) => CreateSchaperyStep(curveFitter, targetSegments, targetRSquared, confidenceLevel),
            nameof(MechanicalModel.ModifiedSuperpositionMethod) => CreateModifiedSuperpositionMethodStep(curveFitter, targetSegments, targetRSquared, confidenceLevel),
            _ => throw new ArgumentException($"Unknown mechanical model: '{mechanicalModelName}'.", nameof(mechanicalModelName))
        };

        return (step, CreateCycleAggregator(targetSegments));
    }

    private MaxwellCurveFitterStep CreateMaxwellStep(ICurveFitter curveFitter, double targetRSquared, double confidenceLevel) => new(
        serviceLocator.GetRequiredService<IMaxwellModelCalculator>(),
        curveFitter,
        goodnessOfFitCalculator,
        targetRSquared,
        confidenceLevel);

    private FungCurveFitterStep CreateFungStep(ICurveFitter curveFitter, double targetRSquared, double confidenceLevel) => new(
        serviceLocator.GetRequiredService<IFungModelCalculator>(),
        curveFitter,
        goodnessOfFitCalculator,
        targetRSquared,
        confidenceLevel);

    private SimplifiedFungCurveFitterStep CreateSimplifiedFungStep(ICurveFitter curveFitter, double targetRSquared, double confidenceLevel) => new(
        serviceLocator.GetRequiredService<ISimplifiedFungModelCalculator>(),
        curveFitter,
        goodnessOfFitCalculator,
        targetRSquared,
        confidenceLevel);

    private SchaperyCurveFitterStep CreateSchaperyStep(
        ICurveFitter curveFitter,
        IReadOnlyList<SegmentType> targetSegments,
        double targetRSquared,
        double confidenceLevel) => new(
            loggerFactory.CreateLogger<SchaperyCurveFitterStep>(),
            serviceLocator.GetRequiredService<ISchaperyModelCalculator>(),
            curveFitter,
            goodnessOfFitCalculator,
            targetSegments,
            serviceLocator.GetRequiredService<FunctionFactory>(),
            serviceLocator.GetRequiredService<FunctionCurveFitterFactory>(),
            targetRSquared,
            confidenceLevel);

    private ModifiedSuperpositionMethodCurveFitterStep CreateModifiedSuperpositionMethodStep(
        ICurveFitter curveFitter,
        IReadOnlyList<SegmentType> targetSegments,
        double targetRSquared,
        double confidenceLevel) => new(
            loggerFactory.CreateLogger<ModifiedSuperpositionMethodCurveFitterStep>(),
            serviceLocator.GetRequiredService<IModifiedSuperpositionMethodCalculator>(),
            curveFitter,
            goodnessOfFitCalculator,
            targetSegments,
            serviceLocator.GetRequiredService<FunctionFactory>(),
            serviceLocator.GetRequiredService<FunctionCurveFitterFactory>(),
            targetRSquared,
            confidenceLevel);

    private static Func<CurveSegment, CurveSegment[]?> CreateCycleAggregator(IReadOnlyList<SegmentType> targetSegments)
    {
        List<CurveSegment> currentCycle = [];
        return segment =>
        {
            bool matched = MechanicalModelCurveFitterStepBase.TryAdvanceCycle(segment, targetSegments, currentCycle, out CurveSegment[]? completedCycle);
            return matched ? completedCycle : null;
        };
    }
}
