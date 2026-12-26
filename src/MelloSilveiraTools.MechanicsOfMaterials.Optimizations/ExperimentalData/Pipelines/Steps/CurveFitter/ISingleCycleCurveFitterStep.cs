using MelloSilveiraTools.Core.Pipelines.Steps;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Curve fitting pipeline step that processes one normalized <see cref="CurveCycle"/> at a time.
/// </summary>
public interface ISingleCycleCurveFitterStep : IMechanicalModelCurveFitterStep, IAsyncEnumerablePipelineStep<CurveCycle, MechanicalModelCurveFitOutput> { }
