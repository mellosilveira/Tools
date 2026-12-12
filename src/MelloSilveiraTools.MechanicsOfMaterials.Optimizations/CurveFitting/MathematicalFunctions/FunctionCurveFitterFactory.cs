using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.Mathematics.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;

/// <summary>
/// Centralized factory for resolving <see cref="IFunctionCurveFitter"/> implementations
/// keyed by <see cref="FunctionType"/> from the dynamic service locator.
/// </summary>
/// <param name="serviceLocator">The dynamic service locator resolving keyed function curve fitters.</param>
public sealed class FunctionCurveFitterFactory(ServiceLocator serviceLocator)
{
    /// <summary>
    /// Resolves the registered <see cref="IFunctionCurveFitter"/> implementation for the requested <paramref name="functionType"/>.
    /// </summary>
    /// <param name="functionType">The mathematical function family to fit (e.g., <see cref="FunctionType.Logarithmic"/>, <see cref="FunctionType.Exponential"/>, or <see cref="FunctionType.Polynomial"/>).</param>
    /// <returns>The corresponding <see cref="IFunctionCurveFitter"/> instance.</returns>
    public IFunctionCurveFitter Create(FunctionType functionType) => serviceLocator.GetRequiredKeyedService<IFunctionCurveFitter>(functionType);
}
