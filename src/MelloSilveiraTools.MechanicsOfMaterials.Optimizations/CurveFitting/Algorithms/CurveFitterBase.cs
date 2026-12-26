using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;

/// <summary>
/// Abstract base class for numerical curve fitting algorithms.
/// Provides core numerical methods for objective function evaluation, numerical gradient estimation,
/// Jacobian matrix computation, and coefficient of determination (R²).
/// </summary>
/// <param name="goodnessOfFitCalculator">Calculator used for residual sum of squares (<c>RSS</c>), total sum of squares (<c>TSS</c>), and coefficient of determination (<c>R²</c>).</param>
public abstract class CurveFitterBase(IGoodnessOfFitCalculator goodnessOfFitCalculator) : ICurveFitter
{
    /// <summary>
    /// Gets the goodness-of-fit calculator shared with derived curve fitters.
    /// </summary>
    protected IGoodnessOfFitCalculator GoodnessOfFitCalculator { get; } = goodnessOfFitCalculator;

    /// <summary>
    /// Computes the residual sum of squares (RSS) of the model for a given parameter vector.
    /// </summary>
    /// <param name="input">The curve fitting problem input definition.</param>
    /// <param name="currentParameters">The parameter vector to evaluate.</param>
    /// <returns>The residual sum of squares.</returns>
    protected double CalculateObjectiveFunction(CurveFitInput input, double[] currentParameters)
    {
        int varCount = input.IndependentVariables.Count;
        // Reuse a single input buffer across samples to avoid per-point LINQ/array allocations in hot optimizer loops.
        double[] buffer = new double[varCount];

        return GoodnessOfFitCalculator.CalculateResidualSumOfSquares(
            input.DependentVariable,
            (input, currentParameters, buffer, varCount),
            static (state, i) =>
            {
                for (int v = 0; v < state.varCount; v++)
                    state.buffer[v] = state.input.IndependentVariables[v].Span[i];

                return state.input.Calculate(state.currentParameters, state.buffer);
            });
    }

    /// <summary>
    /// Computes the numerical gradient of the objective function (Residual Sum of Squares)
    /// using central finite differences with a scale-adaptive step size.
    /// </summary>
    /// <param name="input">The curve fitting problem input definition.</param>
    /// <param name="currentParameters">The parameter vector at which the gradient is evaluated.</param>
    /// <returns>The gradient vector containing partial derivatives with respect to each parameter.</returns>
    protected double[] CalculateNumericalGradient(CurveFitInput input, double[] currentParameters)
    {
        int parameterCount = currentParameters.Length;
        double[] gradient = new double[parameterCount];
        double[] tempParams = (double[])currentParameters.Clone();

        for (int i = 0; i < parameterCount; i++)
        {
            double originalParam = currentParameters[i];
            (double forwardParam, double backwardParam, double span) = ResolveFiniteDifferenceStep(input, i, originalParam);
            if (span <= 0.0)
            {
                gradient[i] = 0.0;
                continue;
            }

            tempParams[i] = forwardParam;
            double forwardCost = CalculateObjectiveFunction(input, tempParams);

            tempParams[i] = backwardParam;
            double backwardCost = CalculateObjectiveFunction(input, tempParams);

            gradient[i] = (forwardCost - backwardCost) / span;
            tempParams[i] = originalParam;
        }

        return gradient;
    }

    /// <summary>
    /// Computes the numerical Jacobian matrix of the model function using central finite differences.
    /// Dimensions: N x P, where N is the number of data points and P is the number of parameters.
    /// </summary>
    /// <param name="input">The curve fitting problem input definition.</param>
    /// <param name="currentParameters">The parameter vector at which the Jacobian is evaluated.</param>
    /// <returns>A 2D array of size [N, P] representing partial derivatives of the model with respect to each parameter.</returns>
    protected double[,] CalculateNumericalJacobian(CurveFitInput input, double[] currentParameters)
    {
        int sampleCount = input.DependentVariable.Length;
        int parameterCount = currentParameters.Length;
        int varCount = input.IndependentVariables.Count;

        double[][] xValues = new double[sampleCount][];
        for (int i = 0; i < sampleCount; i++)
        {
            double[] x = new double[varCount];
            for (int v = 0; v < varCount; v++)
            {
                x[v] = input.IndependentVariables[v].Span[i];
            }

            xValues[i] = x;
        }

        double[,] jacobian = new double[sampleCount, parameterCount];
        double[] tempParams = (double[])currentParameters.Clone();

        for (int j = 0; j < parameterCount; j++)
        {
            double originalParam = tempParams[j];
            (double forwardParam, double backwardParam, double span) = ResolveFiniteDifferenceStep(input, j, originalParam);
            if (span <= 0.0)
                continue;

            tempParams[j] = forwardParam;
            double[] fForward = new double[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                fForward[i] = input.Calculate(tempParams, xValues[i]);
            }

            tempParams[j] = backwardParam;
            double[] fBackward = new double[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                fBackward[i] = input.Calculate(tempParams, xValues[i]);
            }

            for (int i = 0; i < sampleCount; i++)
            {
                jacobian[i, j] = (fForward[i] - fBackward[i]) / span;
            }

            tempParams[j] = originalParam;
        }

        return jacobian;
    }

