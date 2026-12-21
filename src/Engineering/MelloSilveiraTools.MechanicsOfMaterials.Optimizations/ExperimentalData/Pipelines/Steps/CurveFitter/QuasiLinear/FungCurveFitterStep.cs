using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.Fung;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.QuasiLinear;

/// <summary>
/// Step for classic Fung quasi-linear viscoelastic (QLV) curve fitting across <c>[Ramp, Relaxation]</c>,
/// <c>[Ramp, Relaxation, Descent]</c>, and <c>[Ramp, Relaxation, Descent, Recovery]</c> cycles (where <c>Recovery</c> is optional).
/// </summary>
/// <param name="mechanicalModelCalculator">The calculator for Fung viscoelastic constitutive calculations.</param>
/// <param name="curveFitter">The optimization engine for non-linear regression.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public sealed class FungCurveFitterStep(
    IFungModelCalculator mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    double targetRSquared,
    double confidenceLevel = 0.95)
    : QuasiLinearCurveFitterStepBase<FungConstitutiveParameters, ReducedRelaxationFunction>(mechanicalModelCalculator, curveFitter, goodnessOfFitCalculator, targetRSquared, confidenceLevel)
{
    // Continuous QLV spectrum S(τ) = c / τ for τ₁ <= τ <= τ₂ (Fung, 1993, Sec. 7.6.5, pp. 285–286, Eq. 34).
    // Fallback initial guesses represent typical collagenous soft-tissue orders of magnitude when R² < 0.85.
    private const double DefaultC = 0.1;
    private const double DefaultFastRelaxationTime = 0.01;
    private const double DefaultSlowRelaxationTime = 1000.0;
    private const double MinimumLogarithmicRSquared = 0.85;

    // Physical optimization bounds keeping τ₁ << τ₂ across collagenous dissipation and long-term equilibrium scales.
    private const double MinC = 1e-4;
    private const double MaxC = 2.0;
    private const double MinFastRelaxationTime = 1e-4;
    private const double MaxFastRelaxationTime = 1.0;
    private const double MinSlowRelaxationTime = 10.0;
    private const double MaxSlowRelaxationTime = 1e6;

    // Soft-tissue relaxation tests terminate before reaching asymptotic τ₂ to prevent specimen degradation;
    // initializing τ₂⁰ >= 3 * t_max places the long-term cutoff outside the observed experimental window.
    private const double UnobservedEquilibriumTimeMultiplier = 3.0;
    private const int MinimumInputLength = 3;
    private const int MinimumValidPoints = 2;

    private static readonly double[] RelaxationLowerBounds = [MinC, MinFastRelaxationTime, MinSlowRelaxationTime];
    private static readonly double[] RelaxationUpperBounds = [MaxC, MaxFastRelaxationTime, MaxSlowRelaxationTime];
    private static readonly double[] DefaultInitialParameters = [DefaultC, DefaultFastRelaxationTime, DefaultSlowRelaxationTime];

    /// <inheritdoc />
    protected override string MechanicalModelName => nameof(MechanicalModel.Fung);

    /// <inheritdoc />
    protected override double[] GetRelaxationLowerBounds() => RelaxationLowerBounds;

    /// <inheritdoc />
    protected override double[] GetRelaxationUpperBounds() => RelaxationUpperBounds;

    /// <inheritdoc />
    protected override double[] EstimateInitialRelaxationParameters(CurveSegment relaxation)
    {
        double[] timePoints = relaxation.TimePoints;
        double[] stress = relaxation.ExperimentalStress;
        if (timePoints.Length != stress.Length || timePoints.Length < MinimumInputLength)
            return DefaultInitialParameters;

        double tolerance = MathematicConstants.Tolerance;
        double timeOrigin = timePoints[0];
        double stressScale = stress[0];
        if (stressScale <= tolerance)
            return DefaultInitialParameters;

        // Normalize relaxation to (t - t₀, σ/σ₀) and keep strictly positive points for ln(t) regression.
        double invScale = 1.0 / stressScale;
        int validCount = 0;
        double maxTime = 0.0;
        double sumX = 0.0;
        double sumY = 0.0;

        for (int i = 0; i < timePoints.Length; i++)
        {
            double t = timePoints[i] - timeOrigin;
            double g = stress[i] * invScale;
            if (t <= tolerance || g <= tolerance)
                continue;

            validCount++;
            if (t > maxTime)
                maxTime = t;

            double logTime = Math.Log(t);
            sumX += logTime;
            sumY += g;
        }

        if (validCount < MinimumValidPoints)
            return DefaultInitialParameters;

        // Centered two-pass OLS regression avoids catastrophic cancellation in semi-log time:
        // G(t) = A - S * ln(t), where S = -dG/d(ln t) = c / [1 + c * ln(τ₂/τ₁)] > 0 (Fung, 1993, Sec. 7.6.5, p. 286, Eq. 38).
        double meanX = sumX / validCount;
        double meanY = sumY / validCount;
        double sumCrossDiff = 0.0;
        double sumSquareDiffX = 0.0;
        double sumSquareDiffY = 0.0;

        for (int i = 0; i < timePoints.Length; i++)
        {
            double t = timePoints[i] - timeOrigin;
            double g = stress[i] * invScale;
            if (t <= tolerance || g <= tolerance)
                continue;

            double logTime = Math.Log(t);
            double diffX = logTime - meanX;
            double diffY = g - meanY;
            sumCrossDiff += diffX * diffY;
            sumSquareDiffX += diffX * diffX;
            sumSquareDiffY += diffY * diffY;
        }

        if (sumSquareDiffX <= tolerance)
            return DefaultInitialParameters;

        double slope = -sumCrossDiff / sumSquareDiffX;
        if (slope <= tolerance)
            return DefaultInitialParameters;

        double rSquared = 0.0;
        if (sumSquareDiffY > tolerance)
        {
            double rawRSquared = (sumCrossDiff * sumCrossDiff) / (sumSquareDiffX * sumSquareDiffY);
            rSquared = Math.Clamp(rawRSquared, 0.0, 1.0);
        }

        if (rSquared < MinimumLogarithmicRSquared)
            return DefaultInitialParameters;

        // Fung (1993, Sec. 7.6.5, p. 286, Eqs. 37–38) gives G(t) ≈ [1 - c·γ - c·ln(t/τ₂)] / [1 + c·ln(τ₂/τ₁)]
        // for τ₁ << t << τ₂. Using 1 + c·ln(τ₂/τ₁) + c·ln(τ₁) = 1 + c·ln(τ₂), this simplifies identically to
        // G(t) ≈ 1 - S·γ - S·ln(t/τ₁) = A - S·ln(t), isolating ln(τ₁) = (A - 1)/S + γ independently of τ₂.
        double intercept = meanY + (slope * meanX);
        double lnTau1 = ((intercept - 1.0) / slope) + MathematicConstants.EulerMascheroniConstant;
        double estimatedTau1 = Math.Exp(lnTau1);
        double fastRelaxationTime = Math.Clamp(estimatedTau1, MinFastRelaxationTime, MaxFastRelaxationTime);

        // Anchor unobserved slow cutoff τ₂⁰ beyond test duration, then invert S = c / [1 + c·ln(τ₂⁰/τ₁)] for c⁰
        // (falling back to DefaultC if S·ln(τ₂⁰/τ₁) >= 1 due to noise or finite-ramp peak attenuation).
        double unobservedTau2 = UnobservedEquilibriumTimeMultiplier * maxTime;
        double estimatedTau2 = Math.Max(DefaultSlowRelaxationTime, unobservedTau2);
        double slowRelaxationTime = Math.Clamp(estimatedTau2, MinSlowRelaxationTime, MaxSlowRelaxationTime);

        double logTauRatio = Math.Log(slowRelaxationTime / fastRelaxationTime);
        double denominator = 1.0 - (slope * logTauRatio);
        double initialC = DefaultC;
        if (denominator > tolerance)
        {
            double rawC = slope / denominator;
            initialC = Math.Clamp(rawC, MinC, MaxC);
        }

        return [initialC, fastRelaxationTime, slowRelaxationTime];
    }

    /// <inheritdoc />
    protected override ReducedRelaxationFunction CreateReducedRelaxationFunction(IReadOnlyList<double> relaxationValues) => new(relaxationValues[0], relaxationValues[1], relaxationValues[2]);

    /// <inheritdoc />
    protected override FungConstitutiveParameters CreateConstitutiveParameters(double elasticStressConstant, double elasticPowerConstant, ReducedRelaxationFunction reducedRelaxationFunction) => new(elasticStressConstant, elasticPowerConstant, reducedRelaxationFunction);

    /// <inheritdoc />
    protected override IReadOnlyList<MechanicalModelParameterConfidenceInterval> BuildRelaxationConfidenceIntervals(IReadOnlyList<ParameterConfidenceInterval> rawConfidenceIntervals, int startIndex) =>
    [
        new(rawConfidenceIntervals[startIndex], nameof(ReducedRelaxationFunction.RelaxationStiffness)),
        new(rawConfidenceIntervals[startIndex + 1], nameof(ReducedRelaxationFunction.FastRelaxationTime)),
        new(rawConfidenceIntervals[startIndex + 2], nameof(ReducedRelaxationFunction.SlowRelaxationTime))
    ];
}
