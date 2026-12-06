using MelloSilveiraTools.Mathematics.Converters;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Attributes;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Elasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Elasticity;

/// <inheritdoc cref="IElasticModelCalculator"/>
/// <param name="parameterConverter">See reference at <see cref="IMechanicalParameterConverter"/>.</param>
/// <param name="rootFinding">See reference at <see cref="IRootFinding"/>.</param>
public class ElasticModelCalculator(
    IMechanicalParameterConverter parameterConverter,
    IRootFinding rootFinding)
    : MechanicalModelCalculatorBase<ElasticConstitutiveParameters>(parameterConverter, rootFinding), IElasticModelCalculator
{
    /// <inheritdoc/>
    [MechanicalModelParameterCalculation(nameof(ElasticModelOutput.Stiffness), LoadResponseRelationship.ForceDisplacement, ViscoelasticEffect.Relaxation)]
    public double CalculateStiffness(MechanicalModelInput<ElasticConstitutiveParameters> input, double time)
    {
        SpecimenParameter specimen = input.Specimen!;

        double strain = input.Strain.CalculateValue(time);
        double displacement = ParameterConverter.CalculateDisplacementFromStrain(specimen, strain);
        if (Math.Abs(displacement) > MathematicConstants.Tolerance)
            return CalculateForce(input, time) / displacement;

        double modulusInPascals = UnitConverter.ConvertMPaToPa(input.ConstitutiveParameters.YoungModulus);
        return specimen.Area * modulusInPascals / specimen.PreLoadLength;
    }

    /// <inheritdoc/>
    public override double CalculateStress(MechanicalModelInput<ElasticConstitutiveParameters> input, double time)
    {
        double strain = input.Strain.CalculateValue(time);
        return input.ConstitutiveParameters.YoungModulus * strain;
    }
}
