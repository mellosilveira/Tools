namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Commands.GetModels;

/// <summary>
/// Describes a mechanical constitutive model supported by the OAAT parametric sweep pipeline,
/// exposing the exact variable keys accepted in <c>ConstantVariables</c> and <c>ArrayVariables</c>.
/// </summary>
/// <param name="MechanicalModelName">Registered constitutive model name.</param>
/// <param name="ConstantVariableNames">Ordered scalar variable keys constructed by the model's <c>ParametricSweepGeneratorStepBase&lt;T&gt;</c>.</param>
/// <param name="ArrayVariableNames">Ordered array variable keys constructed by the model's <c>ParametricSweepGeneratorStepBase&lt;T&gt;</c>.</param>
public sealed record ParametricSweepModelMetadata(
    string MechanicalModelName,
    IReadOnlyList<string> ConstantVariableNames,
    IReadOnlyList<string> ArrayVariableNames);
