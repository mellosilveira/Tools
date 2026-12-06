using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.MechanicsOfMaterials.Caching;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.TypeResolvers;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;

namespace MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels;

/// <inheritdoc cref="IMechanicalModelCalculatorFactory"/>
/// <param name="parameterConverter">Converter translating between continuum strain and structural displacement in <see cref="LoadResponseRelationship.ForceDisplacement"/> simulations.</param>
/// <param name="cache">The mechanical model type cache for compiled invokers and setters.</param>
/// <param name="serviceLocator">The dynamic service locator to resolve keyed type resolvers and calculators.</param>
public class MechanicalModelCalculatorFactory(
    IMechanicalParameterConverter parameterConverter,
    IMechanicalModelTypeCache cache,
    ServiceLocator serviceLocator) : IMechanicalModelCalculatorFactory
{
    /// <inheritdoc/>
    public IMechanicalModelCalculatorFacade CreateCalculatorFacade(string mechanicalModelName)
    {
        IMechanicalModelTypeResolver typeResolver = serviceLocator.GetRequiredKeyedService<IMechanicalModelTypeResolver>(mechanicalModelName);
        object calculator = serviceLocator.GetService(typeResolver.Calculator)!;
        return new MechanicalModelCalculatorFacade(cache, calculator);
    }

    /// <inheritdoc/>
    public IMechanicalModelCalculatorFacade CreateCalculatorFacade(GenericMechanicalModelInput input)
    {
        IMechanicalModelTypeResolver typeResolver = serviceLocator.GetRequiredKeyedService<IMechanicalModelTypeResolver>(input.MechanicalModelName);
        object calculator = serviceLocator.GetService(typeResolver.Calculator)!;
        return new MechanicalModelCalculatorFacade(parameterConverter, cache, typeResolver.Output, calculator, input);
    }

    /// <inheritdoc/>
    public IMechanicalModelCalculatorFacade CreateCalculatorFacade(IMechanicalModelTypeResolver typeResolver, GenericMechanicalModelInput input)
    {
        object calculator = serviceLocator.GetService(typeResolver.Calculator)!;
        return new MechanicalModelCalculatorFacade(parameterConverter, cache, typeResolver.Output, calculator, input);
    }
}
