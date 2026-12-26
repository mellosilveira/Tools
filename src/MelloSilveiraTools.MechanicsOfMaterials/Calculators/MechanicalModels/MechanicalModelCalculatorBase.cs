using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels;

/// <summary>
/// Provides the shared base implementation for <see cref="IMechanicalModelCalculator{TConstitutiveParameters}"/>,
/// delegating macroscopic force/displacement conversions to <see cref="IMechanicalParameterConverter"/> and
/// inverting stress histories into strain via <see cref="IRootFinding"/>.
/// </summary>
/// <typeparam name="TConstitutiveParameters">The concrete constitutive parameter type.</typeparam>
/// <param name="parameterConverter">Converter mapping between continuum stress/strain and structural force/displacement.</param>
/// <param name="rootFinding">Root-finding solver used to invert stress-strain relationships numerically.</param>
public abstract class MechanicalModelCalculatorBase<TConstitutiveParameters>(
    IMechanicalParameterConverter parameterConverter,
    IRootFinding rootFinding)
    : IMechanicalModelCalculator<TConstitutiveParameters>
    where TConstitutiveParameters : ConstitutiveParameters
{
    /// <summary>
    /// Gets the mechanical parameter converter shared with derived calculators.
    /// </summary>
    protected IMechanicalParameterConverter ParameterConverter { get; } = parameterConverter;

    /// <inheritdoc/>
    public double CalculateForce(MechanicalModelInput<TConstitutiveParameters> input, double time)
    {
        double stress = CalculateStress(input, time);
        return ParameterConverter.CalculateForceFromStress(input.Specimen!, stress);
    }

    /// <inheritdoc/>
    public double CalculateDisplacement(MechanicalModelInput<TConstitutiveParameters> input, double time)
    {
        double strain = CalculateStrain(input, time);
        return ParameterConverter.CalculateDisplacementFromStrain(input.Specimen!, strain);
    }

    /// <inheritdoc/>
    public double CalculateStrain(MechanicalModelInput<TConstitutiveParameters> input, double time)
    {
        double targetStress = input.Stress.CalculateValue(time);
        RootFindingInput rootFindingInput = new(input.AcceptedStrainRange.InitialPoint, input.AcceptedStrainRange.FinalPoint, input.Tolerance, input.MaxIterations);

        (double strain, _) = rootFinding.FindRoot(rootFindingInput, candidateStrain =>
        {
            MechanicalModelInput<TConstitutiveParameters> candidateInput = input with { Strain = CreateCandidateStrain(input, candidateStrain, time) };
            return CalculateStress(candidateInput, time) - targetStress;
        });

        return strain;
    }

    /// <inheritdoc/>
    public abstract double CalculateStress(MechanicalModelInput<TConstitutiveParameters> input, double time);

    protected double CalculateEffectiveViscoelasticTime(MechanicalModelInput<TConstitutiveParameters> input, double time)
    {
        if (input.RampTimeConsideration is not RampTimeConsideration.ConsiderWithoutViscoelasticEffect)
            return time;

        double rampTime = input.RampTime!.Value;
        return time <= rampTime ? 0 : time - rampTime;
    }

    // TODO: This method only works for ramp and relaxation segments.
    // Use unbounded GenericFunction (null, null) with explicit clamping so MathExpression.Calculate
    // does not drop to 0.0 outside [0, time] when central numerical differentiation probes t +/- h past boundaries.
    private static MechanicalParameter CreateCandidateStrain(MechanicalModelInput<TConstitutiveParameters> input, double candidateStrain, double time)
    {
        if (input.RampTimeConsideration is RampTimeConsideration.Disregard || time <= MathematicConstants.Tolerance)
            return new MechanicalParameter(candidateStrain);

        double rampTime = input.RampTime!.Value;
        GenericFunction strainFunction = new(
            null,
            null,
            t => t <= 0.0 ? 0.0 : (t <= rampTime ? candidateStrain * (t / rampTime) : candidateStrain),
            t => t < 0.0 || t > rampTime ? 0.0 : candidateStrain / rampTime);

        return new MechanicalParameter(0.0, strainFunction);
    }
}
