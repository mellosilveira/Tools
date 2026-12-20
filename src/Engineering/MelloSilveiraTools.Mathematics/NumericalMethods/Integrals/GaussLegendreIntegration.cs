using MelloSilveiraTools.Mathematics.Models.NumericalMethods;

namespace MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;

/// <summary>
/// Composite 3-point open Gauss-Legendre numerical integration rule on <c>[a, b]</c>.
/// </summary>
/// <remarks>
/// <para>
/// Integrates <c>∫ₐᵇ f(x) dx</c> across <c>N = ceiling((b - a) / h)</c> subintervals of adjusted step <c>h_actual = (b - a) / N</c>,
/// half-width <c>d = h_actual / 2</c>, and midpoint <c>mᵢ = a + (i + 1/2) · h_actual</c>:
/// </para>
/// <para>
/// <c>∫ₐᵇ f(x) dx ≈ (d / 9) · ∑ᵢ [5 · (f(mᵢ - d·ξ₀) + f(mᵢ + d·ξ₀)) + 8 · f(mᵢ)]</c>,
/// </para>
/// <para>
/// where <c>ξ₀ = √(3/5)</c> (giving nodes <c>-ξ₀, 0, +ξ₀</c>, the roots of the degree-3 Legendre polynomial <c>P₃(ξ) = ½(5ξ³ - 3ξ)</c>)
/// and weights <c>wⱼ = 2 / ((1 - ξⱼ²)·[P'₃(ξⱼ)]²) = {5/9, 8/9, 5/9}</c> with <c>1/9</c> factored out. Because all evaluation nodes
/// lie strictly in <c>(aᵢ, bᵢ)</c>, endpoint evaluations are avoided and polynomials up to degree 5 are integrated exactly (<c>O(h⁶)</c>).
/// </para>
/// </remarks>
public class GaussLegendreIntegration : IIntegration
{
    // Positive root xi_0 = sqrt(3/5) of P3(xi) = 0.5 * (5*xi^3 - 3*xi) on [-1, 1];
    // weights {5/9, 8/9, 5/9} factor out 1/9 into the loop weights (5, 8) and final scaling.
    private static readonly double NodeMagnitude = Math.Sqrt(3.0 / 5.0);

    /// <inheritdoc/>
    public double Calculate<TState>(TState state, Func<TState, double, double> equation, IntegralInput integralInput)
    {
        double span = integralInput.FinalPoint - integralInput.InitialPoint;
        if (span <= 0.0)
            return 0.0;

        int divisions = (int)Math.Ceiling(span / integralInput.Step);
        double actualStep = span / divisions;
        double halfStep = actualStep * 0.5;
        double offset = halfStep * NodeMagnitude;
        double firstMidpoint = integralInput.InitialPoint + halfStep;

        double total = 0.0;
        for (int i = 0; i < divisions; i++)
        {
            // Affine mapping x(xi) = m_i + d * xi from [-1, 1] onto [a_i, b_i].
            double midpoint = firstMidpoint + (i * actualStep);
            double left = equation(state, midpoint - offset);
            double center = equation(state, midpoint);
            double right = equation(state, midpoint + offset);
            total += (5.0 * (left + right)) + (8.0 * center);
        }

        return total * (halfStep / 9.0);
    }
}
