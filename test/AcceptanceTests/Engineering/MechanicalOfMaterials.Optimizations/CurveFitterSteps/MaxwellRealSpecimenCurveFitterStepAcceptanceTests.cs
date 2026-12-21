using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Real-specimen acceptance tests for the Maxwell curve fitter step.
/// </summary>
public sealed class MaxwellRealSpecimenCurveFitterStepAcceptanceTests : RealSpecimenCurveFitterStepAcceptanceTestsBase
{
    /// <inheritdoc/>
    protected override string MechanicalModelName => nameof(MechanicalModel.Maxwell);

    /// <inheritdoc/>
    /// <remarks>
    /// A single-element 2-parameter Maxwell fluid (<c>G(t) = μ·e^(-t/τ)</c>) has a single exponential decay mode
    /// whose physical global optimum across a 400 s multi-decade porcine ACL relaxation curve is <c>R² ≈ 0.775</c>.
    /// </remarks>
    protected override double MinimumAcceptableRSquared => 0.75;

    /// <inheritdoc/>
    protected override void AssertConstitutiveParameters(IReadOnlyList<MechanicalModelCurveFitOutput> outputs)
    {
        foreach (MechanicalModelCurveFitOutput output in outputs)
        {
            MaxwellConstitutiveParameters parameters = Assert.IsType<MaxwellConstitutiveParameters>(output.ConstitutiveParameters);
            Assert.True(parameters.Stiffness > 0.0, "Maxwell Stiffness must be positive.");
            Assert.True(parameters.Viscosity > 0.0, "Maxwell Viscosity must be positive.");
        }
    }
}
