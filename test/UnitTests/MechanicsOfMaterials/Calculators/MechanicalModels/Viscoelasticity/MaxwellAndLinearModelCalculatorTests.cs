using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using Microsoft.Extensions.Logging.Abstractions;

namespace UnitTests.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity;

/// <summary>
/// Unit tests for <see cref="MaxwellModelCalculator"/> and base <c>LinearModelCalculator</c>.
/// </summary>
public sealed class MaxwellAndLinearModelCalculatorTests
{
    private static MaxwellModelCalculator CreateCalculator()
        => new(new SimpsonRuleIntegration(), new MechanicalParameterConverter(), new BrentMethod(NullLogger<BrentMethod>.Instance));

    private static MechanicalModelInput<MaxwellConstitutiveParameters> CreateInput(
        ViscoelasticEffect effect = ViscoelasticEffect.Relaxation,
        RampTimeConsideration ramp = RampTimeConsideration.Disregard) => new()
        {
            MechanicalModelName = nameof(MechanicalModel.Maxwell),
            AcceptedStrainRange = new AcceptedRange(-1.0, 1.0),
            ViscoelasticEffect = effect,
            RampTimeConsideration = ramp,
            ConstitutiveParameters = new MaxwellConstitutiveParameters { Stiffness = 100.0, Viscosity = 200.0 },
            Specimen = new SpecimenParameter(false, false, 0.0, 0.1, 0.0001, Vector3D.Empty),
            Strain = new MechanicalParameter(0.1, new PolynomialFunction([0.0, 0.05])),
            Stress = new MechanicalParameter(1.0, new PolynomialFunction([0.0, 1.0])),
            TimeStep = 0.05
        };

    [Fact]
    public void KernelFunctions_ComputeRelaxationTimeAndRelaxationFunction()
    {
        MaxwellModelCalculator calc = CreateCalculator();
        MechanicalModelInput<MaxwellConstitutiveParameters> input = CreateInput();

        // tau = eta / mu = 200 / 100 = 2
        Assert.Equal(2.0, calc.CalculateRelaxationTime(input), 10);
        Assert.Equal(100.0 * Math.Exp(-1.0 / 2.0), calc.CalculateRelaxationFunction(input, 1.0), 10);
    }

    [Fact]
    public void ForceDisplacementStressStrain_DisregardAndConsiderRamp_CoverAllSupportedBranches()
    {
        MaxwellModelCalculator calc = CreateCalculator();

        // Disregard + Relaxation
        MechanicalModelInput<MaxwellConstitutiveParameters> disregardRelax = CreateInput(ViscoelasticEffect.Relaxation, RampTimeConsideration.Disregard);
        Assert.True(calc.CalculateForce(disregardRelax, 1.0) > 0);
        Assert.True(calc.CalculateDisplacement(disregardRelax, 1.0) > 0);
        Assert.True(calc.CalculateStress(disregardRelax, 1.0) > 0);
        Assert.True(calc.CalculateStrain(disregardRelax, 1.0) > 0);

        // Assigning ViscoelasticEffect.Creep throws NotSupportedException on MechanicalModelInput
        Assert.Throws<NotSupportedException>(() => CreateInput(ViscoelasticEffect.Creep, RampTimeConsideration.Disregard));

        // ConsiderWithViscoelasticEffect (uses root-finding with parameterized ramp history for inverse strain/displacement)
        MechanicalModelInput<MaxwellConstitutiveParameters> consider = CreateInput(ViscoelasticEffect.Relaxation, RampTimeConsideration.ConsiderWithViscoelasticEffect);
        Assert.Equal(0.0, calc.CalculateForce(consider, 0.0));
        Assert.True(calc.CalculateForce(consider, 0.5) > 0);
        Assert.True(calc.CalculateStress(consider, 0.5) > 0);
        Assert.True(calc.CalculateStrain(consider, 0.5) > 0);
        Assert.True(calc.CalculateDisplacement(consider, 0.5) > 0);

        // ConsiderWithoutViscoelasticEffect and invalid RampTimeConsideration fail explicitly instead of silently returning 0.0
        MechanicalModelInput<MaxwellConstitutiveParameters> withoutVe = CreateInput(ViscoelasticEffect.Relaxation, RampTimeConsideration.ConsiderWithoutViscoelasticEffect);
        Assert.Throws<NotImplementedException>(() => calc.CalculateForce(withoutVe, 0.5));
        Assert.Throws<NotImplementedException>(() => calc.CalculateDisplacement(withoutVe, 0.5));
        Assert.Throws<NotImplementedException>(() => calc.CalculateStress(withoutVe, 0.5));
        Assert.Throws<NotImplementedException>(() => calc.CalculateStrain(withoutVe, 0.5));

        MechanicalModelInput<MaxwellConstitutiveParameters> invalidRamp = CreateInput(ViscoelasticEffect.Relaxation, (RampTimeConsideration)999);
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.CalculateForce(invalidRamp, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.CalculateDisplacement(invalidRamp, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.CalculateStress(invalidRamp, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.CalculateStrain(invalidRamp, 0.5));
    }
}
