using MelloSilveiraTools.MechanicsOfMaterials.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;

/// <summary>
/// Converts structural mechanical parameters (displacement, displacement rate, force) into continuum material parameters
/// (strain, strain rate, nominal stress) and vice versa under infinitesimal (engineering) or finite (logarithmic/Hencky) kinematics.
/// </summary>
public interface IMechanicalParameterConverter
{
    /// <summary>
    /// Calculates the axial displacement (<c>δ = L - Lα</c>) from axial strain measured relative to the active reference length (<c>Lα</c>).
    /// </summary>
    /// <param name="specimenParameter">Specimen geometric and kinematic parameters (<see cref="SpecimenParameter"/>).</param>
    /// <param name="strain">Axial strain relative to <c>Lα</c>. Unit: dimensionless.</param>
    /// <returns>Axial displacement <c>δ</c>. Unit: m (meter).</returns>
    double CalculateDisplacementFromStrain(SpecimenParameter specimenParameter, double strain);

    /// <summary>
    /// Calculates the axial displacement velocity (<c>dδ/dt</c>) from axial strain and strain rate measured relative to <c>Lα</c>.
    /// </summary>
    /// <param name="specimenParameter">Specimen geometric and kinematic parameters (<see cref="SpecimenParameter"/>).</param>
    /// <param name="strain">Axial strain relative to <c>Lα</c>. Unit: dimensionless.</param>
    /// <param name="strainDerivative">Strain rate <c>dε/dt</c>. Unit: 1/s (per second).</param>
    /// <returns>Displacement rate <c>dδ/dt</c>. Unit: m/s (meter per second).</returns>
    double CalculateDisplacementDerivativeFromStrain(SpecimenParameter specimenParameter, double strain, double strainDerivative);

    /// <summary>
    /// Calculates axial strain relative to the active reference length (<c>Lα</c>) from axial displacement (<c>δ = L - Lα</c>).
    /// </summary>
    /// <param name="specimenParameter">Specimen geometric and kinematic parameters (<see cref="SpecimenParameter"/>).</param>
    /// <param name="displacement">Axial displacement <c>δ</c> from <c>Lα</c>. Unit: m (meter).</param>
    /// <returns>Axial strain relative to <c>Lα</c>. Unit: dimensionless.</returns>
    double CalculateStrainFromDisplacement(SpecimenParameter specimenParameter, double displacement);

    /// <summary>
    /// Calculates the axial strain rate (<c>dε/dt</c>) relative to <c>Lα</c> from axial displacement (<c>δ = L - Lα</c>) and displacement velocity (<c>dδ/dt</c>).
    /// </summary>
    /// <param name="specimenParameter">Specimen geometric and kinematic parameters (<see cref="SpecimenParameter"/>).</param>
    /// <param name="displacement">Axial displacement <c>δ</c> from <c>Lα</c>. Unit: m (meter).</param>
    /// <param name="displacementDerivative">Displacement rate <c>dδ/dt</c>. Unit: m/s (meter per second).</param>
    /// <returns>Strain rate <c>dε/dt</c>. Unit: 1/s (per second).</returns>
    double CalculateStrainDerivativeFromDisplacement(SpecimenParameter specimenParameter, double displacement, double displacementDerivative);

    /// <summary>
    /// Calculates axial force from nominal (1st Piola-Kirchhoff / engineering) stress using the reference cross-sectional area (<c>F = σ · A</c>).
    /// </summary>
    /// <param name="specimenParameter">Specimen geometric and kinematic parameters (<see cref="SpecimenParameter"/>).</param>
    /// <param name="stress">Nominal axial stress. Unit: MPa (Mega-Pascal).</param>
    /// <returns>Axial force. Unit: N (Newton).</returns>
    double CalculateForceFromStress(SpecimenParameter specimenParameter, double stress);

    /// <summary>
    /// Calculates nominal (1st Piola-Kirchhoff / engineering) stress from axial force using the reference cross-sectional area (<c>σ = F / A</c>).
    /// </summary>
    /// <param name="specimenParameter">Specimen geometric and kinematic parameters (<see cref="SpecimenParameter"/>).</param>
    /// <param name="force">Axial force. Unit: N (Newton).</param>
    /// <returns>Nominal axial stress. Unit: MPa (Mega-Pascal).</returns>
    double CalculateStressFromForce(SpecimenParameter specimenParameter, double force);
}
