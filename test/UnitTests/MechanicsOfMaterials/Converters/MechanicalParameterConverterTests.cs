using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using System.Text.Json;

namespace UnitTests.MechanicsOfMaterials.Converters;

/// <summary>
/// Unit tests for <see cref="MechanicalParameterConverter"/> and <see cref="SpecimenParameter"/>
/// covering unloaded and preloaded small/large displacements, analytical derivatives, JSON round-trip, and domain guards.
/// </summary>
public sealed class MechanicalParameterConverterTests
{
    private static SpecimenParameter CreateSpecimen(bool largeDisplacement, double preLoadStrain = 0.1) => new(
        considerLargeDisplacement: largeDisplacement,
        considerAngleVariation: false,
        preLoadStrain: preLoadStrain,
        preLoadLength: preLoadStrain == 0.0 ? 0.1 : 0.11,
        area: 0.0001,
        initialAngle: Vector3D.Empty);

    [Fact]
    public void Conversions_SmallAndLargeDisplacements_CalculateExpectedValuesAndInvertExactly()
    {
        MechanicalParameterConverter converter = new();
        SpecimenParameter unloadedSmall = CreateSpecimen(false, preLoadStrain: 0.0);
        SpecimenParameter unloadedLarge = CreateSpecimen(true, preLoadStrain: 0.0);
        SpecimenParameter small = CreateSpecimen(false, preLoadStrain: 0.1);
        SpecimenParameter large = CreateSpecimen(true, preLoadStrain: 0.1);

        // Unloaded base (preLoadStrain = 0): InitialLength = 0.1
        Assert.Equal(0.02, converter.CalculateDisplacementFromStrain(unloadedSmall, 0.2), 10);
        Assert.Equal(0.1 * (Math.Exp(0.2) - 1.0), converter.CalculateDisplacementFromStrain(unloadedLarge, 0.2), 10);

        Assert.Equal(0.05, converter.CalculateDisplacementDerivativeFromStrain(unloadedSmall, 0.2, 0.5), 10);
        Assert.Equal(0.1 * Math.Exp(0.2) * 0.5, converter.CalculateDisplacementDerivativeFromStrain(unloadedLarge, 0.2, 0.5), 10);

        Assert.Equal(0.2, converter.CalculateStrainFromDisplacement(unloadedSmall, 0.02), 10);
        double largeUnloadedDisp = converter.CalculateDisplacementFromStrain(unloadedLarge, 0.2);
        Assert.Equal(0.2, converter.CalculateStrainFromDisplacement(unloadedLarge, largeUnloadedDisp), 10);

        Assert.Equal(5.0, converter.CalculateStrainDerivativeFromDisplacement(unloadedSmall, 0.02, 0.5), 10);
        double largeUnloadedDispRate = converter.CalculateDisplacementDerivativeFromStrain(unloadedLarge, 0.2, 0.5);
        Assert.Equal(0.5, converter.CalculateStrainDerivativeFromDisplacement(unloadedLarge, largeUnloadedDisp, largeUnloadedDispRate), 10);

        // Preloaded base (strain and displacement relative to Lp = 0.11); unified methods cover both unloaded and preloaded
        Assert.Equal(0.1, small.InitialLength, 10);
        Assert.Equal(0.11 / Math.Exp(0.1), large.InitialLength, 10);

        const double targetStrain = 0.2;
        const double targetStrainRate = 0.5;

        double smallPreloadedDisp = converter.CalculateDisplacementFromStrain(small, targetStrain);
        Assert.Equal(small.PreLoadLength * targetStrain, smallPreloadedDisp, 10);
        Assert.Equal(0.0, converter.CalculateDisplacementFromStrain(small, 0.0), 10);
        Assert.Equal(targetStrain, converter.CalculateStrainFromDisplacement(small, smallPreloadedDisp), 10);

        double smallPreloadedDispRate = converter.CalculateDisplacementDerivativeFromStrain(small, targetStrain, targetStrainRate);
        Assert.Equal(small.PreLoadLength * targetStrainRate, smallPreloadedDispRate, 10);
        Assert.Equal(targetStrainRate, converter.CalculateStrainDerivativeFromDisplacement(small, smallPreloadedDisp, smallPreloadedDispRate), 10);

        double largePreloadedDisp = converter.CalculateDisplacementFromStrain(large, targetStrain);
        Assert.Equal(large.PreLoadLength * (Math.Exp(targetStrain) - 1.0), largePreloadedDisp, 10);
        Assert.Equal(0.0, converter.CalculateDisplacementFromStrain(large, 0.0), 10);
        Assert.Equal(targetStrain, converter.CalculateStrainFromDisplacement(large, largePreloadedDisp), 10);

        double largePreloadedDispRate = converter.CalculateDisplacementDerivativeFromStrain(large, targetStrain, targetStrainRate);
        Assert.Equal(large.PreLoadLength * Math.Exp(targetStrain) * targetStrainRate, largePreloadedDispRate, 10);
        Assert.Equal(targetStrainRate, converter.CalculateStrainDerivativeFromDisplacement(large, largePreloadedDisp, largePreloadedDispRate), 10);

        // Central finite-difference verification of preloaded derivatives
        const double delta = 1e-7;
        double numericalDispDeriv = (converter.CalculateDisplacementFromStrain(large, targetStrain + delta)
            - converter.CalculateDisplacementFromStrain(large, targetStrain - delta)) / (2.0 * delta) * targetStrainRate;
        Assert.Equal(numericalDispDeriv, largePreloadedDispRate, 7);

        double numericalStrainDeriv = (converter.CalculateStrainFromDisplacement(large, largePreloadedDisp + delta)
            - converter.CalculateStrainFromDisplacement(large, largePreloadedDisp - delta)) / (2.0 * delta) * largePreloadedDispRate;
        Assert.Equal(targetStrainRate, numericalStrainDeriv, 7);

        // Force <-> Nominal stress
        Assert.Equal(200.0, converter.CalculateForceFromStress(small, 2.0), 10);
        Assert.Equal(2.0, converter.CalculateStressFromForce(small, 200.0), 10);
    }

    [Fact]
    public void SpecimenParameter_ConstructorAndJsonDeserialization_PreserveComputedProperties()
    {
        SpecimenParameter initialized = new(
            considerLargeDisplacement: true,
            considerAngleVariation: false,
            preLoadStrain: 0.05,
            preLoadLength: 0.04,
            area: 1.2e-5,
            initialAngle: Vector3D.Empty);

        string json = JsonSerializer.Serialize(initialized);
        SpecimenParameter? deserialized = JsonSerializer.Deserialize<SpecimenParameter>(json);

        Assert.NotNull(deserialized);
        Assert.Equal(Math.Exp(0.05), deserialized.PreLoadFactor, 12);
        Assert.Equal(0.04 / Math.Exp(0.05), deserialized.InitialLength, 12);
        Assert.Equal(0.04 - deserialized.InitialLength, deserialized.PreLoadDisplacement, 12);
    }
}
