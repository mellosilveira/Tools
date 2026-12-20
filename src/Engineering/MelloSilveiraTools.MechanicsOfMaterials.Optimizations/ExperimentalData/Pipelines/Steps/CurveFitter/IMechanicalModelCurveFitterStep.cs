using MelloSilveiraTools.Core.Pipelines.Steps;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Represents a pipeline step that fits constitutive model parameters from a
/// <see cref="CurveSegment"/> array representing one cycle or a consolidated multi-cycle batch.
/// Inherits <see cref="IPipelineStep"/> for telemetry and tracing.
/// </summary>
public interface IMechanicalModelCurveFitterStep : IAsyncEnumerablePipelineStep<CurveSegment[], MechanicalModelCurveFitOutput>;