    /// <inheritdoc />
    public abstract CurveFitOutput Fit(CurveFitInput input);

    /// <inheritdoc />
    public ParameterConfidenceInterval[] BuildConfidenceIntervals(double[] parameters, double[] diagonalInvJtJ, double residualSumOfSquares, int sampleCount, double confidenceLevel)
    {
        // Confidence interval equations (nonlinear least squares / Gauss-Newton covariance approximation):
        //   1. Degrees of freedom:      ν = n - k
        //   2. Residual variance:       s² = max(0, RSS / ν)
        //   3. Student-t quantile:      p = (1 + CL) / 2,  t_crit = F_t⁻¹(p; ν)
        //   4. Standard error:          SE(θⱼ) = √([(JᵀJ)⁻¹]ⱼⱼ · s²)
        //   5. Margin & interval:       MEⱼ = t_crit · SE(θⱼ),  CIⱼ = θⱼ ± MEⱼ
        int parameterCount = parameters.Length;
        int degreesOfFreedom = sampleCount - parameterCount;
        if (degreesOfFreedom <= 0 || sampleCount == 0)
            return CreateZeroWidthConfidenceIntervals(parameters, confidenceLevel);

        double rawSSquared = residualSumOfSquares / degreesOfFreedom;
        if (!double.IsFinite(rawSSquared))
            return CreateZeroWidthConfidenceIntervals(parameters, confidenceLevel);

        double sSquared = Math.Max(0.0, rawSSquared);
        double probability = (1.0 + confidenceLevel) * 0.5;
        double tCrit = CalculateStudentTCriticalValue(degreesOfFreedom, probability);
        if (!double.IsFinite(tCrit))
            return CreateZeroWidthConfidenceIntervals(parameters, confidenceLevel);

        ParameterConfidenceInterval[] intervals = new ParameterConfidenceInterval[parameterCount];
        for (int j = 0; j < parameterCount; j++)
        {
            double diag = diagonalInvJtJ[j];
            double standardError = 0.0;
            double marginOfError = 0.0;

            if (double.IsFinite(diag) && diag > 0.0)
            {
                double variance = diag * sSquared;
                if (double.IsFinite(variance) && variance > 0.0)
                {
                    double candidateStdError = Math.Sqrt(variance);
                    double candidateMargin = tCrit * candidateStdError;
                    if (double.IsFinite(candidateStdError) && double.IsFinite(candidateMargin))
                    {
                        standardError = candidateStdError;
                        marginOfError = candidateMargin;
                    }
                }
            }

            double value = parameters[j];
            intervals[j] = new ParameterConfidenceInterval(
                j,
                value,
                value - marginOfError,
                value + marginOfError,
                standardError,
                confidenceLevel);
        }

        return intervals;
    }

    /// <summary>
    /// Computes the inverse cumulative distribution function (quantile) of the Student-t distribution
    /// for the specified degrees of freedom and cumulative probability.
    /// </summary>
    /// <param name="degreesOfFreedom">Positive degrees of freedom (<c>n - k</c>).</param>
    /// <param name="probability">Upper cumulative probability (<c>(1 + confidenceLevel) / 2</c>).</param>
    /// <returns>The Student-t critical value.</returns>
    protected abstract double CalculateStudentTCriticalValue(int degreesOfFreedom, double probability);

    /// <summary>
    /// Creates zero-width confidence intervals centered at each parameter value when covariance or Student-t estimates are unavailable.
    /// </summary>
    /// <param name="parameters">Fitted parameter vector.</param>
    /// <param name="confidenceLevel">Desired confidence level.</param>
    /// <returns>Zero-width confidence intervals aligned with <paramref name="parameters"/>.</returns>
    protected static ParameterConfidenceInterval[] CreateZeroWidthConfidenceIntervals(double[] parameters, double confidenceLevel)
    {
        ParameterConfidenceInterval[] fallback = new ParameterConfidenceInterval[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            double value = parameters[i];
            fallback[i] = new ParameterConfidenceInterval(i, value, value, value, 0.0, confidenceLevel);
        }

        return fallback;
    }

    private static (double ForwardParam, double BackwardParam, double Span) ResolveFiniteDifferenceStep(CurveFitInput input, int parameterIndex, double originalParam)
    {
        double absParam = Math.Abs(originalParam);
        double scaledStep = 1e-4 * absParam;
        double h = Math.Max(1e-6, scaledStep);
        double lowerBound = parameterIndex < input.LowerBounds.Length ? input.LowerBounds[parameterIndex] : double.NegativeInfinity;
        double upperBound = parameterIndex < input.UpperBounds.Length ? input.UpperBounds[parameterIndex] : double.PositiveInfinity;

        double forwardParam = Math.Min(originalParam + h, upperBound);
        double backwardParam = Math.Max(originalParam - h, lowerBound);

        if (backwardParam >= originalParam && forwardParam > originalParam)
            backwardParam = originalParam;
        else if (forwardParam <= originalParam && backwardParam < originalParam)
            forwardParam = originalParam;

        return (forwardParam, backwardParam, forwardParam - backwardParam);
    }
}
