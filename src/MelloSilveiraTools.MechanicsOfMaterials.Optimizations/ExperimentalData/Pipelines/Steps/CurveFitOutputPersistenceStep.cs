using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Pipelines.Steps;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Entities;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.Serializers.Json;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps;

/// <summary>
/// Pipeline step that persists the curve-fitted constitutive parameters to the database.
/// This step acts as a broadcast dead-end in the DAG topology.
/// </summary>
/// <param name="logger">The structured logger instance.</param>
/// <param name="repository">The database repository provider for persistence.</param>
/// <param name="pipelineIdentifier">Unique business identifier correlating the pipeline run.</param>
/// <param name="mechanicalModelName">Name of the mechanical constitutive model evaluated.</param>
public sealed class CurveFitOutputPersistenceStep(
    ILogger<CurveFitOutputPersistenceStep> logger,
    IRepository repository,
    string pipelineIdentifier,
    string mechanicalModelName)
    : IAsyncPipelineStep<(string Identifier, MechanicalModelCurveFitOutput CurveFitOutput)>
{
    /// <inheritdoc />
    public string Name => nameof(CurveFitOutputPersistenceStep);

    /// <inheritdoc />
    public async Task ExecuteAsync((string Identifier, MechanicalModelCurveFitOutput CurveFitOutput) input, CancellationToken cancellationToken = default)
    {
        (string identifier, MechanicalModelCurveFitOutput curveFitOutput) = input;
        MechanicalModelCurveFitOutputEntity entity = new()
        {
            Identifier = identifier,
            ExternalIdentifier = pipelineIdentifier,
            MechanicalModelName = mechanicalModelName,
            InitialAcceptedRange = curveFitOutput.AcceptedRange.InitialPoint,
            FinalAcceptedRange = curveFitOutput.AcceptedRange.FinalPoint,
            LoadResponseRelationship = curveFitOutput.LoadResponseRelationship,
            RampTimeConsideration = curveFitOutput.RampTimeConsideration,
            ViscoelasticEffect = curveFitOutput.ViscoelasticEffect,
            ResidualSumOfSquares = curveFitOutput.GoodnessOfFit.ResidualSumOfSquares,
            RSquared = curveFitOutput.GoodnessOfFit.RSquared,
            AdjustedRSquared = curveFitOutput.GoodnessOfFit.AdjustedRSquared,
            RootMeanSquaredError = curveFitOutput.GoodnessOfFit.RootMeanSquaredError,
            Aic = curveFitOutput.GoodnessOfFit.Aic,
            Bic = curveFitOutput.GoodnessOfFit.Bic,
            SampleCount = curveFitOutput.GoodnessOfFit.SampleCount,
            ParameterCount = curveFitOutput.GoodnessOfFit.ParameterCount,
            Iterations = curveFitOutput.Iterations,
            ConstitutiveParameters = OptimizationJsonOptions.Serialize(curveFitOutput.ConstitutiveParameters),
            ConfidenceIntervals = OptimizationJsonOptions.Serialize(curveFitOutput.ConfidenceIntervals),
        };

        Result<long> insertResult = await repository.TryInsertAsync(entity, cancellationToken).ConfigureAwait(false);
        if (insertResult.IsConflict)
            logger.LogWarning(
                "Entity for mechanical model curve fit already exists in the database. Pipeline identifier: {PipelineIdentifier}. Identifier: {Identifier}",
                pipelineIdentifier,
                identifier);
        else if (!insertResult.Success)
            logger.LogError(
                "Failed to insert entity for mechanical model curve fit. Pipeline identifier: {PipelineIdentifier}. Identifier: {Identifier}. Entity: {@Entity}. Result: {@InsertResult}",
                pipelineIdentifier,
                identifier,
                entity,
                insertResult);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }
}
