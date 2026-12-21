using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Attributes;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;

namespace MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;

// TODO: CONVERT INTO A STRING-DOUBLE DICTIONARY BECAUSE THIS IS JUST A DATA-TRANSFER DTO; CALCULATED OUTPUTS CAN BE INSPECTED DIRECTLY ON THE CALCULATOR
/// <summary>
/// Contains the output for a generic mechanical model.
/// </summary>
public record MechanicalModelOutput : TimebasedAnalysisOutput
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MechanicalModelOutput"/> class.
    /// </summary>
    public MechanicalModelOutput() : base() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="MechanicalModelOutput"/> class by copying another instance.
    /// </summary>
    /// <param name="original">The original instance to copy from.</param>
    public MechanicalModelOutput(MechanicalModelOutput original) : base(original)
    {
        Time = original.Time;
        Strain = original.Strain;
        StrainDerivative = original.StrainDerivative;
        Stress = original.Stress;
        Displacement = original.Displacement;
        DisplacementDerivative = original.DisplacementDerivative;
        Force = original.Force;
    }

    /// <summary>
    /// Unit: dimensionless.
    /// </summary>
    [MechanicalModelParameter(LoadResponseRelationship.StressStrain)]
    public double? Strain { get; set; }

    /// <summary>
    /// Unit: /s (Per second).
    /// </summary>
    [MechanicalModelParameter(LoadResponseRelationship.StressStrain, ViscoelasticEffect.Relaxation)]
    public double? StrainDerivative { get; set; }

    /// <summary>
    /// Unit: MPa (Mega-Pascal).
    /// </summary>
    [MechanicalModelParameter(LoadResponseRelationship.StressStrain)]
    public double? Stress { get; set; }

    /// <summary>
    /// Unit: m (Meter).
    /// </summary>
    [MechanicalModelParameter(LoadResponseRelationship.ForceDisplacement)]
    public double? Displacement { get; set; }

    /// <summary>
    /// Unit: m/s (Meter per second).
    /// </summary>
    [MechanicalModelParameter(LoadResponseRelationship.ForceDisplacement, ViscoelasticEffect.Relaxation)]
    public double? DisplacementDerivative { get; set; }

    /// <summary>
    /// Unit: N (Newton).
    /// </summary>
    [MechanicalModelParameter(LoadResponseRelationship.ForceDisplacement)]
    public double? Force { get; set; }
}
