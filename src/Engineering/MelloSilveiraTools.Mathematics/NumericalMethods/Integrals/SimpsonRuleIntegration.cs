using MelloSilveiraTools.Mathematics.Models.NumericalMethods;

namespace MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;

/// <summary>
/// Numerical integration using Simpson's quadrature rules:
/// composite 1/3 rule when divisions are even, composite 3/8 rule when divisible by 3,
/// and 1/3 rule with halved step (doubled divisions) as fallback.
/// </summary>
public class SimpsonRuleIntegration : IIntegration
{
    /// <inheritdoc/>
    public double Calculate<TState>(TState state, Func<TState, double, double> equation, IntegralInput integralInput)
    {
        double span = integralInput.FinalPoint - integralInput.InitialPoint;
        if (span <= 0.0)
            return 0.0;

        double rawDivisions = Math.Ceiling(span / integralInput.Step);
        int divisions = Math.Max(1, (int)rawDivisions);
        double actualStep = span / divisions;

        (double step, int numberOfDivisions, Func<int, int, int> integralFactorFunc, double simpsonRuleFactor) = divisions % 2 == 0
            ? (actualStep, divisions, (Func<int, int, int>)GetOneThirdFactor, 1.0 / 3.0)
            : divisions % 3 == 0
                ? (actualStep, divisions, GetThreeEighthsFactor, 3.0 / 8.0)
                : (actualStep / 2.0, divisions * 2, GetOneThirdFactor, 1.0 / 3.0);

        double sum = 0;
        for (int i = 0; i <= numberOfDivisions; i++)
        {
            double coordinate = i == numberOfDivisions ? integralInput.FinalPoint : integralInput.InitialPoint + (i * step);
            double equationValue = equation(state, coordinate);
            if (equationValue == 0)
                continue;

            sum += integralFactorFunc(i, numberOfDivisions) * equationValue;
        }

        return sum * step * simpsonRuleFactor;
    }

    private static int GetOneThirdFactor(int index, int numberOfDivisions) => index == 0 || index == numberOfDivisions ? 1 : index % 2 != 0 ? 4 : 2;

    private static int GetThreeEighthsFactor(int index, int numberOfDivisions) => index == 0 || index == numberOfDivisions ? 1 : index % 3 == 0 ? 2 : 3;
}
