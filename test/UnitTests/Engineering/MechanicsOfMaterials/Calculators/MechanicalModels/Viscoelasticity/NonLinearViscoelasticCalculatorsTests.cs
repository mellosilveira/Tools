using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.Schapery;
using Microsoft.Extensions.Logging.Abstractions;

namespace UnitTests.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity;

/// <summary>
/// Unit tests for <see cref="SchaperyModelCalculator"/> and <see cref="ModifiedSuperpositionMethodCalculator"/>.
/// </summary>
public sealed class NonLinearViscoelasticCalculatorsTests
{
    private static SchaperyModelCalculator CreateSchaperyCalculator()
        => new(new SimpsonRuleIntegration(), new Differentiation(), new MechanicalParameterConverter(), new BrentMethod(NullLogger<BrentMethod>.Instance));

    private static ModifiedSuperpositionMethodCalculator CreateMsmCalculator()
        => new(new SimpsonRuleIntegration(), new MechanicalParameterConverter(), new BrentMethod(NullLogger<BrentMethod>.Instance));

    private static MechanicalModelInput<SchaperyConstitutiveParameters> CreateSchaperyInput(
        ViscoelasticEffect effect = ViscoelasticEffect.Relaxation,
        RampTimeConsideration ramp = RampTimeConsideration.Disregard,
        double? rampTime = null) => new()
        {
            MechanicalModelName = nameof(MechanicalModel.Schapery),
            AcceptedStrainRange = new AcceptedRange(-1.0, 1.0),
            ViscoelasticEffect = effect,
            RampTimeConsideration = ramp,
            RampTime = rampTime,
            ConstitutiveParameters = new SchaperyConstitutiveParameters
            {
                Ge = 10.0,
                He = new ConstantFunction(1.0),
                H1 = new ConstantFunction(1.0),
                H2 = new ConstantFunction(1.0),
                TransientRelaxationFunction = new PowerLaw([5.0, -0.2])
            },
            Specimen = new SpecimenParameter(false, false, 0.0, 0.1, 0.0001, Vector3D.Empty),
            Strain = new MechanicalParameter(0.0, new PolynomialFunction([0.0, 0.05])),
            Stress = new MechanicalParameter(1.5),
            TimeStep = 0.0625
        };

    private static MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> CreateMsmInput(
        ViscoelasticEffect effect = ViscoelasticEffect.Relaxation,
        RampTimeConsideration ramp = RampTimeConsideration.Disregard,
        double? rampTime = null) => new()
        {
            MechanicalModelName = nameof(MechanicalModel.ModifiedSuperpositionMethod),
            AcceptedStrainRange = new AcceptedRange(-1.0, 1.0),
            ViscoelasticEffect = effect,
            RampTimeConsideration = ramp,
            RampTime = rampTime,
            ConstitutiveParameters = new ModifiedSuperpositionMethodConstitutiveParameters
            {
                InitialYoungModulus = new PolynomialFunction([50.0, 10.0]),
                StressRelaxationRate = new PolynomialFunction([0.2, 0.05])
            },
            Specimen = new SpecimenParameter(false, false, 0.0, 0.1, 0.0001, Vector3D.Empty),
            Strain = new MechanicalParameter(0.0, new PolynomialFunction([0.0, 0.05])),
            Stress = new MechanicalParameter(5.0),
            TimeStep = 0.0625
        };

