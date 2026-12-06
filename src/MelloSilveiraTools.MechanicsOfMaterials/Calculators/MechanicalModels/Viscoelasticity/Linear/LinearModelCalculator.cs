using MelloSilveiraTools.Mathematics.Models.NumericalMethods;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.Linear;

/// <summary>
/// Defines the foundational calculator for linear viscoelastic models, utilizing hereditary integrals to establish time-dependent stress-strain relationships.
/// For more details, see the "Bibliographies" section in the "README.md" file.
/// </summary>
/// <typeparam name="TConstitutiveParameters">The specific type of constitutive parameters governing the linear viscoelastic model.</typeparam>
/// <param name="integration">See reference at <see cref="IIntegration"/>.</param>
/// <param name="parameterConverter">See reference at <see cref="IMechanicalParameterConverter"/>.</param>
/// <param name="rootFinding">See reference at <see cref="IRootFinding"/>.</param>
public abstract class LinearModelCalculator<TConstitutiveParameters>(
    IIntegration integration,
    IMechanicalParameterConverter parameterConverter,
    IRootFinding rootFinding)
    : MechanicalModelCalculatorBase<TConstitutiveParameters>(parameterConverter, rootFinding),
      IViscoelasticModelCalculator<TConstitutiveParameters> where TConstitutiveParameters : ConstitutiveParameters
{
    /// <inheritdoc/>
    public override double CalculateStress(MechanicalModelInput<TConstitutiveParameters> input, double time) => input.RampTimeConsideration switch
    {
        RampTimeConsideration.Disregard => CalculateStressWhenDisregardRampTime(input, time, input.Strain.CalculateValue(time)),
        RampTimeConsideration.ConsiderWithViscoelasticEffect or RampTimeConsideration.ConsiderWithoutViscoelasticEffect => integration.Calculate(
            (integrationTime) => CalculateRelaxationFunction(input, time - integrationTime) * input.Strain.CalculateDerivative(integrationTime),
            new IntegralInput(time, input.TimeStep)),
        _ => throw new ArgumentOutOfRangeException(nameof(input.RampTimeConsideration), input.RampTimeConsideration, $"Unsupported ramp time consideration: '{input.RampTimeConsideration}'.")
    };

    /// <inheritdoc/>
    public abstract double CalculateRelaxationFunction(MechanicalModelInput<TConstitutiveParameters> input, double time);

    private double CalculateStressWhenDisregardRampTime(MechanicalModelInput<TConstitutiveParameters> input, double time, double strain) => CalculateRelaxationFunction(input, time) * strain;
}
