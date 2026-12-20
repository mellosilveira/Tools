using MelloSilveiraTools.Core.Pipelines.Models;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;

/// <summary>
/// Implements <see cref="IFunctionCurveFitter"/> for polynomial functions,
/// leveraging analytical least-squares fitting via the Vandermonde matrix and QR decomposition
/// with fallback to the configured <see cref="ICurveFitter"/> for non-linear box-constrained optimization.
/// </summary>
/// <param name="curveFitter">The underlying iterative curve fitting engine.</param>
public sealed class PolynomialCurveFitter(ICurveFitter curveFitter) : IFunctionCurveFitter
{
    /// <inheritdoc/>
    public SafeResult<CurveFitInput, CurveFitOutput> TryFit(MathematicalCurveFitInput input)
    {
        CurveFitInput? fitInput = null;
        try
        {
            if (input.NumberOfParameters > input.IndependentVariable.Length)
                throw new ArgumentException("The number of constants to calculate cannot be greater than the number of points.");

            // 1. Analytical least-squares estimation via Vandermonde Matrix
            double tolerance = Math.Min(input.Tolerance, MathematicConstants.Tolerance);
            (double[] Parameters, double[] DiagonalInvJtJ)? vandermondeFit = input.InitialParameters is null
                ? VandermondeLeastSquares.Fit(input.IndependentVariable, input.DependentVariable, input.NumberOfParameters, input.ZeroBased, tolerance)
                : null;

            // 2. Analytical shortcut evaluation
            if (vandermondeFit is (double[] analyticalParameters, double[] diagonalInvJtJ))
            {
                CurveFitOutput? analyticalOutput = TryEvaluateAnalyticalSolution(input, analyticalParameters, diagonalInvJtJ);
                if (analyticalOutput is not null)
                    return analyticalOutput;
            }

            // 3. Fallback to iterative optimization initialized with analytical Vandermonde parameters when available
            fitInput = new()
            {
                IndependentVariables = [input.IndependentVariable],
                DependentVariable = input.DependentVariable,
                Calculate = (p, xValues) => EvaluatePolynomial(p, xValues[0], input.ZeroBased),
                LowerBounds = input.LowerBounds ?? CreateFilledArray(input.NumberOfParameters, double.NegativeInfinity),
                UpperBounds = input.UpperBounds ?? CreateFilledArray(input.NumberOfParameters, double.PositiveInfinity),
                InitialParameters = input.InitialParameters ?? vandermondeFit?.Parameters ?? CreateFilledArray(input.NumberOfParameters, 1.0),
                MaxIterations = input.MaxIterations,
                Tolerance = input.Tolerance,
                Profile = input.Profile,
                ValidateParameters = input.ValidateParameters,
                TargetRSquared = input.TargetRSquared,
                ConfidenceLevel = input.ConfidenceLevel
            };

            CurveFitOutput output = curveFitter.Fit(fitInput);
            return input.ZeroBased
                ? output with { ConfidenceIntervals = ShiftZeroBasedIntervals(output.ConfidenceIntervals, input.ConfidenceLevel) }
                : output;
        }
        catch (Exception ex)
        {
            return (nameof(PolynomialCurveFitter), fitInput, ex);
        }
    }

    private static CurveFitOutput? TryEvaluateAnalyticalSolution(MathematicalCurveFitInput input, double[] analyticalParameters, double[] diagonalInvJtJ)
    {
        if (input.Profile == CurveFitProfile.RuleConstrained || !AreWithinBounds(analyticalParameters, input.LowerBounds, input.UpperBounds))
            return null;

        if (input.ValidateParameters is not null && !input.ValidateParameters(analyticalParameters))
            return null;

        (double residualSumOfSquares, double rSquared) = ComputeGoodnessOfFit(input, analyticalParameters);
        if (input.TargetRSquared is not null && rSquared < input.TargetRSquared.Value)
            return null;

        List<ParameterConfidenceInterval> confidenceIntervals = BuildConfidenceIntervals(
            analyticalParameters,
            diagonalInvJtJ,
            residualSumOfSquares,
            input.IndependentVariable.Length,
            input.ConfidenceLevel,
            input.ZeroBased);

        return new CurveFitOutput(confidenceIntervals, residualSumOfSquares, rSquared, 1);
    }

