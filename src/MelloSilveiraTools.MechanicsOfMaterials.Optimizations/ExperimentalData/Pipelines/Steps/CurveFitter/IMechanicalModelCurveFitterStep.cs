using MelloSilveiraTools.Core.Pipelines.Steps;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Marker base interface for mechanical constitutive curve fitting pipeline steps.
/// Concrete steps implement <see cref="ISingleCycleCurveFitterStep"/> or <see cref="IMultiCycleCurveFitterStep"/>.
/// </summary>
public interface IMechanicalModelCurveFitterStep : IPipelineStep, IAsyncDisposable;
