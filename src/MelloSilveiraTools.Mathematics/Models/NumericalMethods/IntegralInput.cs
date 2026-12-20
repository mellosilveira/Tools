namespace MelloSilveiraTools.Mathematics.Models.NumericalMethods;

/// <summary>
/// Contains the input data for numerical integrations.
/// </summary>
/// <param name="InitialPoint">Lower integration bound.</param>
/// <param name="FinalPoint">Upper integration bound.</param>
/// <param name="Step">Requested subinterval step size.</param>
public readonly record struct IntegralInput(double InitialPoint, double FinalPoint, double Step)
{
    /// <summary>
    /// Initializes an <see cref="IntegralInput"/> starting from <see cref="MathematicConstants.InitialTime"/>.
    /// </summary>
    /// <param name="finalPoint">Upper integration bound.</param>
    /// <param name="step">Requested subinterval step size.</param>
    public IntegralInput(double finalPoint, double step) : this(MathematicConstants.InitialTime, finalPoint, step) { }
}
