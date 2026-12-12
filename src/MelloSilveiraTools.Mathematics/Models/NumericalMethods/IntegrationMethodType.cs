using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;

namespace MelloSilveiraTools.Mathematics.Models.NumericalMethods;

/// <summary>
/// Identifies the numerical quadrature algorithm registered for <see cref="IIntegration"/>.
/// </summary>
public enum IntegrationMethodType
{
    /// <summary>
    /// Composite Simpson 1/3 and 3/8 closed quadrature rule.
    /// </summary>
    Simpson,

    /// <summary>
    /// Composite 3-point Gauss-Legendre open quadrature rule (never evaluates interval endpoints).
    /// </summary>
    GaussLegendre
}
