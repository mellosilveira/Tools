using MelloSilveiraTools.MechanicsOfMaterials.Attributes;

namespace MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;

/// <summary>
/// Contains the output for a generic viscoelastic model.
/// </summary>
public record ViscoelasticModelOutput : MechanicalModelOutput
{
    /// <summary>
    /// Unit: MPa (Mega-Pascal) or N/m (Newton per meter).
    /// </summary>
    [MechanicalModelParameter(ViscoelasticEffect.Relaxation)]
    public double? RelaxationFunction { get; set; }
}
