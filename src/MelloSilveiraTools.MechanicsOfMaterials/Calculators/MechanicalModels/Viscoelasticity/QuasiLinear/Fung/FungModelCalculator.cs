using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.Fung;

/// <inheritdoc cref="IFungModelCalculator"/>
/// <param name="integration">See reference at <see cref="IIntegration"/>.</param>
/// <param name="differentiation">See reference at <see cref="IDifferentiation"/>.</param>
/// <param name="parameterConverter">See reference at <see cref="IMechanicalParameterConverter"/>.</param>
/// <param name="rootFinding">See reference at <see cref="IRootFinding"/>.</param>
public sealed class FungModelCalculator(
    IIntegration integration,
    IDifferentiation differentiation,
    IMechanicalParameterConverter parameterConverter,
    IRootFinding rootFinding)
    : QuasiLinearModelCalculator<FungConstitutiveParameters, ReducedRelaxationFunction>(integration, differentiation, parameterConverter, rootFinding), IFungModelCalculator
{
    private readonly ExponentialIntegralFunction _exponentialIntegral = new();

    /// <inheritdoc/>
    /// <remarks>Formula: G(t) = (1 + C · I(t)) / (1 + C · ln(τ₂/τ₁)) (Projeto Final, Eq. 43). G(0) = 1.</remarks>
    public override double CalculateReducedRelaxationFunction(MechanicalModelInput<FungConstitutiveParameters> input, double time)
    {
        double effectiveTime = CalculateEffectiveViscoelasticTime(input, time);
        if (effectiveTime <= MathematicConstants.Tolerance)
            return 1;

        // The original equation was simplified, since it has two integrals whose domains could be unified into a single integral (I).
        ReducedRelaxationFunction reducedRelaxationFunction = input.ConstitutiveParameters.ReducedRelaxationFunction!;
        return (1 + reducedRelaxationFunction.RelaxationStiffness * _exponentialIntegral.Calculate(effectiveTime / reducedRelaxationFunction.SlowRelaxationTime, effectiveTime / reducedRelaxationFunction.FastRelaxationTime, input.Tolerance))
            / CalculateReducedRelaxationFunctionDenominator(reducedRelaxationFunction);
    }

    /// <inheritdoc/>
    /// <remarks>Formula: dG/dt = C · [e^(-t/τ₁) - e^(-t/τ₂)] / [t · (1 + C · ln(τ₂/τ₁))] (Projeto Final, Eq. 45).</remarks>
    protected override double CalculateReducedRelaxationFunctionDerivative(MechanicalModelInput<FungConstitutiveParameters> input, double time)
    {
        ReducedRelaxationFunction reducedRelaxationFunction = input.ConstitutiveParameters.ReducedRelaxationFunction!;
        double denominator = CalculateReducedRelaxationFunctionDenominator(reducedRelaxationFunction);

        double effectiveTime = CalculateEffectiveViscoelasticTime(input, time);
        if (effectiveTime <= MathematicConstants.Tolerance)
            return reducedRelaxationFunction.RelaxationStiffness
                * (-1 / reducedRelaxationFunction.FastRelaxationTime + 1 / reducedRelaxationFunction.SlowRelaxationTime)
                / denominator;

        return reducedRelaxationFunction.RelaxationStiffness
            * (Math.Exp(-effectiveTime / reducedRelaxationFunction.FastRelaxationTime) - Math.Exp(-effectiveTime / reducedRelaxationFunction.SlowRelaxationTime))
            / (effectiveTime * denominator);
    }

    private static double CalculateReducedRelaxationFunctionDenominator(ReducedRelaxationFunction reducedRelaxationFunction)
        => 1 + reducedRelaxationFunction.RelaxationStiffness * Math.Log(reducedRelaxationFunction.SlowRelaxationTime / reducedRelaxationFunction.FastRelaxationTime);
}