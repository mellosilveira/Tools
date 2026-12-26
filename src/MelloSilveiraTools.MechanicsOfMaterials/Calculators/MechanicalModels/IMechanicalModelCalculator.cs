using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels;

/// <summary>
/// Defines a generic mechanical model calculator.
/// Establishes approaches for stress-strain and force-displacement relationships that approximate real-world behavior.
/// </summary>
/// <typeparam name="TConstitutiveParameters">The type of the constitutive parameters used as input for the mechanical model.</typeparam>
public interface IMechanicalModelCalculator<TConstitutiveParameters> where TConstitutiveParameters : ConstitutiveParameters
{
    /// <summary>
    /// Calculates the force, represented by F. 
    /// For more details, see the "Bibliographies" section in the "README.md" file.
    /// This method is primarily useful for load-sharing analysis.
    /// </summary>
    /// <param name="input">The mechanical model's input data.</param>
    /// <param name="time">Unit: s (second).</param>
    /// <returns>Unit: N (Newton).</returns>
    double CalculateForce(MechanicalModelInput<TConstitutiveParameters> input, double time);

    /// <summary>
    /// Calculates the stress, represented by σ. 
    /// For more details, see the "Bibliographies" section in the "README.md" file.
    /// </summary>
    /// <param name="input">The mechanical model's input data.</param>
    /// <param name="time">Unit: s (second).</param>
    /// <returns>Unit: MPa (Mega-Pascal).</returns>
    double CalculateStress(MechanicalModelInput<TConstitutiveParameters> input, double time);

    /// <summary>
    /// Calculates the displacement, represented by δ. 
    /// For more details, see the "Bibliographies" section in the "README.md" file.
    /// This method is primarily useful for load-sharing analysis.
    /// </summary>
    /// <param name="input">The mechanical model's input data.</param>
    /// <param name="time">Unit: s (second).</param>
    /// <returns>Unit: m (meter).</returns>
    double CalculateDisplacement(MechanicalModelInput<TConstitutiveParameters> input, double time);

    /// <summary>
    /// Calculates the strain, represented by ε. 
    /// For more details, see the "Bibliographies" section in the "README.md" file.
    /// </summary>
    /// <param name="input">The mechanical model's input data.</param>
    /// <param name="time">Unit: s (second).</param>
    /// <returns>Unit: dimensionless.</returns>
    double CalculateStrain(MechanicalModelInput<TConstitutiveParameters> input, double time);
}