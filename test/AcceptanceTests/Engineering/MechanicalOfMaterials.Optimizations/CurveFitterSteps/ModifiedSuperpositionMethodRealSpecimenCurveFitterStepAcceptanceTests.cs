using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Real-specimen acceptance tests for the Modified Superposition Method curve fitter step, which consolidates the
/// strain-dependent modulus and relaxation-rate functions across every strain level of the specimen.
/// </summary>
public sealed class ModifiedSuperpositionMethodRealSpecimenCurveFitterStepAcceptanceTests : RealSpecimenCurveFitterStepAcceptanceTestsBase
{
    /// <inheritdoc/>
    protected override string MechanicalModelName => nameof(MechanicalModel.ModifiedSuperpositionMethod);

    /// <inheritdoc/>
    protected override bool ConsolidatesAllCycles => true;

    /// <inheritdoc/>
    protected override void AssertConstitutiveParameters(IReadOnlyList<MechanicalModelCurveFitOutput> outputs)
    {
        foreach (MechanicalModelCurveFitOutput output in outputs)
        {
            ModifiedSuperpositionMethodConstitutiveParameters parameters = Assert.IsType<ModifiedSuperpositionMethodConstitutiveParameters>(output.ConstitutiveParameters);
            Assert.NotNull(parameters.InitialYoungModulus);
            Assert.NotNull(parameters.StressRelaxationRate);
        }
    }
}
