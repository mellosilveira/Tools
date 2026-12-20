using MelloSilveiraTools.Mathematics.Models.NumericalMethods;

namespace MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;

/// <summary>
/// Represents a numerical integration rule.
/// </summary>
/// <remarks>
/// <see cref="Calculate{TState}"/> uses an explicit value-type <c>TState</c> parameter and a <see langword="static"/> lambda so callers
/// never allocate per-call closures or delegate instances inside tight numerical loops.
/// </remarks>
public interface IIntegration
{
    /// <summary>
    /// Calculates the integral of a function using an explicit state value to avoid closure heap allocations.
    /// </summary>
    /// <typeparam name="TState">The state type passed to <paramref name="equation"/> (prefer a struct or <see cref="ValueTuple"/>).</typeparam>
    /// <param name="state">The state forwarded to <paramref name="equation"/> on each evaluation.</param>
    /// <param name="equation">The equation to be integrated (prefer a <see langword="static"/> lambda).</param>
    /// <param name="integralInput">The inputs for integral.</param>
    /// <returns>The value of integration.</returns>
    double Calculate<TState>(TState state, Func<TState, double, double> equation, IntegralInput integralInput);
}
