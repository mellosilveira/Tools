using MelloSilveiraTools.Mathematics.Models;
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
        RampTimeConsideration.ConsiderWithViscoelasticEffect or RampTimeConsideration.ConsiderWithoutViscoelasticEffect => CalculateStressWhenConsiderRampTime(input, time),
        _ => throw new ArgumentOutOfRangeException(nameof(input.RampTimeConsideration), input.RampTimeConsideration, $"Unsupported ramp time consideration: '{input.RampTimeConsideration}'.")
    };

    /// <inheritdoc/>
    public abstract double CalculateRelaxationFunction(MechanicalModelInput<TConstitutiveParameters> input, double time);

    private double CalculateStressWhenDisregardRampTime(MechanicalModelInput<TConstitutiveParameters> input, double time, double strain) => strain * CalculateRelaxationFunction(input, time);

    private double CalculateStressWhenConsiderRampTime(MechanicalModelInput<TConstitutiveParameters> input, double time)
    {
        double initialStrain = input.Strain.CalculateValue(MathematicConstants.InitialTime);
        double relaxationAtTime = CalculateRelaxationFunction(input, time);
        double integral = integration.Calculate(
            (Self: this, Input: input, Time: time),
            static (state, integrationTime) =>
            {
                double strainDerivative = state.Input.Strain.CalculateDerivative(integrationTime);
                if (Math.Abs(strainDerivative) <= MathematicConstants.Tolerance)
                    return 0.0;

                double relaxation = state.Self.CalculateRelaxationFunction(state.Input, state.Time - integrationTime);
                return relaxation * strainDerivative;
            },
            new IntegralInput(time, input.TimeStep));
        return (relaxationAtTime * initialStrain) + integral;
    }
}
