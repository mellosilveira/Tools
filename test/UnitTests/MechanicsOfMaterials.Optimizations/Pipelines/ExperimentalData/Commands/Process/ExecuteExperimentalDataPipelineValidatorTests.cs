using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Validators;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process.Single;
using Microsoft.Extensions.DependencyInjection;
using Moq;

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

        ExecuteExperimentalDataPipelineRequest descentTargets = unsupported with { TargetSegments = [SegmentType.Descent] };
        Result descentResult = await _validator.ValidateAsync(descentTargets);
        Assert.False(descentResult.Success);

        ExecuteExperimentalDataPipelineRequest qlvRelaxOnly = unsupported with { MechanicalModelName = "SimplifiedFung", TargetSegments = [SegmentType.Relaxation] };
        Result qlvRelaxResult = await _validator.ValidateAsync(qlvRelaxOnly);
        Assert.False(qlvRelaxResult.Success);

        ExecuteExperimentalDataPipelineRequest maxwellDescent = unsupported with { MechanicalModelName = "Maxwell", TargetSegments = [SegmentType.Descent] };
        Result maxwellDescentResult = await _validator.ValidateAsync(maxwellDescent);
        Assert.True(maxwellDescentResult.Success);

        ExecuteExperimentalDataPipelineRequest coupled = new()
        {
            MechanicalModelName = "ModifiedSuperpositionMethod",
            TargetSegments =
            [
                MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models.SegmentType.Ramp,
                MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models.SegmentType.Relaxation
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

    [Theory]
    [InlineData("Fung", new[] { SegmentType.Relaxation, SegmentType.Ramp }, true)]
    [InlineData("Fung", new[] { SegmentType.Ramp, SegmentType.Relaxation, SegmentType.Descent }, true)]
    [InlineData("SimplifiedFung", new[] { SegmentType.Recovery, SegmentType.Descent, SegmentType.Relaxation, SegmentType.Ramp }, true)]
    [InlineData("Fung", new[] { SegmentType.Ramp, SegmentType.Descent }, false)]
    [InlineData("SimplifiedFung", new[] { SegmentType.Ramp, SegmentType.Relaxation, SegmentType.Recovery }, false)]
    public async Task Validate_QuasiLinearSegments_ValidatesAllowedCombinationsRegardlessOfInputOrder(
        string modelName,
        SegmentType[] segments,
        bool expectedSuccess)
    {
        ExecuteExperimentalDataPipelineRequest request = new()
        {
            MechanicalModelName = modelName,
            TargetSegments = segments,
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainFileLocation = "strain.csv",
                StressFileLocation = "stress.csv"
            }
        };

        Result result = await _validator.ValidateAsync(request);

        Assert.Equal(expectedSuccess, result.Success);
        if (!expectedSuccess)
        {
            Assert.Contains(
                "TargetSegments for QLV models (Fung and SimplifiedFung) must be [Ramp, Relaxation], [Ramp, Relaxation, Descent], or [Ramp, Relaxation, Descent, Recovery].",
                result.Messages);
        }
    }

    [Fact]
    public async Task Validate_CustomInjectedTargetSegmentsRules_DecouplesModelValidation()
    {
        Mock<IMechanicalModelTargetSegmentsRule> customRule = new();
        customRule.Setup(r => r.AppliesTo("CustomModel")).Returns(true);
        customRule
            .Setup(r => r.Validate("CustomModel", It.IsAny<IReadOnlyList<SegmentType>>(), It.IsAny<List<string>>()))
            .Callback<string, IReadOnlyList<SegmentType>, List<string>>((_, ordered, errors) =>
            {
                if (ordered is not [SegmentType.Ramp, SegmentType.Recovery])
                    errors.Add("CustomModel requires [Ramp, Recovery].");
            });

        ExecuteExperimentalDataPipelineValidator validator = new([customRule.Object]);

        ExecuteExperimentalDataPipelineRequest qlvWithoutQlvRule = new()
        {
            MechanicalModelName = "Fung",
            TargetSegments = [SegmentType.Relaxation],
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainFileLocation = "strain.csv",
                StressFileLocation = "stress.csv"
            }
        };

        Result qlvResult = await validator.ValidateAsync(qlvWithoutQlvRule);
        Assert.True(qlvResult.Success);

        ExecuteExperimentalDataPipelineRequest invalidCustom = qlvWithoutQlvRule with
        {
            MechanicalModelName = "CustomModel",
            TargetSegments = [SegmentType.Recovery, SegmentType.Relaxation]
        };

        Result invalidCustomResult = await validator.ValidateAsync(invalidCustom);
        Assert.False(invalidCustomResult.Success);
        Assert.Contains("CustomModel requires [Ramp, Recovery].", invalidCustomResult.Messages);

        ExecuteExperimentalDataPipelineRequest validCustom = invalidCustom with
        {
            TargetSegments = [SegmentType.Recovery, SegmentType.Ramp]
        };

        Result validCustomResult = await validator.ValidateAsync(validCustom);
        Assert.True(validCustomResult.Success);
    }

    [Fact]
    public void Constructor_NullRules_ThrowsArgumentNullException()
        => Assert.Throws<ArgumentNullException>(static () => new ExecuteExperimentalDataPipelineValidator(null!));

    [Fact]
    public async Task AddOptimizationsServices_ResolvesValidatorWithRegisteredTargetSegmentsRule()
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
            TargetSegments = [SegmentType.Relaxation],
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainFileLocation = "strain.csv",
                StressFileLocation = "stress.csv"
            }
        });

        Assert.False(result.Success);
        Assert.Contains(
            "TargetSegments for QLV models (Fung and SimplifiedFung) must be [Ramp, Relaxation], [Ramp, Relaxation, Descent], or [Ramp, Relaxation, Descent, Recovery].",
            result.Messages);
    }
}
