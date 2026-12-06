using MelloSilveiraTools.Mathematics.Converters;
using MelloSilveiraTools.MechanicsOfMaterials.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;

/// <inheritdoc cref="IMechanicalParameterConverter"/>
public class MechanicalParameterConverter : IMechanicalParameterConverter
{
    /// <summary>
    /// Converts axial strain (<c>ε</c>) into axial displacement (<c>δ</c>) referenced to <c>Lα</c> (which equals <c>L₀</c> when unloaded).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><description>Infinitesimal (engineering): <c>δ = Lα · ε</c></description></item>
    /// <item><description>Finite (Hencky logarithmic): <c>δ = Lα · (e^ε - 1)</c></description></item>
    /// </list>
    /// </remarks>
    public double CalculateDisplacementFromStrain(SpecimenParameter specimenParameter, double strain) => specimenParameter.ConsiderLargeDisplacement
        ? specimenParameter.PreLoadLength * (Math.Exp(strain) - 1.0)
        : specimenParameter.PreLoadLength * strain;

    /// <summary>
    /// Converts axial strain (<c>ε</c>) and strain rate (<c>dε/dt</c>) into axial displacement velocity (<c>dδ/dt</c>) referenced to <c>Lα</c>.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><description>Infinitesimal (engineering): <c>dδ/dt = Lα · dε/dt</c></description></item>
    /// <item><description>Finite (Hencky logarithmic): <c>dδ/dt = Lα · e^ε · dε/dt</c></description></item>
    /// </list>
    /// </remarks>
    public double CalculateDisplacementDerivativeFromStrain(SpecimenParameter specimenParameter, double strain, double strainDerivative) => specimenParameter.ConsiderLargeDisplacement
        ? specimenParameter.PreLoadLength * Math.Exp(strain) * strainDerivative
        : specimenParameter.PreLoadLength * strainDerivative;

    /// <summary>
    /// Converts axial displacement (<c>δ</c>) measured from <c>Lα</c> (which equals <c>L₀</c> when unloaded) into axial strain (<c>ε</c>).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><description>Infinitesimal (engineering): <c>ε = δ / Lα</c></description></item>
    /// <item><description>Finite (Hencky logarithmic): <c>ε = ln((Lα + δ) / Lα)</c></description></item>
    /// </list>
    /// </remarks>
    public double CalculateStrainFromDisplacement(SpecimenParameter specimenParameter, double displacement) => specimenParameter.ConsiderLargeDisplacement
        ? Math.Log(1 + displacement / specimenParameter.PreLoadLength)
        : displacement / specimenParameter.PreLoadLength;

    /// <summary>
    /// Converts axial displacement (<c>δ</c>) and displacement velocity (<c>dδ/dt</c>) referenced to <c>Lα</c> into axial strain rate (<c>dε/dt</c>).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><description>Infinitesimal (engineering): <c>dε/dt = (dδ/dt) / Lα</c></description></item>
    /// <item><description>Finite (Hencky logarithmic): <c>dε/dt = (dδ/dt) / (Lα + δ)</c></description></item>
    /// </list>
    /// </remarks>
    public double CalculateStrainDerivativeFromDisplacement(SpecimenParameter specimenParameter, double displacement, double displacementDerivative) => specimenParameter.ConsiderLargeDisplacement
        ? displacementDerivative / (specimenParameter.PreLoadLength + displacement)
        : displacementDerivative / specimenParameter.PreLoadLength;

    /// <summary>
    /// Converts nominal axial stress (<c>σ</c>, in MPa) into axial force (<c>F</c>, in N).
    /// </summary>
    /// <remarks>
    /// Equation (nominal / First Piola-Kirchhoff 1D reduction): <c>F = (σ · 10⁶) · A₀</c>, where <c>A₀</c> is <see cref="SpecimenParameter.Area"/> in m².
    /// </remarks>
    public double CalculateForceFromStress(SpecimenParameter specimenParameter, double stress) => UnitConverter.ConvertMPaToPa(stress) * specimenParameter.Area;

    /// <summary>
    /// Converts axial force (<c>F</c>, in N) into nominal axial stress (<c>σ</c>, in MPa).
    /// </summary>
    /// <remarks>
    /// Equation (nominal / First Piola-Kirchhoff 1D reduction): <c>σ = (F / A₀) · 10⁻⁶</c>, where <c>A₀</c> is <see cref="SpecimenParameter.Area"/> in m².
    /// </remarks>
    public double CalculateStressFromForce(SpecimenParameter specimenParameter, double force) => UnitConverter.ConvertPaToMPa(force / specimenParameter.Area);
}
