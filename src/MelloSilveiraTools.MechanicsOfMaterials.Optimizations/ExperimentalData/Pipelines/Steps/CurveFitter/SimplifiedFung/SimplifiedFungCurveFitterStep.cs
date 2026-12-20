using MelloSilveiraTools.Mathematics.Expressions;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.SimplifiedFung;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.SimplifiedFung;

/// <summary>
/// Curve fitting pipeline step for the Simplified Fung quasi-linear viscoelastic (QLV) model
/// across <c>[Ramp, Relaxation]</c>, <c>[Ramp, Relaxation, Descent]</c>, and <c>[Ramp, Relaxation, Descent, Recovery]</c> cycles (where <c>Recovery</c> is optional).
/// Parameterizes the normalized Prony series with <c>c₀ = 1 - (A₁ + A₂ + A₃)</c> so <c>G(0) = 1</c> identically.
/// </summary>
/// <param name="mechanicalModelCalculator">The calculator for Simplified Fung viscoelastic constitutive calculations.</param>
/// <param name="curveFitter">The optimization engine for non-linear regression.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public sealed class SimplifiedFungCurveFitterStep(
    ISimplifiedFungModelCalculator mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    double targetRSquared,
    double confidenceLevel = 0.95)
    : QuasiLinearCurveFitterStepBase<SimplifiedFungConstitutiveParameters, PronySeries>(mechanicalModelCalculator, curveFitter, goodnessOfFitCalculator, targetRSquared, confidenceLevel)
{
    // 6-parameter stick-breaking layout: [u₁, b₁, u₂, b₂, u₃, b₃] representing
    // G(t) = c₀ + A₁·e^(b₁t) + A₂·e^(b₂t) + A₃·e^(b₃t) with c₀ + A₁ + A₂ + A₃ = 1.
    // Box bounds uᵢ ∈ [1e-4, 0.99] and bᵢ < 0 preserve c₀, Aᵢ > 0 (complete monotonicity) while
    // phenomenological decay-rate partitions (slow/medium/fast) prevent exponential mode swapping.
    // Initial guess [0.2, -0.002, 0.1875, -0.04, 3/13, -0.8] maps to [c₀=0.5, A₁=0.2, A₂=0.15, A₃=0.15] (τ = [500, 25, 1.25] s).
    private static readonly double[] RelaxationLowerBounds = [1e-4, -0.015, 1e-4, -0.25, 1e-4, -100.0];
    private static readonly double[] RelaxationUpperBounds = [0.99, -1e-6, 0.99, -0.015, 0.99, -0.25];
    private static readonly double[] RelaxationInitialParameters = [0.2, -0.002, 0.1875, -0.04, 3 / 13, -0.8];

    /// <inheritdoc />
    protected override string MechanicalModelName => nameof(MechanicalModel.SimplifiedFung);

    /// <inheritdoc />
    protected override double[] GetRelaxationLowerBounds() => RelaxationLowerBounds;

    /// <inheritdoc />
    protected override double[] GetRelaxationUpperBounds() => RelaxationUpperBounds;

    /// <inheritdoc />
    protected override double[] EstimateInitialRelaxationParameters(CurveSegment relaxation) => RelaxationInitialParameters;

    /// <inheritdoc />
    protected override PronySeries CreateReducedRelaxationFunction(IReadOnlyList<double> relaxationValues)
    {
        double u1 = relaxationValues[0];
        double b1 = relaxationValues[1];
        double u2 = relaxationValues[2];
        double b2 = relaxationValues[3];
        double u3 = relaxationValues[4];
        double b3 = relaxationValues[5];

        // Stick-breaking reparameterization eliminates gauge collinearity (A, G) → (A/α, αG)
        // in σ(t) = ∫ G(t-τ)(dTᵉ/dε)ε̇ dτ by enforcing G(0) = 1 identically under pure box constraints
        // (reducing 7 → 6 optimizer variables and avoiding coupled simplex violations where sum != 1).
        double oneMinusU1 = 1.0 - u1;
        double oneMinusU2 = 1.0 - u2;
        double oneMinusU3 = 1.0 - u3;

        double a1 = u1;
        double a2 = oneMinusU1 * u2;
        double a3 = oneMinusU1 * oneMinusU2 * u3;

        // Clamp c₀ >= 0 only for floating-point rounding safety; uᵢ <= 0.99 keeps c₀ >= 1e-6.
        double independentParameter = Math.Max(0.0, oneMinusU1 * oneMinusU2 * oneMinusU3);
        return new PronySeries(independentParameter, [a1, b1, a2, b2, a3, b3]);
    }

    /// <inheritdoc />
    protected override SimplifiedFungConstitutiveParameters CreateConstitutiveParameters(double elasticStressConstant, double elasticPowerConstant, PronySeries reducedRelaxationFunction) => new(elasticStressConstant, elasticPowerConstant, reducedRelaxationFunction);

    /// <inheritdoc />
    protected override IReadOnlyList<MechanicalModelParameterConfidenceInterval> BuildRelaxationConfidenceIntervals(IReadOnlyList<ParameterConfidenceInterval> rawConfidenceIntervals, int startIndex)
    {
        ParameterConfidenceInterval u1Ci = rawConfidenceIntervals[startIndex];
        ParameterConfidenceInterval b1Ci = rawConfidenceIntervals[startIndex + 1];
        ParameterConfidenceInterval u2Ci = rawConfidenceIntervals[startIndex + 2];
        ParameterConfidenceInterval b2Ci = rawConfidenceIntervals[startIndex + 3];
        ParameterConfidenceInterval u3Ci = rawConfidenceIntervals[startIndex + 4];
        ParameterConfidenceInterval b3Ci = rawConfidenceIntervals[startIndex + 5];

        double u1 = u1Ci.Value;
        double u2 = u2Ci.Value;
        double u3 = u3Ci.Value;
        double oneMinusU1 = 1.0 - u1;
        double oneMinusU2 = 1.0 - u2;
        double oneMinusU3 = 1.0 - u3;

        double a1Value = u1;
        double a2Value = oneMinusU1 * u2;
        double a3Value = oneMinusU1 * oneMinusU2 * u3;
        double independentValue = Math.Max(0.0, oneMinusU1 * oneMinusU2 * oneMinusU3);

        double se1 = u1Ci.StandardError;
        double se2 = u2Ci.StandardError;
        double se3 = u3Ci.StandardError;

        // Reconstruct standard errors for (A₂, A₃, c₀) via first-order diagonal delta propagation.
        // Off-diagonal Cov(uᵢ, uⱼ) terms are unavailable here and omitted, so the resulting
        // coupled Wald intervals are approximate and clamped to [0, 1] in CreateUnitConfidenceInterval.
        double a2StdError = Math.Sqrt(
            (u2 * se1 * u2 * se1) +
            (oneMinusU1 * se2 * oneMinusU1 * se2));
        double a3StdError = Math.Sqrt(
            (oneMinusU2 * u3 * se1 * oneMinusU2 * u3 * se1) +
            (oneMinusU1 * u3 * se2 * oneMinusU1 * u3 * se2) +
            (oneMinusU1 * oneMinusU2 * se3 * oneMinusU1 * oneMinusU2 * se3));
        double independentStdError = Math.Sqrt(
            (oneMinusU2 * oneMinusU3 * se1 * oneMinusU2 * oneMinusU3 * se1) +
            (oneMinusU1 * oneMinusU3 * se2 * oneMinusU1 * oneMinusU3 * se2) +
            (oneMinusU1 * oneMinusU2 * se3 * oneMinusU1 * oneMinusU2 * se3));

        double tCrit = ResolveStudentTCriticalValue(rawConfidenceIntervals);
        ParameterConfidenceInterval independentCi = CreateUnitConfidenceInterval(independentValue, independentStdError, tCrit, ConfidenceLevel);
        ParameterConfidenceInterval a1Ci = CreateUnitConfidenceInterval(a1Value, se1, tCrit, ConfidenceLevel);
        ParameterConfidenceInterval a2Ci = CreateUnitConfidenceInterval(a2Value, a2StdError, tCrit, ConfidenceLevel);
        ParameterConfidenceInterval a3Ci = CreateUnitConfidenceInterval(a3Value, a3StdError, tCrit, ConfidenceLevel);

        return
        [
            new(independentCi, nameof(PronySeries.IndependentParameter)),
            new(a1Ci, $"{nameof(PronySeries.IteratorCoefficients)}_0"),
            new(b1Ci, $"{nameof(PronySeries.IteratorCoefficients)}_1"),
            new(a2Ci, $"{nameof(PronySeries.IteratorCoefficients)}_2"),
            new(b2Ci, $"{nameof(PronySeries.IteratorCoefficients)}_3"),
            new(a3Ci, $"{nameof(PronySeries.IteratorCoefficients)}_4"),
            new(b3Ci, $"{nameof(PronySeries.IteratorCoefficients)}_5")
        ];
    }

    private static ParameterConfidenceInterval CreateUnitConfidenceInterval(double value, double standardError, double tCrit, double confidenceLevel)
    {
        double clampedValue = Math.Clamp(value, 0.0, 1.0);
        if (!double.IsFinite(standardError) || standardError <= 0.0 || !double.IsFinite(tCrit) || tCrit <= 0.0)
            return new(0, clampedValue, clampedValue, clampedValue, 0.0, confidenceLevel);

        double margin = tCrit * standardError;
        if (!double.IsFinite(margin))
            return new(0, clampedValue, clampedValue, clampedValue, 0.0, confidenceLevel);

        double lowerBound = Math.Max(0.0, clampedValue - margin);
        double upperBound = Math.Min(1.0, clampedValue + margin);
        return new(0, clampedValue, lowerBound, upperBound, standardError, confidenceLevel);
    }
}
