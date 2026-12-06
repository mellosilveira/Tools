using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Models.NumericalMethods;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Attributes;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.Schapery;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.Schapery;

/// <inheritdoc cref="ISchaperyModelCalculator"/>
/// <param name="integration">See reference at <see cref="IIntegration"/>.</param>
/// <param name="differentiation">See reference at <see cref="IDifferentiation"/>.</param>
/// <param name="parameterConverter">See reference at <see cref="IMechanicalParameterConverter"/>.</param>
/// <param name="rootFinding">See reference at <see cref="IRootFinding"/>.</param>
public sealed class SchaperyModelCalculator(
    IIntegration integration,
    IDifferentiation differentiation,
    IMechanicalParameterConverter parameterConverter,
    IRootFinding rootFinding)
    : MechanicalModelCalculatorBase<SchaperyConstitutiveParameters>(parameterConverter, rootFinding), ISchaperyModelCalculator
{
    /// <inheritdoc/>
    [MechanicalModelParameterCalculation(nameof(SchaperyModelOutput.TransientRelaxationFunction), ViscoelasticEffect.Relaxation)]
    public double CalculateTransientRelaxationFunction(MechanicalModelInput<SchaperyConstitutiveParameters> input, double time)
    {
        double effectiveTime = CalculateEffectiveViscoelasticTime(input, time);
        return input.ConstitutiveParameters.TransientRelaxationFunction.Calculate(effectiveTime);

        // TODO: Review — the commented implementation below is incorrect for the current use case (soft tissue).
        //if (time <= Constants.Precision)
        //{
        //    if (input.RampTimeConsideration == RampTimeConsideration.Disregard)
        //    {
        //        double initialStress = input.Stress?.InitialValue ?? parameterConverter.CalculateStressFromForce(input.Specimen!, input.Force!.InitialValue);
        //        return (initialStress - input.ConstitutiveParameters.He!.Calculate(strain.Value) * input.ConstitutiveParameters.Ge * strain.Value)
        //            / (input.ConstitutiveParameters.H2!.Calculate(strain.Value) * strain.Value);
        //    }
        //
        //    return 0;
        //}
    }

    /// <inheritdoc/>
    public double CalculateReducedTimeFunction(MechanicalModelInput<SchaperyConstitutiveParameters> input, double time)
    {
        // For soft tissue, it always returns the time because the shift factor for that case is always 1.
        return time;

        // TODO: Implement shift-factor-based reduced-time calculation to support materials other than soft tissue.
        //if (time <= Constants.Precision)
        //    return 0;
        //
        //return SimpsonRuleIntegration.Calculate(
        //    (integrationTime) => 1 / CalculateStressShiftFactor(input, integrationTime),
        //    new IntegralInput
        //    {
        //        InitialPoint = 0,
        //        FinalPoint = time,
        //        Step = input.TimeStep
        //    });
    }

    /// <inheritdoc/>
    public double CalculateRelaxationFunction(MechanicalModelInput<SchaperyConstitutiveParameters> input, double time) => CalculateTransientRelaxationFunction(input, time) + input.ConstitutiveParameters.Ge;

    /// <inheritdoc/>
    /// <remarks>σ(ε,t) = hₑ(ε)·Gₑ·ε(t) + h₁(ε)·∫₀ᵗ ΔG(ρ(t)-ρ(τ))·d[h₂(ε)·ε(τ)]/dτ dτ (Projeto Final, Eq. 47/48).</remarks>
    public override double CalculateStress(MechanicalModelInput<SchaperyConstitutiveParameters> input, double time)
    {
        switch (input.RampTimeConsideration)
        {
            case RampTimeConsideration.Disregard:
                return CalculateStressWhenDisregardRampTime(input, time, input.Strain.CalculateValue(time));

            case RampTimeConsideration.ConsiderWithViscoelasticEffect or RampTimeConsideration.ConsiderWithoutViscoelasticEffect:
                {
                    if (time <= MathematicConstants.Tolerance)
                        return 0.0;

                    double currentStrain = input.Strain.CalculateValue(time);
                    return input.ConstitutiveParameters.He.Calculate(currentStrain) * input.ConstitutiveParameters.Ge * currentStrain
                        + input.ConstitutiveParameters.H1.Calculate(currentStrain) * integration.Calculate((integrationTime) =>
                        {
                            double transientRelaxationFunction = CalculateTransientRelaxationFunction(input, CalculateReducedTimeFunction(input, time) - CalculateReducedTimeFunction(input, integrationTime));
                            return transientRelaxationFunction * differentiation.Calculate(
                                (derivativeTime) =>
                                {
                                    double derivativeStrain = input.Strain.CalculateValue(derivativeTime);
                                    return input.ConstitutiveParameters.H2.Calculate(derivativeStrain) * derivativeStrain;
                                },
                                input.TimeStep,
                                integrationTime);
                        },
                        new IntegralInput(time, input.TimeStep));
                }

            default:
                throw new ArgumentOutOfRangeException(nameof(input.RampTimeConsideration), input.RampTimeConsideration, $"Unsupported ramp time consideration: '{input.RampTimeConsideration}'.");
        }
    }

    private double CalculateStressWhenDisregardRampTime(MechanicalModelInput<SchaperyConstitutiveParameters> input, double time, double strain)
    {
        return input.ConstitutiveParameters.He.Calculate(strain) * input.ConstitutiveParameters.Ge * strain
            + input.ConstitutiveParameters.H2.Calculate(strain) * strain * CalculateTransientRelaxationFunction(input, time);
    }
}