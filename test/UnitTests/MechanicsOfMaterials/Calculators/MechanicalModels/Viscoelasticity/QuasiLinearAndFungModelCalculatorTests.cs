using MelloSilveiraTools.Mathematics.Expressions;
using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.Fung;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.SimplifiedFung;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using Microsoft.Extensions.Logging.Abstractions;

namespace UnitTests.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity;

/// <summary>
/// Unit tests for <see cref="FungModelCalculator"/>, <see cref="SimplifiedFungModelCalculator"/>,
/// and base <c>QuasiLinearModelCalculator</c>.
/// </summary>
public sealed class QuasiLinearAndFungModelCalculatorTests
{
    private static FungModelCalculator CreateFungCalculator()
        => new(new SimpsonRuleIntegration(), new Differentiation(), new MechanicalParameterConverter(), new BrentMethod(NullLogger<BrentMethod>.Instance));

    private static SimplifiedFungModelCalculator CreateSimplifiedFungCalculator()
        => new(new SimpsonRuleIntegration(), new Differentiation(), new MechanicalParameterConverter(), new BrentMethod(NullLogger<BrentMethod>.Instance));

    private static MechanicalModelInput<FungConstitutiveParameters> CreateFungInput(
        ViscoelasticEffect effect = ViscoelasticEffect.Relaxation,
        RampTimeConsideration ramp = RampTimeConsideration.Disregard,
        double? rampTime = null) => new()
        {
            MechanicalModelName = nameof(MechanicalModel.Fung),
            AcceptedStrainRange = new AcceptedRange(-1.0, 1.0),
            ViscoelasticEffect = effect,
            RampTimeConsideration = ramp,
            RampTime = rampTime,
            ConstitutiveParameters = new FungConstitutiveParameters(2.0, 5.0, new ReducedRelaxationFunction(0.4, 0.1, 10.0)),
            Specimen = new SpecimenParameter(false, false, 0.0, 0.1, 0.0001, Vector3D.Empty),
            Strain = new MechanicalParameter(0.05, new PolynomialFunction([0.0, 0.05])),
            Stress = new MechanicalParameter(1.0, new PolynomialFunction([0.0, 0.2])),
            TimeStep = 0.05
        };

    private static MechanicalModelInput<SimplifiedFungConstitutiveParameters> CreateSimplifiedFungInput(
        RampTimeConsideration ramp = RampTimeConsideration.ConsiderWithViscoelasticEffect) => new()
        {
            MechanicalModelName = nameof(MechanicalModel.SimplifiedFung),
            AcceptedStrainRange = new AcceptedRange(-1.0, 1.0),
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = ramp,
            ConstitutiveParameters = new SimplifiedFungConstitutiveParameters(2.0, 5.0, new PronySeries(0.5, [0.5, -1.0])),
            Specimen = new SpecimenParameter(false, false, 0.0, 0.1, 0.0001, Vector3D.Empty),
            Strain = new MechanicalParameter(0.0, new PolynomialFunction([0.0, 0.05])),
            Stress = new MechanicalParameter(1.0, new PolynomialFunction([0.0, 0.2])),
            TimeStep = 0.05
        };

