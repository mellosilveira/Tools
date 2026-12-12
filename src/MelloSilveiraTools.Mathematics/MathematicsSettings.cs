using MelloSilveiraTools.Mathematics.Models.NumericalMethods;

namespace MelloSilveiraTools.Mathematics;

/// <summary>
/// Configuration settings specifying the default numerical solver implementations for
/// <see cref="NumericalMethods.RootFindingAlgorithms.IRootFinding"/> and
/// <see cref="NumericalMethods.DifferentialEquation.IDifferentialEquationMethod"/>.
/// </summary>
public sealed record MathematicsSettings
{
    /// <summary>
    /// Gets the default root-finding algorithm resolved when injecting <see cref="NumericalMethods.RootFindingAlgorithms.IRootFinding"/>.
    /// </summary>
    public required RootFindingAlgorithm DefaultRootFindingAlgorithm { get; init; }

    /// <summary>
    /// Gets the default differential equation solver resolved when injecting <see cref="NumericalMethods.DifferentialEquation.IDifferentialEquationMethod"/>.
    /// </summary>
    public required DifferentialEquationMethodType DefaultDifferentialEquationMethodType { get; init; }

    /// <summary>
    /// Gets the default integration method resolved when injecting <see cref="NumericalMethods.Integrals.IIntegration"/>.
    /// </summary>
    public required IntegrationMethodType DefaultIntegrationMethodType { get; init; }
}
