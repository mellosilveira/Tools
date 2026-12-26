using MathNet.Numerics.Distributions;
using MathNet.Numerics.LinearAlgebra;
using MathNet.Numerics.LinearAlgebra.Double;
using MathNet.Numerics.Optimization;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;

/// <summary>
/// Numerical curve fitting solver utilizing the MathNet.Numerics library.
/// Executes two-stage optimization (unconstrained BFGS followed by Nelder-Mead simplex local search)
/// and calculates parameter confidence intervals via MathNet linear algebra and Student-t distribution routines.
/// </summary>
/// <param name="goodnessOfFitCalculator">Calculator used for total sum of squares (<c>TSS</c>) and coefficient of determination (<c>R²</c>).</param>
public class MathNetCurveFitter(IGoodnessOfFitCalculator goodnessOfFitCalculator) : CurveFitterBase(goodnessOfFitCalculator)
{
    /// <inheritdoc />
    public override CurveFitOutput Fit(CurveFitInput input)
    {
        IObjectiveFunction objectiveFunction = ObjectiveFunction.Gradient(
            vector => CalculateObjectiveFunction(input, [.. vector]),
            vector => DenseVector.OfArray(CalculateNumericalGradient(input, [.. vector]))
        );

        DenseVector initialGuess = DenseVector.OfArray(input.InitialParameters);

        // Stage 1: Unconstrained BFGS to find approximate minimum
        BfgsMinimizer solverBfgs = new(input.Tolerance, input.Tolerance, input.Tolerance, input.MaxIterations);
        MinimizationResult resultBfgs = solverBfgs.FindMinimum(objectiveFunction, initialGuess);

        // Stage 2: Nelder-Mead simplex search starting from the BFGS minimizing point
        IObjectiveFunction unconstrainedObjectiveFunction = ObjectiveFunction.Value(
            vector => CalculateObjectiveFunction(input, [.. vector])
        );
        NelderMeadSimplex solverNelderMead = new(input.Tolerance, input.MaxIterations);
        MinimizationResult finalResult = solverNelderMead.FindMinimum(unconstrainedObjectiveFunction, resultBfgs.MinimizingPoint);

        double[] finalParameters = [.. finalResult.MinimizingPoint];
        double residualSumOfSquares = finalResult.FunctionInfoAtMinimum.Value;
        GoodnessOfFitMetrics metrics = GoodnessOfFitCalculator.CalculateFromResidualSumOfSquares(residualSumOfSquares, input.DependentVariable, finalParameters.Length);
        ParameterConfidenceInterval[] confidenceIntervals = CalculateConfidenceIntervals(input, finalParameters, residualSumOfSquares);

        return new CurveFitOutput(confidenceIntervals, metrics, finalResult.Iterations);
    }

    /// <inheritdoc />
    protected override double CalculateStudentTCriticalValue(int degreesOfFreedom, double probability) => StudentT.InvCDF(0.0, 1.0, degreesOfFreedom, probability);

    /// <summary>
    /// Computes statistical parameter confidence intervals using MathNet matrix operations and the shared base builder.
    /// </summary>
    private ParameterConfidenceInterval[] CalculateConfidenceIntervals(CurveFitInput input, double[] optimizedParameters, double residualSumOfSquares)
    {
        int parameterCount = optimizedParameters.Length;
        int sampleCount = input.DependentVariable.Length;
        int degreesOfFreedom = sampleCount - parameterCount;
        double confidenceLevel = input.ConfidenceLevel;

        if (degreesOfFreedom <= 0 || sampleCount == 0)
            return CreateZeroWidthConfidenceIntervals(optimizedParameters, confidenceLevel);

        double[,] jacobian = CalculateNumericalJacobian(input, optimizedParameters);
        Matrix<double> jMatrix = DenseMatrix.OfArray(jacobian);
        Matrix<double> jtj = jMatrix.TransposeThisAndMultiply(jMatrix);
        Matrix<double> jtjInv = jtj.PseudoInverse();

        double[] diagonalInvJtJ = new double[parameterCount];
        for (int j = 0; j < parameterCount; j++)
            diagonalInvJtJ[j] = jtjInv[j, j];

        return BuildConfidenceIntervals(optimizedParameters, diagonalInvJtJ, residualSumOfSquares, sampleCount, confidenceLevel);
    }
}
