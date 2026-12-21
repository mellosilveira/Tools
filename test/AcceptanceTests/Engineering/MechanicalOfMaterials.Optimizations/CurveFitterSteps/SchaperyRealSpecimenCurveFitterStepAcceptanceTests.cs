using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Real-specimen acceptance tests for the Schapery curve fitter step, which consolidates the strain-dependent
/// Helmholtz functions across every strain level of the specimen.
/// </summary>
public sealed class SchaperyRealSpecimenCurveFitterStepAcceptanceTests : RealSpecimenCurveFitterStepAcceptanceTestsBase
{
    /// <inheritdoc/>
    protected override string MechanicalModelName => nameof(MechanicalModel.Schapery);

    /// <inheritdoc/>
    protected override bool ConsolidatesAllCycles => true;

    /// <inheritdoc/>
    protected override void AssertConstitutiveParameters(IReadOnlyList<MechanicalModelCurveFitOutput> outputs)
    {
        foreach (MechanicalModelCurveFitOutput output in outputs)
        {
            SchaperyConstitutiveParameters parameters = Assert.IsType<SchaperyConstitutiveParameters>(output.ConstitutiveParameters);
            Assert.True(parameters.Ge > 0.0, "Schapery Ge must be positive.");
            Assert.NotNull(parameters.TransientRelaxationFunction);
            Assert.NotNull(parameters.He);
            Assert.NotNull(parameters.H1);
            Assert.NotNull(parameters.H2);
        }
    }
}
