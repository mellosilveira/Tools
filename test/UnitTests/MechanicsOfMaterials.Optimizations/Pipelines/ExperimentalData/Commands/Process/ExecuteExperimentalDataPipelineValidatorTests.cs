using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Validators;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process.Single;
using Microsoft.Extensions.DependencyInjection;

namespace UnitTests.MechanicsOfMaterials.Optimizations.Pipelines.ExperimentalData.Commands.Process;

public sealed class ExecuteExperimentalDataPipelineValidatorTests
{
    private readonly ExecuteExperimentalDataPipelineValidator _validator = new();

    [Fact]
    public async Task Validate_NullRequest_ReturnsBadRequest()
    {
        Result result = await _validator.ValidateAsync(null!);

        Assert.False(result.Success);
        Assert.Contains("Experimental data processing request cannot be null.", result.Messages);
    }

    [Fact]
    public async Task Validate_ValidRequest_ReturnsSuccessOk()
    {
        ExecuteExperimentalDataPipelineRequest request = new()
        {
            MechanicalModelName = "Fung",
            TargetSegments = [SegmentType.Ramp, SegmentType.Relaxation],
            TargetRSquared = 0.99,
            ConfidenceLevel = 0.95,
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainFileLocation = "path/to/strain.csv",
                StressFileLocation = "path/to/stress.csv"
            }
        };

        Result result = await _validator.ValidateAsync(request);

        Assert.True(result.Success);
        Assert.Empty(result.Messages);
    }

    [Fact]
    public async Task Validate_MissingModelAndFiles_ReturnsValidationErrors()
    {
        ExecuteExperimentalDataPipelineRequest request = new()
        {
            MechanicalModelName = string.Empty,
            TargetRSquared = -0.5,
            ConfidenceLevel = 1.0,
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainFileLocation = string.Empty,
                StressFileLocation = string.Empty
            }
        };

        Result result = await _validator.ValidateAsync(request);

        Assert.False(result.Success);
        Assert.Contains("MechanicalModelName is required.", result.Messages);
        Assert.Contains("StrainFileLocation or StrainStorageEntryId must be provided.", result.Messages);
        Assert.Contains("StressFileLocation or StressStorageEntryId must be provided.", result.Messages);
        Assert.Contains("TargetRSquared must be within the interval (0, 1].", result.Messages);
        Assert.Contains("ConfidenceLevel must be strictly between 0 and 1 (e.g. 0.95 for 95% confidence).", result.Messages);
    }

    [Fact]
    public async Task Validate_ValidStorageEntryIds_ReturnsSuccessOk()
    {
        ExecuteExperimentalDataPipelineRequest request = new()
        {
            MechanicalModelName = "Fung",
            TargetSegments = [SegmentType.Ramp, SegmentType.Relaxation],
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainStorageEntryId = 10L,
                StressStorageEntryId = 11L
            }
        };

        Result result = await _validator.ValidateAsync(request);

        Assert.True(result.Success);
        Assert.Empty(result.Messages);
    }

    [Fact]
    public async Task Validate_NonPositiveStorageEntryIds_ReturnsBadRequest()
    {
        ExecuteExperimentalDataPipelineRequest request = new()
        {
            MechanicalModelName = "Fung",
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainStorageEntryId = 0L,
                StressStorageEntryId = -5L
            }
        };

        Result result = await _validator.ValidateAsync(request);

        Assert.False(result.Success);
        Assert.Contains("StrainStorageEntryId must be greater than zero when specified.", result.Messages);
        Assert.Contains("StressStorageEntryId must be greater than zero when specified.", result.Messages);
    }

    [Fact]
    public async Task Validate_TargetSegments_RejectsUnsupportedAndAcceptsSupported()
    {
        ExecuteExperimentalDataPipelineRequest unsupported = new()
        {
            MechanicalModelName = "Fung",
            TargetSegments = [(MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models.SegmentType)999],
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainFileLocation = "strain.csv",
                StressFileLocation = "stress.csv"
            }
        };

        Result unsupportedResult = await _validator.ValidateAsync(unsupported);
        Assert.False(unsupportedResult.Success);

        ExecuteExperimentalDataPipelineRequest emptyTargets = unsupported with { TargetSegments = [] };
        Result emptyResult = await _validator.ValidateAsync(emptyTargets);
        Assert.False(emptyResult.Success);
        Assert.Contains("TargetSegments must specify at least one segment type.", emptyResult.Messages);

        ExecuteExperimentalDataPipelineRequest duplicateTargets = unsupported with { TargetSegments = [SegmentType.Relaxation, SegmentType.Relaxation] };
        Result duplicateResult = await _validator.ValidateAsync(duplicateTargets);
        Assert.False(duplicateResult.Success);

        ExecuteExperimentalDataPipelineRequest unknownTargets = unsupported with { TargetSegments = [SegmentType.Unknown] };
        Result unknownResult = await _validator.ValidateAsync(unknownTargets);
        Assert.False(unknownResult.Success);

        ExecuteExperimentalDataPipelineRequest validSingle = unsupported with { TargetSegments = [SegmentType.Relaxation] };
        Result validSingleResult = await _validator.ValidateAsync(validSingle);
        Assert.True(validSingleResult.Success);

        ExecuteExperimentalDataPipelineRequest coupled = new()
        {
            MechanicalModelName = "ModifiedSuperpositionMethod",
            TargetSegments =
            [
                SegmentType.Ramp,
                SegmentType.Relaxation
            ],
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainFileLocation = "strain.csv",
                StressFileLocation = "stress.csv"
            }
        };

        Result coupledResult = await _validator.ValidateAsync(coupled);
        Assert.True(coupledResult.Success);
    }

    [Fact]
    public async Task AddOptimizationsServices_ResolvesValidatorAndValidatesTargetSegments()
    {
        ServiceCollection services = [];
        services.AddOptimizationsServices(
            experimentalDataSettings: new ExperimentalDataSettings
            {
                SegmenterOptions = new(1, 16, true),
                FileWriterOptions = new(1, 16, true),
                PersistanceOptions = new(1, 16, true),
                SegmentBuilderOptions = new(1, 16, true),
                CurveFitterOptions = new(1, 16, true),
                SimulationInputBuilderOptions = new(1, 16, true),
                IngestionBufferCapacity = 8,
                MaxCsvSizeBytes = 1024L
            });

        await using ServiceProvider provider = services.BuildServiceProvider();
        IValidator<ExecuteExperimentalDataPipelineRequest> validator = provider.GetRequiredService<IValidator<ExecuteExperimentalDataPipelineRequest>>();

        Result result = await validator.ValidateAsync(new ExecuteExperimentalDataPipelineRequest
        {
            MechanicalModelName = "Fung",
            TargetSegments = [],
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainFileLocation = "strain.csv",
                StressFileLocation = "stress.csv"
            }
        });

        Assert.False(result.Success);
        Assert.Contains("TargetSegments must specify at least one segment type.", result.Messages);
    }
}