    private static bool AreWithinBounds(double[] parameters, double[]? lowerBounds, double[]? upperBounds)
    {
        for (int i = 0; i < parameters.Length; i++)
        {
            double value = parameters[i];
            if ((lowerBounds is not null && value < lowerBounds[i]) || (upperBounds is not null && value > upperBounds[i]))
                return false;
        }

        return true;
    }

    private static (double ResidualSumOfSquares, double RSquared) ComputeGoodnessOfFit(MathematicalCurveFitInput input, double[] parameters)
    {
        int n = input.IndependentVariable.Length;
        double residualSumOfSquares = 0.0;
        double sumY = 0.0;
        for (int i = 0; i < n; i++)
        {
            double y = input.DependentVariable[i];
            sumY += y;
            double predicted = EvaluatePolynomial(parameters, input.IndependentVariable[i], input.ZeroBased);
            double diff = y - predicted;
            residualSumOfSquares += diff * diff;
        }

        double meanY = sumY / n;
        double tss = 0.0;
        for (int i = 0; i < n; i++)
        {
            double diff = input.DependentVariable[i] - meanY;
            tss += diff * diff;
        }

        double rSquared = tss > input.Tolerance
            ? Math.Max(0.0, 1.0 - (residualSumOfSquares / tss))
            : (residualSumOfSquares <= input.Tolerance ? 1.0 : 0.0);

        return (residualSumOfSquares, rSquared);
    }

    private static List<ParameterConfidenceInterval> BuildConfidenceIntervals(double[] parameters, double[] diagonalInvJtJ, double residualSumOfSquares, int sampleCount, double confidenceLevel, bool zeroBased)
    {
        int m = parameters.Length;
        int degreesOfFreedom = sampleCount - m;
        bool hasStats = degreesOfFreedom > 0;
        double sSquared = hasStats ? Math.Max(0.0, residualSumOfSquares / degreesOfFreedom) : 0.0;
        double tCrit = hasStats
            ? MathNet.Numerics.Distributions.StudentT.InvCDF(0.0, 1.0, degreesOfFreedom, (1.0 + confidenceLevel) * 0.5)
            : 0.0;

        int indexOffset = zeroBased ? 1 : 0;
        List<ParameterConfidenceInterval> intervals = new(m + indexOffset);
        if (zeroBased)
            intervals.Add(new ParameterConfidenceInterval(0, 0.0, 0.0, 0.0, 0.0, confidenceLevel));

        for (int j = 0; j < m; j++)
        {
            double standardError = hasStats ? Math.Sqrt(Math.Max(0.0, diagonalInvJtJ[j] * sSquared)) : 0.0;
            double marginOfError = tCrit * standardError;
            double value = parameters[j];
            intervals.Add(new ParameterConfidenceInterval(j + indexOffset, value, value - marginOfError, value + marginOfError, standardError, confidenceLevel));
        }

        return intervals;
    }

    private static List<ParameterConfidenceInterval> ShiftZeroBasedIntervals(
        IReadOnlyList<ParameterConfidenceInterval> intervals,
        double confidenceLevel)
    {
        List<ParameterConfidenceInterval> shifted = new(intervals.Count + 1)
        {
            new ParameterConfidenceInterval(0, 0.0, 0.0, 0.0, 0.0, confidenceLevel)
        };

        for (int i = 0; i < intervals.Count; i++)
            shifted.Add(intervals[i] with { Index = i + 1 });

        return shifted;
    }

    private static double EvaluatePolynomial(double[] coefficients, double x, bool zeroBased)
    {
        double value = coefficients[^1];
        for (int i = coefficients.Length - 2; i >= 0; i--)
            value = (value * x) + coefficients[i];

        return zeroBased ? value * x : value;
    }

    private static double[] CreateFilledArray(int length, double value)
    {
        double[] array = new double[length];
        Array.Fill(array, value);
        return array;
    }
}
