using MelloSilveiraTools.Mathematics.Expressions;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Real-specimen acceptance tests for the Simplified Fung curve fitter step.
/// </summary>
public sealed class SimplifiedFungRealSpecimenCurveFitterStepAcceptanceTests : RealSpecimenCurveFitterStepAcceptanceTestsBase
{
    /// <inheritdoc/>
    protected override string MechanicalModelName => nameof(MechanicalModel.SimplifiedFung);

    /// <inheritdoc/>
    protected override int? ExpectedOutputCount(IReadOnlyList<SegmentType> targetSegments, int cycles) => 2 * cycles;

    /// <inheritdoc/>
    protected override void AssertConstitutiveParameters(IReadOnlyList<MechanicalModelCurveFitOutput> outputs)
    {
        foreach (MechanicalModelCurveFitOutput output in outputs)
        {
            SimplifiedFungConstitutiveParameters parameters = Assert.IsType<SimplifiedFungConstitutiveParameters>(output.ConstitutiveParameters);
            Assert.True(parameters.ElasticStressConstant > 0.0, "SimplifiedFung ElasticStressConstant must be positive.");
            Assert.True(parameters.ElasticPowerConstant > 0.0, "SimplifiedFung ElasticPowerConstant must be positive.");

            PronySeries relaxation = Assert.IsType<PronySeries>(parameters.ReducedRelaxationFunction);
            Assert.InRange(relaxation.IndependentParameter, 0.0, 1.0);
            Assert.Equal(6, relaxation.IteratorCoefficients.Length);
            for (int i = 0; i < relaxation.IteratorCoefficients.Length; i += 2)
            {
                Assert.InRange(relaxation.IteratorCoefficients[i], 0.0, 1.0);
                Assert.True(relaxation.IteratorCoefficients[i + 1] < 0.0, "SimplifiedFung Prony exponents must be negative.");
            }
        }
    }
}
