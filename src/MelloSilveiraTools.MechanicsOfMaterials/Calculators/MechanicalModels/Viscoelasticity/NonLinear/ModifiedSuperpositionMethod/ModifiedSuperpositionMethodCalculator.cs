using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Models.NumericalMethods;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Attributes;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;

/// <summary>
/// Implements the calculator for the Modified Superposition Method (MSM).
/// Resolves non-linear viscoelastic responses by evaluating strain-dependent relaxation functions through numerical integration.
/// </summary>
/// <param name="integration">See reference at <see cref="IIntegration"/>.</param>
/// <param name="parameterConverter">The utility used to convert structural metrics into material metrics.</param>
/// <param name="rootFinding">See reference at <see cref="IRootFinding"/>.</param>
public sealed class ModifiedSuperpositionMethodCalculator(
    IIntegration integration,
    IMechanicalParameterConverter parameterConverter,
    IRootFinding rootFinding)
    : MechanicalModelCalculatorBase<ModifiedSuperpositionMethodConstitutiveParameters>(parameterConverter, rootFinding), IModifiedSuperpositionMethodCalculator
{
    /// <inheritdoc/>
    [MechanicalModelParameterCalculation(nameof(ModifiedSuperpositionMethodOutput.InitialYoungModulus), LoadResponseRelationship.StressStrain, ViscoelasticEffect.Relaxation)]
    public double CalculateInitialYoungModulus(MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> input, double strain) => input.ConstitutiveParameters.InitialYoungModulus!.Calculate(strain);

    /// <inheritdoc/>
    [MechanicalModelParameterCalculation(nameof(ModifiedSuperpositionMethodOutput.StressRelaxationRate), LoadResponseRelationship.StressStrain, ViscoelasticEffect.Relaxation)]
    public double CalculateStressRelaxationRate(MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> input, double strain) => input.ConstitutiveParameters.StressRelaxationRate!.Calculate(strain);

    /// <inheritdoc/>
    /// <remarks>Formula: G(t,ε) = A(ε) · t^(B(ε)) (Projeto Final, Eq. 55).</remarks>
    public double CalculateRelaxationFunction(MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> input, double time)
    {
        double strain = input.Strain.CalculateValue(time);
        return CalculateRelaxationFunctionCore(input, time, strain);
    }

    /// <inheritdoc/>
    /// <remarks>Formula: σ(ε,t) = ∫₀ᵗ G(t-τ, ε(τ)) · dε(τ)/dτ dτ (Projeto Final, Eq. 53).</remarks>
    public override double CalculateStress(MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> input, double time) => input.RampTimeConsideration switch
    {
        RampTimeConsideration.Disregard => CalculateStressWhenDisregardRampTime(input, time),
        RampTimeConsideration.ConsiderWithViscoelasticEffect or RampTimeConsideration.ConsiderWithoutViscoelasticEffect => CalculateStressWhenConsiderRampTime(input, time),
        _ => throw new ArgumentOutOfRangeException(nameof(input.RampTimeConsideration), input.RampTimeConsideration, $"Unsupported ramp time consideration: '{input.RampTimeConsideration}'."),
    };

    private double CalculateRelaxationFunctionCore(MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> input, double time, double strain)
    {
        double effectiveTime = CalculateEffectiveViscoelasticTime(input, time);
        // TODO: This equation must be refined when the time tends to zero.
        return effectiveTime <= MathematicConstants.Tolerance
            ? 0
            : CalculateInitialYoungModulus(input, strain) * Math.Pow(effectiveTime, CalculateStressRelaxationRate(input, strain));
    }

    private double CalculateStressWhenDisregardRampTime(MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> input, double time)
    {
        double strain = input.Strain.CalculateValue(time);
        return CalculateRelaxationFunctionCore(input, time, strain) * strain;
    }

    private double CalculateStressWhenConsiderRampTime(MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> input, double time)
    {
        double initialStrain = input.Strain.CalculateValue(MathematicConstants.InitialTime);
        double relaxationAtTime = CalculateRelaxationFunction(input, time);
        double integral = integration.Calculate(
            (Self: this, Input: input, Time: time),
            static (state, integrationTime) =>
            {
                (double integrationStrain, double integrationStrainDerivative) = state.Input.Strain.CalculateValueAndDerivative(integrationTime);
                if (Math.Abs(integrationStrainDerivative) <= MathematicConstants.Tolerance)
                    return 0.0;

                double relaxation = state.Self.CalculateRelaxationFunctionCore(state.Input, state.Time - integrationTime, integrationStrain);
                return relaxation * integrationStrainDerivative;
            },
            new IntegralInput(time, input.TimeStep));
        return (relaxationAtTime * initialStrain) + integral;
    }
}