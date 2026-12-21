using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.Schapery;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.Schapery;

/// <summary>
/// Defines a calculator for Schapery's non-linear viscoelastic model.
/// </summary>
/// <remarks>
/// It uses the Boltzmann superposition principle combined with thermodynamic concepts to determine a non-linear stress-strain relationship.
/// 
/// For soft tissue analysis, the influence of temperature is typically disregarded, as the temperature remains constant or has slight variations in a real biological body.
/// 
/// The main limitation of Schapery’s model is its dependence on the relaxation function value in the equilibrium condition (when time approaches infinity). 
/// This requires finding the equilibrium state in experimental tests, which may take hours, as observed in several biomechanical researches.
/// For more details, see the "Bibliographies" section in the "README.md" file.
/// </remarks>
public interface ISchaperyModelCalculator : IViscoelasticModelCalculator<SchaperyConstitutiveParameters>
{
    /// <summary>
    /// Calculates the transient relaxation function.
    /// For more details, see the "Bibliographies" section in the "README.md" file.
    /// </summary>
    /// <param name="input">The mechanical model's input data.</param>
    /// <param name="time">Unit: s (second).</param>
    /// <returns>Unit: MPa (Mega-Pascal).</returns>
    double CalculateTransientRelaxationFunction(MechanicalModelInput<SchaperyConstitutiveParameters> input, double time);

    /// <summary>
    /// Calculates the reduced time function used in stress calculation (relaxation).
    /// For analyses with low stress levels (such as soft tissue analysis), this variable is often considered equal to the real time.
    /// For more details, see the "Bibliographies" section in the "README.md" file.
    /// </summary>
    /// <param name="input">The mechanical model's input data.</param>
    /// <param name="time">Unit: s (second).</param>
    /// <returns>Unit: s (second).</returns>
    double CalculateReducedTimeFunction(MechanicalModelInput<SchaperyConstitutiveParameters> input, double time);
}