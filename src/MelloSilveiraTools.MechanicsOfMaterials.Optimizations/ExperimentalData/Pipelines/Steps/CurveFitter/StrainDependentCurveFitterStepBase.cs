using MelloSilveiraTools.Core.Pipelines.Models;
using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Shared base class for non-linear viscoelastic curve fitter steps whose material parameters vary as functions of strain
/// (such as Schapery Helmholtz functions and Modified Superposition Method modulus/rate functions).
/// </summary>
/// <param name="logger">The logger instance.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetSegments">Target segment types configured for fitting.</param>
/// <param name="functionFactory">Factory constructing mathematical functions from fitted coefficients.</param>
/// <param name="functionCurveFitterFactory">Factory resolving <see cref="IFunctionCurveFitter"/> instances by <see cref="FunctionType"/>.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public abstract class StrainDependentCurveFitterStepBase(
    ILogger logger,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    IReadOnlyList<SegmentType> targetSegments,
    FunctionFactory functionFactory,
    FunctionCurveFitterFactory functionCurveFitterFactory,
    double targetRSquared,
    double confidenceLevel = 0.95) : MechanicalModelCurveFitterStepBase(goodnessOfFitCalculator, targetSegments, targetRSquared, confidenceLevel)
{
    /// <summary>
    /// Gets the logger instance for diagnostic warnings during candidate fallback selection.
    /// </summary>
    protected ILogger Logger { get; } = logger;

    /// <summary>
    /// Fits the best continuous function (<see cref="FunctionType.Logarithmic"/>, <see cref="FunctionType.Exponential"/>,
    /// or fallback <see cref="FunctionType.Polynomial"/>) representing a parameter across multiple strain levels.
    /// </summary>
    protected (Function Function, double RSquared, double ResidualSumOfSquares, int Iterations, IReadOnlyList<ParameterConfidenceInterval> ConfidenceIntervals) FitStrainDependentFunction(
        double[] strain,
        double[] values)
    {
        if (strain.Length == 1)
        {
            ParameterConfidenceInterval constantParam = new(0, values[0], values[0], values[0], 0.0, ConfidenceLevel);
            return (new ConstantFunction(values[0], strain[0], strain[0]), 1.0, 0.0, 0, [constantParam]);
        }

        const int numberOfParameters = 2;
        MathematicalCurveFitInput baseInput = new()
        {
            NumberOfParameters = numberOfParameters,
            IndependentVariable = strain,
            DependentVariable = values,
            Profile = CurveFitProfile.Automatic,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        List<(FunctionType Type, CurveFitOutput Output)> candidates = [];

        IFunctionCurveFitter logarithmicCurveFitter = functionCurveFitterFactory.Create(FunctionType.Logarithmic);
        IFunctionCurveFitter exponentialCurveFitter = functionCurveFitterFactory.Create(FunctionType.Exponential);
        TryAddCandidate(candidates, FunctionType.Logarithmic, logarithmicCurveFitter.TryFit(baseInput with { ZeroBased = true }), TargetRSquared);
        TryAddCandidate(candidates, FunctionType.Exponential, exponentialCurveFitter.TryFit(baseInput), TargetRSquared);

        if (candidates.Count == 0)
        {
            IFunctionCurveFitter polynomialCurveFitter = functionCurveFitterFactory.Create(FunctionType.Polynomial);
            for (int parameterCount = 2; parameterCount <= strain.Length; parameterCount++)
            {
                SafeResult<CurveFitInput, CurveFitOutput> polynomialResult = polynomialCurveFitter.TryFit(baseInput with { NumberOfParameters = parameterCount });
                if (polynomialResult.Success)
                    candidates.Add((FunctionType.Polynomial, polynomialResult.Output!));
                else
                    Logger.LogWarning("It was not possible to fit the strain-dependent variable to a polynomial function with {Count} parameters. Result: {@Result}", parameterCount, polynomialResult);
            }
        }

        if (candidates.Count == 0)
            throw new InvalidOperationException("All mathematical function curve fits failed.");

        (FunctionType bestType, CurveFitOutput bestOutput) = candidates.OrderBy(static o => o.Output.ResidualSumOfSquares).First();
        Function fitted = functionFactory.Create(bestType, strain[0], strain[^1], bestOutput.OptimizedParameters);
        return (fitted, bestOutput.RSquared, bestOutput.ResidualSumOfSquares, bestOutput.Iterations, bestOutput.ConfidenceIntervals);
    }

    /// <summary>
    /// Fits a <see cref="PolynomialFunction"/> representing a strain-dependent parameter across multiple strain levels.
    /// </summary>
    protected (PolynomialFunction Function, double RSquared, double ResidualSumOfSquares, int Iterations, IReadOnlyList<ParameterConfidenceInterval> ConfidenceIntervals) FitStrainPolynomial(
        double[] strain,
        double[] values)
    {
        if (strain.Length == 1)
        {
            ParameterConfidenceInterval constantParam = new(0, values[0], values[0], values[0], 0.0, ConfidenceLevel);
            return (new PolynomialFunction([values[0]], strain[0], strain[0]), 1.0, 0.0, 0, [constantParam]);
        }

        MathematicalCurveFitInput baseInput = new()
        {
            NumberOfParameters = 1,
            IndependentVariable = strain,
            DependentVariable = values,
            Profile = CurveFitProfile.Automatic,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        IFunctionCurveFitter polynomialCurveFitter = functionCurveFitterFactory.Create(FunctionType.Polynomial);
        List<CurveFitOutput> candidates = [];
        int maxParameters = strain.Length;
        for (int parameterCount = 1; parameterCount <= maxParameters; parameterCount++)
        {
            SafeResult<CurveFitInput, CurveFitOutput> polynomialResult = polynomialCurveFitter.TryFit(baseInput with { NumberOfParameters = parameterCount });
            if (polynomialResult.Success)
                candidates.Add(polynomialResult.Output!);
            else
                Logger.LogWarning("It was not possible to fit the polynomial function with {Count} parameters. Result: {@Result}", parameterCount, polynomialResult);
        }

        if (candidates.Count == 0)
            throw new InvalidOperationException("All polynomial function curve fits failed.");

        CurveFitOutput bestOutput = candidates.OrderBy(static o => o.ResidualSumOfSquares).First();
        PolynomialFunction function = new(bestOutput.OptimizedParameters, strain[0], strain[^1]);
        return (function, bestOutput.RSquared, bestOutput.ResidualSumOfSquares, bestOutput.Iterations, bestOutput.ConfidenceIntervals);
    }

    private static void TryAddCandidate(
        List<(FunctionType Type, CurveFitOutput Output)> candidates,
        FunctionType functionType,
        SafeResult<CurveFitInput, CurveFitOutput> fitResult,
        double? minimumRSquared = null)
    {
        if (fitResult.Success && (minimumRSquared is null || fitResult.Output!.RSquared >= minimumRSquared.Value))
        {
            candidates.Add((functionType, fitResult.Output!));
        }
    }
}
