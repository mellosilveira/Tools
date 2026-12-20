using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Models.NumericalMethods;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Attributes;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear;

/// <inheritdoc cref="IQuasiLinearModelCalculator{TConstitutiveParameters, TReducedRelaxationFunction}"/>
/// <param name="integration">See reference at <see cref="IIntegration"/>.</param>
/// <param name="differentiation">See reference at <see cref="IDifferentiation"/>.</param>
/// <param name="parameterConverter">See reference at <see cref="IMechanicalParameterConverter"/>.</param>
/// <param name="rootFinding">See reference at <see cref="IRootFinding"/>.</param>
public abstract class QuasiLinearModelCalculator<TConstitutiveParameters, TReducedRelaxationFunction>(
    IIntegration integration,
    IDifferentiation differentiation,
    IMechanicalParameterConverter parameterConverter,
    IRootFinding rootFinding)
    : MechanicalModelCalculatorBase<TConstitutiveParameters>(parameterConverter, rootFinding),
      IQuasiLinearModelCalculator<TConstitutiveParameters, TReducedRelaxationFunction>
    where TConstitutiveParameters : QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>, new()
    where TReducedRelaxationFunction : class
{
    /// <inheritdoc cref="IIntegration"/>
    protected IIntegration Integration { get; } = integration;

    /// <inheritdoc/>
    /// <remarks>Formula: G(t) · σᵉ(t), where G(t) is the reduced relaxation function and σᵉ(t) is the elastic response.</remarks>
    public double CalculateRelaxationFunction(MechanicalModelInput<TConstitutiveParameters> input, double time)
        => CalculateReducedRelaxationFunction(input, time) * CalculateElasticResponse(input, time);

    /// <inheritdoc/>
    /// <remarks>Formula: σ(t) = G(t)·σᵉ(0) + ∫₀ᵗ G(t-τ) · dσᵉ(τ)/dτ dτ (Projeto Final, Eq. 34).</remarks>
    public override double CalculateStress(MechanicalModelInput<TConstitutiveParameters> input, double time) => input.RampTimeConsideration switch
    {
        RampTimeConsideration.Disregard => CalculateStressWhenDisregardRampTime(input, time),
        RampTimeConsideration.ConsiderWithoutViscoelasticEffect or RampTimeConsideration.ConsiderWithViscoelasticEffect => (CalculateReducedRelaxationFunction(input, time) * CalculateElasticResponse(input, MathematicConstants.InitialTime))
            + Integration.Calculate(
                (Self: this, Input: input, Time: time),
                static (state, integrationTime) =>
                {
                    double elasticDerivative = CalculateElasticResponseDerivative(state.Input, integrationTime);
                    return Math.Abs(elasticDerivative) <= MathematicConstants.Tolerance ? 0.0 : state.Self.CalculateReducedRelaxationFunction(state.Input, state.Time - integrationTime) * elasticDerivative;
                },
                new IntegralInput(time, input.TimeStep)),
        _ => throw new ArgumentOutOfRangeException(nameof(input.RampTimeConsideration), input.RampTimeConsideration, $"Unsupported ramp time consideration: '{input.RampTimeConsideration}'."),
    };

    /// <inheritdoc/>
    /// <remarks>Formula: σ(t) = σᵉ(t)·G(0) + ∫₀ᵗ σᵉ(t-τ)·dG(τ)/dτ dτ (Projeto Final, Eq. 35).</remarks>
    [MechanicalModelParameterCalculation(nameof(QuasiLinearModelOutput.StressByReducedRelaxationFunctionDerivative), LoadResponseRelationship.StressStrain, ViscoelasticEffect.Relaxation)]
    public double CalculateStressByReducedRelaxationFunctionDerivative(MechanicalModelInput<TConstitutiveParameters> input, double time) => input.RampTimeConsideration switch
    {
        RampTimeConsideration.Disregard => CalculateStressWhenDisregardRampTime(input, time),
        RampTimeConsideration.ConsiderWithViscoelasticEffect or RampTimeConsideration.ConsiderWithoutViscoelasticEffect => (CalculateElasticResponse(input, time) * CalculateReducedRelaxationFunction(input, MathematicConstants.InitialTime))
            + Integration.Calculate(
                (Self: this, Input: input, Time: time),
                static (state, integrationTime) => state.Self.CalculateElasticResponse(state.Input, state.Time - integrationTime) * state.Self.CalculateReducedRelaxationFunctionDerivative(state.Input, integrationTime),
                new IntegralInput(time, input.TimeStep)),
        _ => throw new ArgumentOutOfRangeException(nameof(input.RampTimeConsideration), input.RampTimeConsideration, $"Unsupported ramp time consideration: '{input.RampTimeConsideration}'."),
    };

    /// <inheritdoc/>
    /// <remarks>Formula: σ(t) = d/dt ∫₀ᵗ σᵉ(t-τ)·G(τ) dτ (Projeto Final, Eq. 36).</remarks>
    [MechanicalModelParameterCalculation(nameof(QuasiLinearModelOutput.StressByConvolutionDerivative), LoadResponseRelationship.StressStrain, ViscoelasticEffect.Relaxation)]
    public double CalculateStressByConvolutionDerivative(MechanicalModelInput<TConstitutiveParameters> input, double time) => input.RampTimeConsideration switch
    {
        RampTimeConsideration.Disregard => CalculateStressWhenDisregardRampTime(input, time),
        RampTimeConsideration.ConsiderWithViscoelasticEffect or RampTimeConsideration.ConsiderWithoutViscoelasticEffect => differentiation.Calculate(
            derivativeTime => Integration.Calculate(
                (Self: this, Input: input, Time: derivativeTime),
                static (state, integrationTime) => state.Self.CalculateElasticResponse(state.Input, state.Time - integrationTime) * state.Self.CalculateReducedRelaxationFunction(state.Input, integrationTime),
                new IntegralInput(derivativeTime, input.TimeStep)),
            input.TimeStep,
            time),
        _ => throw new ArgumentOutOfRangeException(nameof(input.RampTimeConsideration), input.RampTimeConsideration, $"Unsupported ramp time consideration: '{input.RampTimeConsideration}'.")
    };

    /// <inheritdoc/>
    [MechanicalModelParameterCalculation(nameof(QuasiLinearModelOutput.ElasticForceResponse), LoadResponseRelationship.ForceDisplacement, ViscoelasticEffect.Relaxation)]
    public double CalculateElasticForceResponse(MechanicalModelInput<TConstitutiveParameters> input, double time) => ParameterConverter.CalculateForceFromStress(input.Specimen!, CalculateElasticResponse(input, time));

    /// <inheritdoc/>
    /// <remarks>Formula: σᵉ(t) = A · (e^(B·ε(t)) - 1) (Projeto Final, Eq. 37).</remarks>
    [MechanicalModelParameterCalculation(nameof(QuasiLinearModelOutput.ElasticResponse), LoadResponseRelationship.StressStrain, ViscoelasticEffect.Relaxation)]
    public double CalculateElasticResponse(MechanicalModelInput<TConstitutiveParameters> input, double time)        => input.ConstitutiveParameters.ElasticStressConstant * (Math.Exp(input.ConstitutiveParameters.ElasticPowerConstant * input.Strain.CalculateValue(time)) - 1.0);

    /// <inheritdoc/>
    [MechanicalModelParameterCalculation(nameof(QuasiLinearModelOutput.ReducedRelaxationFunction), ViscoelasticEffect.Relaxation)]
    public abstract double CalculateReducedRelaxationFunction(MechanicalModelInput<TConstitutiveParameters> input, double time);

    /// <summary>
    /// Calculates the first time derivative of the reduced relaxation function <c>dG(t)/dt</c>.
    /// </summary>
    /// <param name="input">The mechanical model's input data.</param>
    /// <param name="time">Unit: s (second).</param>
    /// <returns>Unit: s⁻¹ (reciprocal second).</returns>
    protected abstract double CalculateReducedRelaxationFunctionDerivative(MechanicalModelInput<TConstitutiveParameters> input, double time);

    /// <remarks>Formula: dσᵉ/dt = A · B · e^(B·ε(t)) · dε/dt (Projeto Final, Eq. 39).</remarks>
    private static double CalculateElasticResponseDerivative(MechanicalModelInput<TConstitutiveParameters> input, double time)
    {
        if (input.RampTimeConsideration == RampTimeConsideration.Disregard)
            return 0.0;

        double strainDerivative = input.Strain.CalculateDerivative(time);
        if (strainDerivative == 0.0)
            return 0.0;

        double strain = input.Strain.CalculateValue(time);
        return input.ConstitutiveParameters.ElasticStressConstant * input.ConstitutiveParameters.ElasticPowerConstant * strainDerivative * Math.Exp(input.ConstitutiveParameters.ElasticPowerConstant * strain);
    }

    /// <summary>
    /// Calculates the stress when the ramp time is disregarded.
    /// </summary>
    /// <param name="input">The mechanical model's input data.</param>
    /// <param name="time">Unit: s (second).</param>
    /// <returns>Unit: MPa (Mega-Pascal).</returns>
    private double CalculateStressWhenDisregardRampTime(MechanicalModelInput<TConstitutiveParameters> input, double time)
        => CalculateElasticResponse(input, time) * CalculateReducedRelaxationFunction(input, time);
}