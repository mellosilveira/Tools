using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

/// <summary>
/// Represents the statistical confidence interval for an individual optimized parameter of a mechanical constitutive model, including its property name.
/// </summary>
public sealed record MechanicalModelParameterConfidenceInterval : ParameterConfidenceInterval
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MechanicalModelParameterConfidenceInterval"/> record.
    /// </summary>
    /// <param name="parameterName">The exact property name of the constitutive model parameter.</param>
    /// <param name="parameterConfidenceInterval">The statistical confidence interval for the optimized model parameter.</param>
    public MechanicalModelParameterConfidenceInterval(string parameterName, ParameterConfidenceInterval parameterConfidenceInterval) : base(parameterConfidenceInterval)
    {
        ParameterName = parameterName;
    }

    /// <summary>
    /// Gets the exact property name of the constitutive model parameter.
    /// </summary>
    public string ParameterName { get; init; }
}