    [Fact]
    public void FungModelCalculator_DisregardConsiderAndUnimplementedBranches_WorkAsExpected()
    {
        FungModelCalculator calc = CreateFungCalculator();
        MechanicalModelInput<FungConstitutiveParameters> disregardRelax = CreateFungInput(ViscoelasticEffect.Relaxation, RampTimeConsideration.Disregard);

        Assert.Equal(1.0, calc.CalculateReducedRelaxationFunction(disregardRelax, 0.0), 10);
        double gt = calc.CalculateReducedRelaxationFunction(disregardRelax, 1.0);
        Assert.True(gt > 0 && gt < 1.0);
        Assert.True(calc.CalculateRelaxationFunction(disregardRelax, 1.0) > 0);

        Assert.True(calc.CalculateForce(disregardRelax, 1.0) > 0);
        MechanicalParameterConverter converter = new();
        double calculatedStrain = calc.CalculateStrain(disregardRelax, 1.0);
        double expectedDisplacement = converter.CalculateDisplacementFromStrain(disregardRelax.Specimen!, calculatedStrain);
        Assert.Equal(expectedDisplacement, calc.CalculateDisplacement(disregardRelax, 1.0), 10);

        double expectedElasticResponse = 2.0 * (Math.Exp(5.0 * disregardRelax.Strain!.CalculateValue(1.0)) - 1.0);
        Assert.Equal(expectedElasticResponse, calc.CalculateElasticResponse(disregardRelax, 1.0), 10);
        Assert.Equal(converter.CalculateForceFromStress(disregardRelax.Specimen!, expectedElasticResponse), calc.CalculateElasticForceResponse(disregardRelax, 1.0), 10);
        Assert.True(calc.CalculateStress(disregardRelax, 1.0) > 0);
        Assert.True(calc.CalculateStrain(disregardRelax, 1.0) > 0);
        Assert.True(calc.CalculateStressByReducedRelaxationFunctionDerivative(disregardRelax, 1.0) > 0);
        Assert.True(calc.CalculateStressByConvolutionDerivative(disregardRelax, 1.0) > 0);

        // Assigning ViscoelasticEffect.Creep throws NotSupportedException on MechanicalModelInput
        Assert.Throws<NotSupportedException>(() => CreateFungInput(ViscoelasticEffect.Creep, RampTimeConsideration.Disregard));

        // ConsiderWithoutViscoelasticEffect (initial step strain jump at t = 0 + ramp evolution)
        MechanicalModelInput<FungConstitutiveParameters> withoutVe = CreateFungInput(ViscoelasticEffect.Relaxation, RampTimeConsideration.ConsiderWithoutViscoelasticEffect, rampTime: 0.3);
        double expectedInitialJumpStress = 2.0 * (Math.Exp(5.0 * 0.05) - 1.0);
        Assert.Equal(expectedInitialJumpStress, calc.CalculateStress(withoutVe, 0.0), 10);
        MechanicalModelInput<FungConstitutiveParameters> zeroOriginInput = withoutVe with
        {
            Strain = new MechanicalParameter(0.0, new PolynomialFunction([0.0, 0.05]))
        };
        Assert.Equal(0.0, calc.CalculateStress(zeroOriginInput, 0.0));
        Assert.True(calc.CalculateStress(withoutVe, 0.2) > 0);
        Assert.True(calc.CalculateStress(withoutVe, 0.6) > 0);
        Assert.True(calc.CalculateForce(withoutVe, 0.3) > 0);
        Assert.True(calc.CalculateStrain(withoutVe, 0.3) > 0);
        Assert.True(calc.CalculateDisplacement(withoutVe, 0.3) > 0);
        Assert.True(calc.CalculateStressByReducedRelaxationFunctionDerivative(withoutVe, 0.6) > 0);
        Assert.True(calc.CalculateStressByConvolutionDerivative(withoutVe, 0.6) > 0);

        // ConsiderWithViscoelasticEffect
        MechanicalModelInput<FungConstitutiveParameters> withVe = CreateFungInput(ViscoelasticEffect.Relaxation, RampTimeConsideration.ConsiderWithViscoelasticEffect, rampTime: 0.3);
        Assert.True(calc.CalculateForce(withVe, 0.3) > 0);
        Assert.True(calc.CalculateDisplacement(withVe, 0.3) > 0);
        Assert.True(calc.CalculateStress(withVe, 0.3) > 0);
        Assert.True(calc.CalculateStrain(withVe, 0.3) > 0);
        Assert.True(calc.CalculateStressByReducedRelaxationFunctionDerivative(withVe, 0.3) > 0);
        Assert.True(calc.CalculateStressByConvolutionDerivative(withVe, 0.3) > 0);
        Assert.True(calc.CalculateElasticForceResponse(withVe, 0.3) > 0);
        Assert.True(calc.CalculateElasticResponse(withVe, 0.3) > 0);

        // Strain-only Disregard evaluation when Stress uses default zero value
        MechanicalModelInput<FungConstitutiveParameters> strainOnlyDisregard = disregardRelax with { Stress = new MechanicalParameter(0.0) };
        Assert.True(calc.CalculateElasticForceResponse(strainOnlyDisregard, 1.0) > 0);
        Assert.True(calc.CalculateElasticResponse(strainOnlyDisregard, 1.0) > 0);
        Assert.True(calc.CalculateForce(strainOnlyDisregard, 1.0) > 0);
        Assert.True(calc.CalculateStress(strainOnlyDisregard, 1.0) > 0);

        // Undefined ViscoelasticEffect is rejected on MechanicalModelInput; invalid RampTimeConsideration fails explicitly
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateFungInput((ViscoelasticEffect)999, RampTimeConsideration.Disregard));

        MechanicalModelInput<FungConstitutiveParameters> invalidRamp = CreateFungInput(ViscoelasticEffect.Relaxation, (RampTimeConsideration)999);
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.CalculateForce(invalidRamp, 0.3));
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.CalculateStress(invalidRamp, 0.3));
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.CalculateStressByReducedRelaxationFunctionDerivative(invalidRamp, 0.3));
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.CalculateStressByConvolutionDerivative(invalidRamp, 0.3));
    }

    [Fact]
    public void SimplifiedFungModelCalculator_EvaluatesPronyReducedRelaxationAtZeroAndPositiveTime()
    {
        SimplifiedFungModelCalculator calc = CreateSimplifiedFungCalculator();
        MechanicalModelInput<SimplifiedFungConstitutiveParameters> input = CreateSimplifiedFungInput();

        Assert.Equal(1.0, calc.CalculateReducedRelaxationFunction(input, 0.0), 10);
        Assert.True(calc.CalculateReducedRelaxationFunction(input, 1.0) < 1.0);
        Assert.True(calc.CalculateStressByReducedRelaxationFunctionDerivative(input, 0.2) > 0);
    }
}
