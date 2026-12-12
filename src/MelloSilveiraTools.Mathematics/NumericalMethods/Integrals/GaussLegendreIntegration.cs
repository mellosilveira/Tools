using MelloSilveiraTools.Mathematics.Models.NumericalMethods;

namespace MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;

/// <summary>
/// Composite 3-point open Gauss-Legendre numerical integration rule on <c>[a, b]</c>.
/// </summary>
/// <remarks>
/// <para>
/// Integrates <c>∫ₐᵇ f(x) dx</c> across <c>N = round((b - a) / h)</c> subintervals of step <c>h</c>,
/// half-width <c>d = h / 2</c>, and midpoint <c>mᵢ = a + (i + 1/2) · h</c>:
/// </para>
/// <para>
/// <c>∫ₐᵇ f(x) dx ≈ d · ∑ᵢ [(5/9)·f(mᵢ - d·ξ₀) + (8/9)·f(mᵢ) + (5/9)·f(mᵢ + d·ξ₀)]</c>,
/// </para>
/// <para>
/// where <c>±ξ₀ = ±√(3/5)</c> and <c>0</c> are the roots of the degree-3 Legendre polynomial <c>P₃(ξ) = ½(5ξ³ - 3ξ)</c>,
/// with weights <c>wⱼ = 2 / ((1 - ξⱼ²)·[P'₃(ξⱼ)]²)</c>. Because all evaluation nodes lie strictly in <c>(aᵢ, bᵢ)</c>,
/// endpoint evaluations are avoided and polynomials up to degree 5 are integrated exactly (<c>O(h⁶)</c>).
/// </para>
/// </remarks>
public class GaussLegendreIntegration : IIntegration
{
    // Roots and weights of the degree-3 Legendre polynomial P3(xi) = 0.5 * (5*xi^3 - 3*xi) on [-1, 1]:
    // xi = +/-sqrt(3/5), 0
    // weights w = {5/9, 8/9, 5/9}.
    private static readonly double NodeMagnitude = Math.Sqrt(3.0 / 5.0);
    private const double OuterWeight = 5.0 / 9.0;
    private const double CenterWeight = 8.0 / 9.0;

    /// <inheritdoc/>
    public double Calculate(Func<double, double> equation, IntegralInput integralInput)
    {
        int divisions = (int)Math.Round((integralInput.FinalPoint - integralInput.InitialPoint) / integralInput.Step);
        if (divisions <= 0.0)
            return 0.0;

        double halfStep = integralInput.Step * 0.5;
        double offset = halfStep * NodeMagnitude;

        double total = 0.0;
        for (int i = 0; i < divisions; i++)
        {
            // Affine mapping x(xi) = m_i + d * xi from [a_i, b_i] onto [-1, 1].
            double midpoint = integralInput.InitialPoint + (i + 0.5) * integralInput.Step;
            double subSum = (OuterWeight * equation(midpoint - offset))
                + (CenterWeight * equation(midpoint))
                + (OuterWeight * equation(midpoint + offset));
            total += subSum;
        }

        return total * halfStep;
    }
}
