using MelloSilveiraTools.Core.Pipelines.Models;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;

/// <summary>
/// Implements <see cref="IFunctionCurveFitter"/> for polynomial functions,
/// leveraging analytical least-squares fitting via the Vandermonde matrix and QR decomposition
/// with fallback to the configured <see cref="ICurveFitter"/> for non-linear box-constrained optimization.
/// </summary>
/// <param name="goodnessOfFitCalculator">Calculator used for residual sum of squares (<c>RSS</c>), total sum of squares (<c>TSS</c>), and coefficient of determination (<c>R²</c>).</param>
/// <param name="curveFitter">The underlying iterative curve fitting engine.</param>
public sealed class PolynomialCurveFitter(
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    ICurveFitter curveFitter) : IFunctionCurveFitter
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

    private CurveFitOutput? TryEvaluateAnalyticalSolution(MathematicalCurveFitInput input, double[] analyticalParameters, double[] diagonalInvJtJ)
    {
        if (input.Profile == CurveFitProfile.RuleConstrained || !AreWithinBounds(analyticalParameters, input.LowerBounds, input.UpperBounds))
            return null;

        if (input.ValidateParameters is not null && !input.ValidateParameters(analyticalParameters))
            return null;

        GoodnessOfFitMetrics metrics = goodnessOfFitCalculator.Calculate(
            input.DependentVariable,
            (parameters: analyticalParameters, xValues: input.IndependentVariable, zeroBased: input.ZeroBased),
            static (state, i) => EvaluatePolynomial(state.parameters, state.xValues[i], state.zeroBased),
            analyticalParameters.Length);

        if (input.TargetRSquared is not null && metrics.RSquared < input.TargetRSquared.Value)
            return null;

        ParameterConfidenceInterval[] rawIntervals = curveFitter.BuildConfidenceIntervals(analyticalParameters, diagonalInvJtJ, metrics.ResidualSumOfSquares, input.IndependentVariable.Length, input.ConfidenceLevel);
        IReadOnlyList<ParameterConfidenceInterval> confidenceIntervals = input.ZeroBased ? ShiftZeroBasedIntervals(rawIntervals, input.ConfidenceLevel) : rawIntervals;
        return new CurveFitOutput(confidenceIntervals, metrics, 1);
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

    private static List<ParameterConfidenceInterval> ShiftZeroBasedIntervals(IReadOnlyList<ParameterConfidenceInterval> intervals, double confidenceLevel)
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
