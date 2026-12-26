using MelloSilveiraTools.Core.Pipelines.Steps;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Curve fitting pipeline step that requires all normalized <see cref="CurveCycle"/> instances collected into a single batch.
/// </summary>
public interface IMultiCycleCurveFitterStep : IMechanicalModelCurveFitterStep, IAsyncEnumerablePipelineStep<CurveCycle[], MechanicalModelCurveFitOutput>
{
}
