using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Acceptance tests for <see cref="ModifiedSuperpositionMethodCurveFitterStep"/> validating multi-strain relaxation
/// curve fitting against real experimental ligament data.
/// </summary>
public sealed class ModifiedSuperpositionMethodRelaxationOnlyCurveFitterStepAcceptanceTests : CurveFitterAcceptanceTestBase<ModifiedSuperpositionMethodCurveFitterStep>
{
    /// <inheritdoc/>
    protected override string Prefix => "SchaperyRelaxationOnly";

    /// <inheritdoc/>
    // Pure 2-parameter power-law MSM G(t,eps) = A(eps)*t^B(eps) lacks an equilibrium offset Ge,
    // yielding ~0.86 R^2 on 400-600 s porcine ACL tails (demonstrating its comparative baseline against Schapery).
    protected override double MinimumAcceptableRSquared => 0.80;

    /// <inheritdoc/>
    protected override void AssertPhysicalConstraints(string groupName, IReadOnlyList<CurveSegment> segments, IReadOnlyList<MechanicalModelCurveFitOutput> outputs)
    {
        Assert.True(segments.Count >= 4, $"Group '{groupName}': Expected at least 4 relaxation segments for multi-strain MSM characterization.");
        Assert.Equal(segments.Count + 1, outputs.Count);

        MechanicalModelCurveFitOutput consolidated = outputs[^1];
        ModifiedSuperpositionMethodConstitutiveParameters parameters = Assert.IsType<ModifiedSuperpositionMethodConstitutiveParameters>(consolidated.ConstitutiveParameters);
        Assert.NotNull(parameters.InitialYoungModulus);
        Assert.NotNull(parameters.StressRelaxationRate);

        for (int i = 0; i < segments.Count; i++)
        {
            double strain = segments[i].ExperimentalStrain[0];
            double modulus = parameters.InitialYoungModulus.Calculate(strain);
            double rate = parameters.StressRelaxationRate.Calculate(strain);

            Assert.True(modulus > 0.0, $"Group '{groupName}': MSM InitialYoungModulus at strain {strain} ({modulus}) must be strictly positive.");
            Assert.True(rate < 0.0, $"Group '{groupName}': MSM StressRelaxationRate at strain {strain} ({rate}) must be negative for stress decay.");
        }

        Assert.True(consolidated.GoodnessOfFit.RootMeanSquaredError >= 0.0 && double.IsFinite(consolidated.GoodnessOfFit.RootMeanSquaredError));
        Assert.True(double.IsFinite(consolidated.GoodnessOfFit.Aic));
        Assert.True(double.IsFinite(consolidated.GoodnessOfFit.Bic));
        Assert.True(consolidated.GoodnessOfFit.SampleCount > 0);
    }
}
