using MelloSilveiraTools.Mathematics.Models;
using System.Text.Json.Serialization;

namespace MelloSilveiraTools.MechanicsOfMaterials.Models;

/// <summary>
/// Contains geometric and kinematic parameters for a mechanical test specimen.
/// </summary>
public sealed record SpecimenParameter
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SpecimenParameter"/> record with explicit geometric and preload parameters.
    /// </summary>
    /// <param name="considerLargeDisplacement">Whether logarithmic (Hencky) finite-strain kinematics are used (<see langword="true"/>) instead of engineering infinitesimal kinematics (<see langword="false"/>).</param>
    /// <param name="considerAngleVariation">Whether specimen orientation varies under applied load or displacement.</param>
    /// <param name="preLoadStrain">Dimensionless strain induced by preload prior to the main test phase.</param>
    /// <param name="preLoadLength">Gauge length at the preloaded configuration, in meters (m).</param>
    /// <param name="area">Reference cross-sectional area, in square meters (m²).</param>
    /// <param name="initialAngle">Initial 3D orientation angles of the specimen, in radians (rad).</param>
    [JsonConstructor]
    public SpecimenParameter(
        bool considerLargeDisplacement,
        bool considerAngleVariation,
        double preLoadStrain,
        double preLoadLength,
        double area,
        Vector3D initialAngle)
    {
        ConsiderLargeDisplacement = considerLargeDisplacement;
        ConsiderAngleVariation = considerAngleVariation;
        PreLoadStrain = preLoadStrain;
        PreLoadLength = preLoadLength;
        Area = area;
        InitialAngle = initialAngle;

        PreLoadFactor = considerLargeDisplacement ? Math.Exp(preLoadStrain) : 1.0 + preLoadStrain;
        InitialLength = preLoadLength / PreLoadFactor;
        PreLoadDisplacement = preLoadLength - InitialLength;
    }

    /// <summary>
    /// True if the analysis assumes finite (logarithmic/Hencky) displacements; false for infinitesimal engineering kinematics.
    /// </summary>
    public bool ConsiderLargeDisplacement { get; }

    /// <summary>
    /// True if specimen orientation angles vary as force or displacement is imposed; false otherwise.
    /// </summary>
    public bool ConsiderAngleVariation { get; }

    /// <summary>
    /// Strain caused by preload.
    /// Unit: dimensionless.
    /// </summary>
    public double PreLoadStrain { get; }

    /// <summary>
    /// Gauge length at the preloaded configuration (<c>Lα</c>).
    /// Unit: m (meter).
    /// </summary>
    public double PreLoadLength { get; }

    /// <summary>
    /// Stretch ratio (<c>α = Lα / L₀</c>) induced by preload: <c>e^(εₚ)</c> when <see cref="ConsiderLargeDisplacement"/> is <see langword="true"/>,
    /// or <c>1 + εₚ</c> when <see cref="ConsiderLargeDisplacement"/> is <see langword="false"/>.
    /// Unit: dimensionless.
    /// </summary>
    public double PreLoadFactor { get; }

    /// <summary>
    /// Displacement induced by preload from the unloaded length (<c>δ₀ = Lα - L₀</c>).
    /// Unit: m (meter).
    /// </summary>
    public double PreLoadDisplacement { get; }

    /// <summary>
    /// Unloaded (slack-free zero-load) gauge length (<c>L₀ = Lα / α</c>).
    /// Unit: m (meter).
    /// </summary>
    public double InitialLength { get; }

    /// <summary>
    /// Cross-sectional area.
    /// Unit: m² (square meter).
    /// </summary>
    public double Area { get; }

    /// <summary>
    /// Initial angle of the material with the coordinate system.
    /// Unit: rad (radians).
    /// </summary>
    public Vector3D InitialAngle { get; }
}
