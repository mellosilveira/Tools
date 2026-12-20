using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Pipelines.Steps.Generators;

/// <summary>
/// Strongly typed OAT (One-at-a-Time) generator pipeline step for Maxwell linear viscoelastic constitutive parameters.
/// </summary>
public sealed class MaxwellParametricSweepGeneratorStep : ParametricSweepGeneratorStepBase<MaxwellConstitutiveParameters>
{
    /// <inheritdoc />
    protected override IEnumerable<(string VariableName, Func<MaxwellConstitutiveParameters, double, MaxwellConstitutiveParameters> Mutate)> GetVariableVariations()
    {
        yield return (nameof(MaxwellConstitutiveParameters.Stiffness), static (baseline, value) => baseline with { Stiffness = value });
        yield return (nameof(MaxwellConstitutiveParameters.Viscosity), static (baseline, value) => baseline with { Viscosity = value });
    }

    /// <inheritdoc />
    protected override IEnumerable<(string VariableName, Func<MaxwellConstitutiveParameters, int, double, MaxwellConstitutiveParameters> Mutate)> GetArrayVariableVariations() => [];
}
