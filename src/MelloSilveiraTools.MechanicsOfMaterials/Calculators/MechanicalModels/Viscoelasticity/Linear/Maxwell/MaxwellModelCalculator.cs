using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Attributes;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.Linear.Maxwell;

/// <inheritdoc cref="IMaxwellModelCalculator"/>
public sealed class MaxwellModelCalculator(
    IIntegration integration,
    IMechanicalParameterConverter parameterConverter,
    IRootFinding rootFinding)
    : LinearModelCalculator<MaxwellConstitutiveParameters>(integration, parameterConverter, rootFinding), IMaxwellModelCalculator
{
    /// <inheritdoc/>
    [MechanicalModelParameterCalculation(nameof(MaxwellModelOutput.RelaxationTime), ViscoelasticEffect.Relaxation)]
    public double CalculateRelaxationTime(MechanicalModelInput<MaxwellConstitutiveParameters> input) => input.ConstitutiveParameters.Viscosity / input.ConstitutiveParameters.Stiffness;

    /// <inheritdoc/>
    /// <remarks>G(t) = μ · e^(-t/τ) (Projeto Final, Eq. 26).</remarks>
    public override double CalculateRelaxationFunction(MechanicalModelInput<MaxwellConstitutiveParameters> input, double time)
    {
        double effectiveTime = CalculateEffectiveViscoelasticTime(input, time);
        return input.ConstitutiveParameters.Stiffness * Math.Exp(-effectiveTime / CalculateRelaxationTime(input));
    }
}
