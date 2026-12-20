using MelloSilveiraTools.Mathematics.Functions;

namespace MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.Schapery;

/// <summary>
/// Defines the constitutive parameters for the Schapery non-linear viscoelastic relaxation model.
/// </summary>
public sealed record SchaperyConstitutiveParameters : ConstitutiveParameters
{
    #region Constants for stress calculation (Relaxation)

    /// <summary>
    /// Strain-dependent material function based on Helmholtz free energy for the state in equilibrium.
    /// </summary>
    /// <value>Unit: dimensionless.</value>
    public required Function He { get; init; }

    /// <summary>
    /// Strain-dependent material function based on Helmholtz free energy.
    /// First order of dependence on the Helmholtz free energy.
    /// </summary>
    /// <value>Unit: dimensionless.</value>
    public required Function H1 { get; init; }

    /// <summary>
    /// Strain-dependent material function based on Helmholtz free energy.
    /// Second order of dependence on the Helmholtz free energy.
    /// </summary>
    /// <value>Unit: dimensionless.</value>
    public required Function H2 { get; init; }

    /// <summary>
    /// Strain-dependent coefficient based on thermodynamic concepts. 
    /// The state in equilibrium of the relaxation function.
    /// </summary>
    /// <value>Unit: MPa (Mega-Pascal).</value>
    public double Ge { get; init; }

    #endregion

    #region Constants for Relaxation Function

    /// <summary>
    /// Represents the transient relaxation function using a Power Law formulation.
    /// </summary>
    public required PowerLaw TransientRelaxationFunction { get; init; }

    #endregion
}