    [Fact]
    public void SchaperyModelCalculator_CoversRelaxationRampAndUnimplementedPaths()
    {
        SchaperyModelCalculator calc = CreateSchaperyCalculator();
        MechanicalModelInput<SchaperyConstitutiveParameters> disregardRelax = CreateSchaperyInput(ViscoelasticEffect.Relaxation, RampTimeConsideration.Disregard);

        Assert.Equal(5.0, calc.CalculateTransientRelaxationFunction(disregardRelax, 1.0), 8);
        Assert.Equal(1.5, calc.CalculateReducedTimeFunction(disregardRelax, 1.5));
        Assert.Equal(15.0, calc.CalculateRelaxationFunction(disregardRelax, 1.0), 8);

        Assert.True(calc.CalculateStrain(disregardRelax, 1.0) > 0);
        Assert.True(calc.CalculateDisplacement(disregardRelax, 1.0) > 0);

        Assert.True(calc.CalculateForce(disregardRelax, 1.0) > 0);
        Assert.True(calc.CalculateStress(disregardRelax, 1.0) > 0);

        Assert.Throws<NotSupportedException>(() => CreateSchaperyInput(ViscoelasticEffect.Creep, RampTimeConsideration.Disregard));

        MechanicalModelInput<SchaperyConstitutiveParameters> consider = CreateSchaperyInput(ViscoelasticEffect.Relaxation, RampTimeConsideration.ConsiderWithViscoelasticEffect, rampTime: 0.125);
        Assert.Equal(0.0, calc.CalculateForce(consider, 0.0));
        Assert.Equal(0.0, calc.CalculateStress(consider, 0.0));
        Assert.True(calc.CalculateForce(consider, 0.25) > 0);
        Assert.True(calc.CalculateStress(consider, 0.25) > 0);

        MechanicalModelInput<SchaperyConstitutiveParameters> withoutVe = CreateSchaperyInput(ViscoelasticEffect.Relaxation, RampTimeConsideration.ConsiderWithoutViscoelasticEffect, rampTime: 0.125);
        Assert.Equal(0.0, calc.CalculateForce(withoutVe, 0.0));
        Assert.Equal(0.0, calc.CalculateStress(withoutVe, 0.0));
        Assert.True(calc.CalculateForce(withoutVe, 0.25) > 0);
        Assert.True(calc.CalculateStress(withoutVe, 0.25) > 0);

        MechanicalModelInput<SchaperyConstitutiveParameters> invalidRamp = CreateSchaperyInput(ViscoelasticEffect.Relaxation, (RampTimeConsideration)999);
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.CalculateForce(invalidRamp, 0.25));
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.CalculateStress(invalidRamp, 0.25));
    }

    /// <summary>
    /// Verifies <see cref="SchaperyModelCalculator.CalculateStress"/> returns the exact finite equilibrium stress
    /// for constant strain with a positive power-law exponent when evaluated with closed <see cref="SimpsonRuleIntegration"/>.
    /// </summary>
    [Fact]
    public void SchaperyModelCalculator_ConstantStrainWithPositivePowerLawExponent_ReturnsExactEquilibriumStress()
    {
        SchaperyModelCalculator calc = CreateSchaperyCalculator();
        const double constantStrain = 0.02;
        const double equilibriumModulus = 10.0;
        PolynomialFunction he = new([1.0, 5.0]);

        MechanicalModelInput<SchaperyConstitutiveParameters> input = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Schapery),
            AcceptedStrainRange = new AcceptedRange(-1.0, 1.0),
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = RampTimeConsideration.ConsiderWithViscoelasticEffect,
            RampTime = 1.0,
            ConstitutiveParameters = new SchaperyConstitutiveParameters
            {
                Ge = equilibriumModulus,
                He = he,
                H1 = new ConstantFunction(1.0),
                H2 = new ConstantFunction(1.0),
                TransientRelaxationFunction = new PowerLaw([3.0, 0.15])
            },
            Specimen = new SpecimenParameter(false, false, 0.0, 0.1, 0.0001, Vector3D.Empty),
            Strain = new MechanicalParameter(constantStrain),
            Stress = new MechanicalParameter(0.0),
            TimeStep = 0.0625
        };

        double expectedStress = he.Calculate(constantStrain) * equilibriumModulus * constantStrain;
        double stressAtZero = calc.CalculateStress(input, 0.0);
        double stressAtFive = calc.CalculateStress(input, 5.0);

        Assert.True(double.IsFinite(stressAtZero));
        Assert.Equal(expectedStress, stressAtZero, 10);
        Assert.True(double.IsFinite(stressAtFive));
        Assert.Equal(expectedStress, stressAtFive, 10);
    }

    /// <summary>
    /// Verifies <see cref="SchaperyModelCalculator.CalculateStress"/> returns the non-zero pre-strain equilibrium stress
    /// at <c>t = 0.0</c> under <see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/>.
    /// </summary>
    [Fact]
    public void SchaperyModelCalculator_ConsiderWithViscoelasticEffectAndPreStrainAtZeroTime_ReturnsPreStrainEquilibriumStress()
    {
        SchaperyModelCalculator calc = CreateSchaperyCalculator();
        const double preStrain = 0.02;
        const double equilibriumModulus = 10.0;
        PolynomialFunction he = new([1.0, 5.0]);

        MechanicalModelInput<SchaperyConstitutiveParameters> input = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Schapery),
            AcceptedStrainRange = new AcceptedRange(-1.0, 1.0),
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = RampTimeConsideration.ConsiderWithViscoelasticEffect,
            RampTime = 0.5,
            ConstitutiveParameters = new SchaperyConstitutiveParameters
            {
                Ge = equilibriumModulus,
                He = he,
                H1 = new ConstantFunction(1.0),
                H2 = new ConstantFunction(1.0),
                TransientRelaxationFunction = new PowerLaw([3.0, 0.15])
            },
            Specimen = new SpecimenParameter(false, false, 0.0, 0.1, 0.0001, Vector3D.Empty),
            Strain = new MechanicalParameter(preStrain, new PolynomialFunction([0.0, 0.05])),
            Stress = new MechanicalParameter(0.0),
            TimeStep = 0.0625
        };

        double expectedStress = he.Calculate(preStrain) * equilibriumModulus * preStrain;
        double stressAtZero = calc.CalculateStress(input, 0.0);

        Assert.True(double.IsFinite(stressAtZero));
        Assert.True(stressAtZero > 0.0);
        Assert.Equal(expectedStress, stressAtZero, 10);
    }

    [Fact]
    public void ModifiedSuperpositionMethodCalculator_CoversRelaxationRampAndUnimplementedPaths()
    {
        ModifiedSuperpositionMethodCalculator calc = CreateMsmCalculator();
        MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> disregardRelax = CreateMsmInput(ViscoelasticEffect.Relaxation, RampTimeConsideration.Disregard);

        Assert.Equal(51.0, calc.CalculateInitialYoungModulus(disregardRelax, 0.1), 8);
        Assert.Equal(0.205, calc.CalculateStressRelaxationRate(disregardRelax, 0.1), 8);
        Assert.True(calc.CalculateStrain(disregardRelax, 1.0) > 0);
        Assert.True(calc.CalculateDisplacement(disregardRelax, 1.0) > 0);

        Assert.True(calc.CalculateRelaxationFunction(disregardRelax, 1.0) > 0);
        Assert.True(calc.CalculateForce(disregardRelax, 1.0) > 0);
        Assert.True(calc.CalculateStress(disregardRelax, 1.0) > 0);

        Assert.Throws<NotSupportedException>(() => CreateMsmInput(ViscoelasticEffect.Creep, RampTimeConsideration.Disregard));

        MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> consider = CreateMsmInput(ViscoelasticEffect.Relaxation, RampTimeConsideration.ConsiderWithViscoelasticEffect, rampTime: 0.125);
        Assert.Equal(0.0, calc.CalculateForce(consider, 0.0));
        Assert.Equal(0.0, calc.CalculateStress(consider, 0.0));
        Assert.True(calc.CalculateForce(consider, 0.25) > 0);
        Assert.True(calc.CalculateStress(consider, 0.25) > 0);

        MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> withoutVe = CreateMsmInput(ViscoelasticEffect.Relaxation, RampTimeConsideration.ConsiderWithoutViscoelasticEffect, rampTime: 0.125);
        Assert.Equal(0.0, calc.CalculateForce(withoutVe, 0.0));
        Assert.Equal(0.0, calc.CalculateStress(withoutVe, 0.0));
        Assert.True(calc.CalculateForce(withoutVe, 0.25) > 0);
        Assert.True(calc.CalculateStress(withoutVe, 0.25) > 0);

        MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> invalidRamp = CreateMsmInput(ViscoelasticEffect.Relaxation, (RampTimeConsideration)999);
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.CalculateForce(invalidRamp, 0.25));
        Assert.Throws<ArgumentOutOfRangeException>(() => calc.CalculateStress(invalidRamp, 0.25));
    }
}
