using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Elasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Elasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using Microsoft.Extensions.Logging.Abstractions;

namespace UnitTests.MechanicsOfMaterials.Calculators.MechanicalModels;

/// <summary>
/// Unit tests for <see cref="ElasticModelCalculator"/> covering stiffness, force, displacement, stress, and strain calculations.
/// </summary>
public sealed class ElasticModelCalculatorTests
{
    private static ElasticModelCalculator CreateCalculator()
        => new(new MechanicalParameterConverter(), new BrentMethod(NullLogger<BrentMethod>.Instance));

    private static MechanicalModelInput<ElasticConstitutiveParameters> CreateInput() => new()
    {
        MechanicalModelName = nameof(MechanicalModel.Elastic),
        AcceptedStrainRange = new AcceptedRange(-1.0, 1.0),
        RampTimeConsideration = RampTimeConsideration.Disregard,
        ConstitutiveParameters = new ElasticConstitutiveParameters { YoungModulus = 200.0 },
        Specimen = new SpecimenParameter(false, false, 0.0, 0.1, 0.0002, Vector3D.Empty),
        Strain = new MechanicalParameter(0.0, new PolynomialFunction([0.0, 0.1])),
        Stress = new MechanicalParameter(0.0, new PolynomialFunction([0.0, 20.0])),
        TimeStep = 0.01
    };

    [Fact]
    public void SmallDisplacementElasticCalculations_ReturnExactLinearElasticResponses()
    {
        ElasticModelCalculator calc = CreateCalculator();
        MechanicalModelInput<ElasticConstitutiveParameters> input = CreateInput();

        // K = A * (E * 1e6) / L = 0.0002 * 200e6 / 0.1 = 400_000 N/m
        double expectedStiffness = 400_000.0;
        double time = 1.0;

        Assert.Equal(expectedStiffness, calc.CalculateStiffness(input, time), 6);
        Assert.Equal(0.01 * expectedStiffness, calc.CalculateForce(input, time), 6);
        Assert.Equal(4000.0 / expectedStiffness, calc.CalculateDisplacement(input, time), 6);

        Assert.Equal(20.0, calc.CalculateStress(input, time), 6);
        Assert.Equal(0.1, calc.CalculateStrain(input, time), 6);
    }

    [Fact]
    public void LargeDisplacementElasticCalculations_AvoidRecursionAndMatchLogarithmicKinematics()
    {
        ElasticModelCalculator calc = CreateCalculator();
        MechanicalModelInput<ElasticConstitutiveParameters> baseInput = CreateInput();
        SpecimenParameter largeSpecimen = new(true, false, 0.0, 0.1, 0.0002, Vector3D.Empty);
        double displacement = 0.01;
        double expectedStrain = Math.Log(1.0 + displacement / largeSpecimen.InitialLength);
        MechanicalModelInput<ElasticConstitutiveParameters> input = baseInput with
        {
            Specimen = largeSpecimen,
            Strain = new MechanicalParameter(0.0, new PolynomialFunction([0.0, expectedStrain]))
        };

        double time = 1.0;
        double expectedForce = largeSpecimen.Area * (200.0 * 1e6) * expectedStrain;
        double expectedSecantStiffness = expectedForce / displacement;

        double actualForce = calc.CalculateForce(input, time);
        Assert.Equal(expectedForce, actualForce, 6);

        double actualStress = actualForce / largeSpecimen.Area * 1e-6;
        MechanicalModelInput<ElasticConstitutiveParameters> recoveryInput = input with { Stress = new MechanicalParameter(actualStress) };
        double recoveredDisplacement = calc.CalculateDisplacement(recoveryInput, time);
        Assert.Equal(displacement, recoveredDisplacement, 10);

        Assert.Equal(expectedSecantStiffness, calc.CalculateStiffness(input, time), 6);

        double givenForce = 4000.0;
        double expectedDispFromForce = largeSpecimen.InitialLength * (Math.Exp(givenForce / (largeSpecimen.Area * 200.0 * 1e6)) - 1.0);
        Assert.Equal(expectedDispFromForce, calc.CalculateDisplacement(input, time), 10);

        // At u = 0 (t = 0), secant stiffness falls back smoothly to the initial tangent stiffness.
        double expectedInitialTangentStiffness = largeSpecimen.Area * 200.0 * 1e6 / largeSpecimen.InitialLength;
        Assert.Equal(expectedInitialTangentStiffness, calc.CalculateStiffness(input, 0.0), 6);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreloadedElasticCalculations_MaintainContinuityAtPreloadEquilibriumAndInvertCleanly(bool largeDisplacement)
    {
        ElasticModelCalculator calc = CreateCalculator();
        MechanicalParameterConverter converter = new();
        SpecimenParameter preloadedSpecimen = new(largeDisplacement, false, preLoadStrain: 0.1, preLoadLength: 0.11, area: 0.0002, initialAngle: Vector3D.Empty);

        // Strain trajectory starts at 0 (u = 0 relative to Lp at t = 0) and reaches u = 0.01 m at t = 1.0
        double strainAtOneSecond = converter.CalculateStrainFromDisplacement(preloadedSpecimen, 0.01);
        MechanicalModelInput<ElasticConstitutiveParameters> input = CreateInput() with
        {
            Specimen = preloadedSpecimen,
            Strain = new MechanicalParameter(0.0, new PolynomialFunction([0.0, strainAtOneSecond]))
        };

        // At t = 0 (u = 0 relative to Lp), strain is 0 -> Force is 0, Displacement(Stress=0) = 0, and Stiffness = A * E / L_p
        double expectedTangentStiffness = preloadedSpecimen.Area * 200.0 * 1e6 / preloadedSpecimen.PreLoadLength;
        Assert.Equal(0.0, calc.CalculateForce(input, 0.0), 10);
        MechanicalModelInput<ElasticConstitutiveParameters> zeroStressInput = input with { Stress = new MechanicalParameter(0.0) };
        Assert.Equal(0.0, calc.CalculateDisplacement(zeroStressInput, 0.0), 10);
        Assert.Equal(expectedTangentStiffness, calc.CalculateStiffness(input, 0.0), 6);

        // Near u = 0 (t = 1e-4), secant stiffness approaches tangent stiffness continuously
        Assert.InRange(calc.CalculateStiffness(input, 1e-4), expectedTangentStiffness * 0.9, expectedTangentStiffness * 1.1);

        // At t = 1.0, Stress <-> Displacement round-trips cleanly
        double stressAtOneSecond = calc.CalculateStress(input, 1.0);
        double expectedDispAtOneSecond = 0.01;
        MechanicalModelInput<ElasticConstitutiveParameters> invertedStressInput = input with { Stress = new MechanicalParameter(stressAtOneSecond) };
        Assert.Equal(expectedDispAtOneSecond, calc.CalculateDisplacement(invertedStressInput, 1.0), 10);
    }
}
