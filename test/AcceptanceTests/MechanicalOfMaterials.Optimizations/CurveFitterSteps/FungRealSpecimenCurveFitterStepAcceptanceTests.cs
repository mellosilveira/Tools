using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Real-specimen acceptance tests for the Fung curve fitter step.
/// </summary>
public sealed class FungRealSpecimenCurveFitterStepAcceptanceTests : RealSpecimenCurveFitterStepAcceptanceTestsBase
{
    /// <inheritdoc/>
    protected override string MechanicalModelName => nameof(MechanicalModel.Fung);

    /// <inheritdoc/>
    protected override int? ExpectedOutputCount(IReadOnlyList<SegmentType> targetSegments, int cycles) => 3 * cycles;

    /// <inheritdoc/>
    protected override void AssertConstitutiveParameters(IReadOnlyList<MechanicalModelCurveFitOutput> outputs)
    {
        foreach (MechanicalModelCurveFitOutput output in outputs)
        {
            FungConstitutiveParameters parameters = Assert.IsType<FungConstitutiveParameters>(output.ConstitutiveParameters);
            Assert.True(parameters.ElasticStressConstant > 0.0, "Fung ElasticStressConstant must be positive.");
            Assert.True(parameters.ElasticPowerConstant > 0.0, "Fung ElasticPowerConstant must be positive.");

            ReducedRelaxationFunction relaxation = Assert.IsType<ReducedRelaxationFunction>(parameters.ReducedRelaxationFunction);
            Assert.True(relaxation.RelaxationStiffness > 0.0, "Fung RelaxationStiffness must be positive.");
            Assert.True(relaxation.FastRelaxationTime > 0.0, "Fung FastRelaxationTime must be positive.");
            Assert.True(relaxation.SlowRelaxationTime > relaxation.FastRelaxationTime, "Fung SlowRelaxationTime must exceed FastRelaxationTime.");
        }
    }
}
