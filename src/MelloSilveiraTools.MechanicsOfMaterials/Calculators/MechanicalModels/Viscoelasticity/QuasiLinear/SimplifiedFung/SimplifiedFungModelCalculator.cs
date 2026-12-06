using MelloSilveiraTools.Mathematics.Expressions;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.SimplifiedFung;

/// <inheritdoc cref="ISimplifiedFungModelCalculator"/>
/// <param name="integration">See reference at <see cref="IIntegration"/>.</param>
/// <param name="differentiation">See reference at <see cref="IDifferentiation"/>.</param>
/// <param name="parameterConverter">See reference at <see cref="IMechanicalParameterConverter"/>.</param>
/// <param name="rootFinding">See reference at <see cref="IRootFinding"/>.</param>
public sealed class SimplifiedFungModelCalculator(
    IIntegration integration,
    IDifferentiation differentiation,
    IMechanicalParameterConverter parameterConverter,
    IRootFinding rootFinding)
    : QuasiLinearModelCalculator<SimplifiedFungConstitutiveParameters, PronySeries>(integration, differentiation, parameterConverter, rootFinding), ISimplifiedFungModelCalculator
{
    /// <inheritdoc/>
    public override double CalculateReducedRelaxationFunction(MechanicalModelInput<SimplifiedFungConstitutiveParameters> input, double time)
    {
        double effectiveTime = CalculateEffectiveViscoelasticTime(input, time);
        return input.ConstitutiveParameters.ReducedRelaxationFunction!.Calculate(effectiveTime);
    }

    /// <inheritdoc/>
    protected override double CalculateReducedRelaxationFunctionDerivative(MechanicalModelInput<SimplifiedFungConstitutiveParameters> input, double time)
    {
        double effectiveTime = CalculateEffectiveViscoelasticTime(input, time);
        return input.ConstitutiveParameters.ReducedRelaxationFunction!.Derivative.Calculate(effectiveTime);
    }
}