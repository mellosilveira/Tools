using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process.Batch;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.Models;

namespace UnitTests.MechanicsOfMaterials.Optimizations.Pipelines.ExperimentalData.Commands.ProcessBatch;

public sealed class ExecuteBatchExperimentalDataPipelineValidatorTests
{
    private readonly ExecuteBatchExperimentalDataPipelineValidator _validator = new();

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
        ExecuteBatchExperimentalDataPipelineRequest request = new()
        {
            MechanicalModelName = "SimplifiedFung",
            TargetSegments = [SegmentType.Ramp, SegmentType.Relaxation],
            TargetRSquared = 0.99,
            ConfidenceLevel = 0.95,
            ExecutionMode = PipelineExecutionMode.Sequential,
            Groups =
            [
                new ExperimentalDataGroupRequest
                {
                    Identifier = "Specimen_01",
                    StrainFileLocation = "path/to/strain.csv",
                    StressFileLocation = "path/to/stress.csv"
                }
            ]
        };

        Result result = await _validator.ValidateAsync(request);

        Assert.True(result.Success);
        Assert.Empty(result.Messages);
    }

    [Fact]
    public async Task Validate_EmptyGroups_ReturnsBadRequest()
    {
        ExecuteBatchExperimentalDataPipelineRequest request = new()
        {
            MechanicalModelName = "SimplifiedFung",
            Groups = []
        };

        Result result = await _validator.ValidateAsync(request);

        Assert.False(result.Success);
        Assert.Contains("Groups collection must not be null or empty.", result.Messages);
    }

    [Fact]
    public async Task Validate_InvalidRSquaredAndConfidenceLevel_ReturnsMultipleErrors()
    {
        ExecuteBatchExperimentalDataPipelineRequest request = new()
        {
            MechanicalModelName = string.Empty,
            TargetRSquared = 1.5,
            ConfidenceLevel = 0.0,
            Groups =
            [
                new ExperimentalDataGroupRequest
                {
                    StrainFileLocation = string.Empty,
                    StressFileLocation = " "
                }
            ]
        };

        Result result = await _validator.ValidateAsync(request);

        Assert.False(result.Success);
        Assert.Contains("MechanicalModelName is required.", result.Messages);
        Assert.Contains("TargetRSquared must be within the interval (0, 1].", result.Messages);
        Assert.Contains("ConfidenceLevel must be strictly between 0 and 1 (e.g. 0.95 for 95% confidence).", result.Messages);
        Assert.Contains("Group at index 0 requires a non-empty StrainFileLocation or StrainStorageEntryId.", result.Messages);
        Assert.Contains("Group at index 0 requires a non-empty StressFileLocation or StressStorageEntryId.", result.Messages);
    }

    [Fact]
    public async Task Validate_StorageEntryIds_ValidatesPositiveValues()
    {
        ExecuteBatchExperimentalDataPipelineRequest validRequest = new()
        {
            MechanicalModelName = "SimplifiedFung",
            TargetSegments = [SegmentType.Ramp, SegmentType.Relaxation],
            Groups =
            [
                new ExperimentalDataGroupRequest
                {
                    StrainStorageEntryId = 101L,
                    StressStorageEntryId = 102L
                }
            ]
        };

        Result validResult = await _validator.ValidateAsync(validRequest);
        Assert.True(validResult.Success);

        ExecuteBatchExperimentalDataPipelineRequest invalidRequest = new()
        {
            MechanicalModelName = "SimplifiedFung",
            Groups =
            [
                new ExperimentalDataGroupRequest
                {
                    StrainStorageEntryId = 0L,
                    StressStorageEntryId = -1L
                }
            ]
        };

        Result invalidResult = await _validator.ValidateAsync(invalidRequest);
        Assert.False(invalidResult.Success);
        Assert.Contains("Group at index 0 requires a positive StrainStorageEntryId when specified.", invalidResult.Messages);
        Assert.Contains("Group at index 0 requires a positive StressStorageEntryId when specified.", invalidResult.Messages);
    }

    [Fact]
    public async Task Validate_CustomTargetSegmentsRule_AppliesInjectedRulesToBatchRequests()
    {
        ExecuteBatchExperimentalDataPipelineValidator validator = new([new QuasiLinearTargetSegmentsRule()]);

        ExecuteBatchExperimentalDataPipelineRequest request = new()
        {
            MechanicalModelName = "Fung",
            TargetSegments = [SegmentType.Relaxation],
            Groups =
            [
                new ExperimentalDataGroupRequest
                {
                    StrainFileLocation = "strain.csv",
                    StressFileLocation = "stress.csv"
                }
            ]
        };

        Result result = await validator.ValidateAsync(request);

        Assert.False(result.Success);
        Assert.Contains(
            "TargetSegments for QLV models (Fung and SimplifiedFung) must be [Ramp, Relaxation], [Ramp, Relaxation, Descent], or [Ramp, Relaxation, Descent, Recovery].",
            result.Messages);
    }
}
