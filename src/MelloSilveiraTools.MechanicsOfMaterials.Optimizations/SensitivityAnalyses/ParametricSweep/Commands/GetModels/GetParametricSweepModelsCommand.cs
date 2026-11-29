using MelloSilveiraTools.Core.Commands;
using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.TypeResolvers;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Pipelines.Steps.Generators;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Commands.GetModels;

/// <summary>
/// Lists every constitutive model that has a registered <see cref="IParametricSweepGeneratorStep"/>,
/// returning the exact scalar and array variable keys supported by each model's OAAT generator.
/// </summary>
/// <param name="serviceLocator">Service locator resolving registered model resolvers and keyed sweep generators.</param>
public sealed class GetParametricSweepModelsCommand(ServiceLocator serviceLocator) : ListedCommandBaseWithoutRequest<ParametricSweepModelMetadata>
{
    /// <inheritdoc/>
    protected override Task<ListedResult<ParametricSweepModelMetadata>> ExecuteCommandAsync(CancellationToken cancellationToken = default)
    {
        List<ParametricSweepModelMetadata> models = [];
        IEnumerable<IMechanicalModelTypeResolver> resolvers = serviceLocator
            .GetServices<IMechanicalModelTypeResolver>()
            .OrderBy(static resolver => resolver.MechanicalModelName, StringComparer.OrdinalIgnoreCase);

        foreach (IMechanicalModelTypeResolver resolver in resolvers)
        {
            IParametricSweepGeneratorStep? generatorStep = serviceLocator.GetKeyedService<IParametricSweepGeneratorStep>(resolver.MechanicalModelName);
            if (generatorStep is null)
                continue;

            models.Add(new ParametricSweepModelMetadata(resolver.MechanicalModelName, generatorStep.ConstantVariableNames, generatorStep.ArrayVariableNames));
        }

        return Result.CreateListedSuccessOk(models).ToTask();
    }
}
