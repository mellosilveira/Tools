using MelloSilveiraTools.Mathematics.Models.NumericalMethods;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;

namespace UnitTests.Mathematics.NumericalMethods.Integrals;

/// <summary>
/// Unit tests for <see cref="GaussLegendreIntegration"/> verifying open interior-node quadrature,
/// degree-5 polynomial exactness, and finite integration of weakly singular power-law kernels.
/// </summary>
public sealed class GaussLegendreIntegrationTests
{
    [Fact]
    public void Calculate_PolynomialAndFractionalIntervals_ReturnsExactValueWithoutEvaluatingEndpoints()
    {
        GaussLegendreIntegration integration = new();
        const double lower = 0.0;
        const double upper = 2.0;

        // Integral of (3*x^4 - 2*x^2 + 1) on [0, 2] = 3*(32/5) - 2*(8/3) + 2 = 19.2 - 5.3333333333 + 2 = 15.8666666667
        double result = integration.Calculate(
            x =>
            {
                Assert.True(x > lower && x < upper, $"Endpoint {x} must never be evaluated by Gauss-Legendre quadrature.");
                return (3.0 * Math.Pow(x, 4)) - (2.0 * x * x) + 1.0;
            },
            new IntegralInput(lower, upper, 0.25));

        double expected = (3.0 * 32.0 / 5.0) - (2.0 * 8.0 / 3.0) + 2.0;
        Assert.Equal(expected, result, precision: 10);
    }

    [Fact]
    public void Calculate_WeaklySingularPowerLawKernel_ProducesFiniteAccurateIntegral()
    {
        GaussLegendreIntegration integration = new();
        const double t = 1.0;
        const double n = 0.08;

        // Integral of (t - tau)^(-n) on [0, t] = t^(1 - n) / (1 - n) = 1 / 0.92
        double numerical = integration.Calculate(
            tau => Math.Pow(t - tau, -n),
            new IntegralInput(0.0, t, 0.01));

        double analytical = Math.Pow(t, 1.0 - n) / (1.0 - n);
        Assert.True(double.IsFinite(numerical));
        Assert.InRange(Math.Abs(numerical - analytical), 0.0, 0.01);
    }

    [Fact]
    public void Calculate_ZeroOrNonPositiveDomain_ReturnsZero()
    {
        GaussLegendreIntegration integration = new();
        Assert.Equal(0.0, integration.Calculate(static x => x, new IntegralInput(0.0, 0.0, 0.1)));
        Assert.Equal(0.0, integration.Calculate(static x => x, new IntegralInput(1.0, 0.5, 0.1)));
    }
}
