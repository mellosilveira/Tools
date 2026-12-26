using MelloSilveiraTools.Core.Files.Models;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Pipelines;
using MelloSilveiraTools.Core.Pipelines.Models;
using MelloSilveiraTools.Core.Pipelines.Notifiers;
using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.Core.Providers.Dynamics;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Mathematics.Models.NumericalMethods;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.Controllers;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process.Batch;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process.Single;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Controllers;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.Models.Range;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Commands.Process;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Commands.ProcessFromExperimentalData;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Controllers;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Pipelines.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Text;

namespace UnitTests.MechanicsOfMaterials.Optimizations.Controllers;

/// <summary>
/// Unit tests for Optimizations controllers (<see cref="ExperimentalDataController"/>,
/// <see cref="ParametricSweepController"/>, <see cref="PipelineProgressController"/>) and experimental commands.
/// </summary>
public sealed class OptimizationsControllersAndCommandsTests
{
    /// <summary>
    /// Verifies ExecuteExperimentalDataPipeline and ExecuteBatchExperimentalDataPipeline mapping,
    /// sequential/parallel execution, and exception isolation.
    /// </summary>
    [Fact]
    public async Task ExperimentalDataCommands_ExecuteSingleAndBatchWithIsolation()
    {
        ExperimentalDataProcessingInput? singleCaptured = null;
        TaskCompletionSource singleDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Mock<IPipeline<ExperimentalDataProcessingInput, string>> pipeMock = new();
        pipeMock
            .Setup(p => p.ProcessAsync(It.IsAny<ExperimentalDataProcessingInput>(), It.IsAny<CancellationToken>()))
            .Callback<ExperimentalDataProcessingInput, CancellationToken>((inp, _) =>
            {
                singleCaptured = inp;
                singleDone.TrySetResult();
            })
            .ReturnsAsync(Result.CreateSuccessOk("pipe-done"));

        ExecuteExperimentalDataPipeline singleCmd = new(
            NullLogger<ExecuteExperimentalDataPipeline>.Instance,
            NullPipelineProgressNotifier.Instance,
            pipeMock.Object,
            new ExecuteExperimentalDataPipelineValidator(),
            new ExperimentalDataGroupLocationResolver(Mock.Of<IRepository>(), new CurrentUserProvider()));

        ExecuteExperimentalDataPipelineRequest singleReq = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Fung),
            TargetSegments = [SegmentType.Ramp, SegmentType.Relaxation],
            CoarseTimeStepScales = [500.0, 50.0],
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                Identifier = " ",
                StrainFileLocation = "strain.csv",
                StressFileLocation = "stress.csv",
                StartExperimentalTimeThreshold = 0.5
            }
        };

        Result<string> singleRes = await singleCmd.ExecuteAsync(singleReq);
        Assert.True(singleRes.Success);
        await singleDone.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(singleCaptured);
        Assert.False(string.IsNullOrWhiteSpace(singleCaptured.Identifier));
        Assert.Equal([500.0, 50.0], singleCaptured.CoarseTimeStepScales);

        // Batch: first group succeeds, second throws (isolated)
        int callCount = 0;
        TaskCompletionSource allDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
        pipeMock
            .Setup(p => p.ProcessAsync(It.IsAny<ExperimentalDataProcessingInput>(), It.IsAny<CancellationToken>()))
            .Returns((ExperimentalDataProcessingInput _, CancellationToken _) =>
            {
                int current = Interlocked.Increment(ref callCount);
                if (current == 2)
                {
                    allDone.TrySetResult();
                    throw new InvalidOperationException("boom");
                }

                return Task.FromResult(Result.CreateSuccessOk("ok"));
            });

        ExecuteBatchExperimentalDataPipeline batchCmd = new(
            NullLogger<ExecuteBatchExperimentalDataPipeline>.Instance,
            NullPipelineProgressNotifier.Instance,
            pipeMock.Object,
            new ExecuteBatchExperimentalDataPipelineValidator(),
            new ExperimentalDataGroupLocationResolver(Mock.Of<IRepository>(), new CurrentUserProvider()));

        ExecuteBatchExperimentalDataPipelineRequest batchReq = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Fung),
            TargetSegments = [SegmentType.Ramp, SegmentType.Relaxation],
            ExecutionMode = PipelineExecutionMode.Parallel,
            MaxDegreeOfParallelism = 2,
            Groups =
            [
                new ExperimentalDataGroupRequest { Identifier = "g1", StrainFileLocation = "s1.csv", StressFileLocation = "st1.csv" },
                new ExperimentalDataGroupRequest { Identifier = " ", StrainFileLocation = "s2.csv", StressFileLocation = "st2.csv" }
            ]
        };

        Result<IAsyncEnumerable<string>> batchRes = await batchCmd.ExecuteAsync(batchReq);
        Assert.True(batchRes.Success);
        List<string> ids = [];
        await foreach (string id in batchRes.Data!)
            ids.Add(id);

        Assert.Equal(2, ids.Count);
        Assert.Equal("g1", ids[0]);
        await allDone.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(50);
    }

    /// <summary>
    /// Verifies ExperimentalDataController Process and ProcessBatch (both invalid and valid NDJSON response).
    /// </summary>
    [Fact]
    public async Task ExperimentalDataController_ProcessAndProcessBatch_WorkAsExpected()
    {
        ExperimentalDataController controller = new(NullLogger<ExperimentalDataController>.Instance);
        DefaultHttpContext httpContext = new();
        MemoryStream responseBody = new();
        httpContext.Response.Body = responseBody;
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        Mock<IPipeline<ExperimentalDataProcessingInput, string>> pipeMock = new();
        pipeMock.Setup(p => p.ProcessAsync(It.IsAny<ExperimentalDataProcessingInput>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.CreateSuccessOk("ok"));

        ExecuteExperimentalDataPipeline singleCmd = new(
            NullLogger<ExecuteExperimentalDataPipeline>.Instance,
            NullPipelineProgressNotifier.Instance,
            pipeMock.Object,
            new ExecuteExperimentalDataPipelineValidator(),
            new ExperimentalDataGroupLocationResolver(Mock.Of<IRepository>(), new CurrentUserProvider()));

        IActionResult singleRes = await controller.Process(singleCmd, new ExecuteExperimentalDataPipelineRequest
        {
            MechanicalModelName = nameof(MechanicalModel.Fung),
            TargetSegments = [SegmentType.Ramp, SegmentType.Relaxation],
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                Identifier = "single-1",
                StrainFileLocation = "s.csv",
                StressFileLocation = "st.csv"
            }
        });
        Assert.IsType<JsonResult>(singleRes);

        ExecuteBatchExperimentalDataPipeline batchCmd = new(
            NullLogger<ExecuteBatchExperimentalDataPipeline>.Instance,
            NullPipelineProgressNotifier.Instance,
            pipeMock.Object,
            new ExecuteBatchExperimentalDataPipelineValidator(),
            new ExperimentalDataGroupLocationResolver(Mock.Of<IRepository>(), new CurrentUserProvider()));

        // Invalid request -> 400
        IActionResult badBatch = await controller.ProcessBatch(batchCmd, new ExecuteBatchExperimentalDataPipelineRequest
        {
            MechanicalModelName = "",
            Groups = []
        });
        JsonResult badJson = Assert.IsType<JsonResult>(badBatch);
        Assert.Equal(400, badJson.StatusCode);

        // Valid request -> NDJSON write
        TaskCompletionSource finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        pipeMock.Setup(p => p.ProcessAsync(It.IsAny<ExperimentalDataProcessingInput>(), It.IsAny<CancellationToken>()))
            .Callback(() => finished.TrySetResult())
            .ReturnsAsync(Result.CreateSuccessOk("ok"));

        IActionResult okBatch = await controller.ProcessBatch(batchCmd, new ExecuteBatchExperimentalDataPipelineRequest
        {
            MechanicalModelName = nameof(MechanicalModel.Fung),
            TargetSegments = [SegmentType.Ramp, SegmentType.Relaxation],
            Groups = [new ExperimentalDataGroupRequest { Identifier = "batch-1", StrainFileLocation = "s.csv", StressFileLocation = "st.csv" }]
        });
        Assert.IsType<EmptyResult>(okBatch);
        Assert.Equal(StatusCodes.Status202Accepted, httpContext.Response.StatusCode);
        Assert.Contains("batch-1", Encoding.UTF8.GetString(responseBody.ToArray()));
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(50);
    }

    /// <summary>
    /// Verifies ParametricSweepController Process and ProcessFromExperimentalData (invalid &amp; valid NDJSON).
    /// </summary>
    [Fact]
    public async Task ParametricSweepController_ProcessAndProcessFromExperimentalData_WorkAsExpected()
    {
        ParametricSweepController controller = new(NullLogger<ParametricSweepController>.Instance);
        DefaultHttpContext httpContext = new();
        httpContext.Response.Body = new MemoryStream();
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        Mock<IPipeline<ParametricSweepPipelineInput, string>> pipeMock = new();
        pipeMock.Setup(p => p.ProcessAsync(It.IsAny<ParametricSweepPipelineInput>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.CreateSuccessOk("ok"));

        ExecuteParametricSweepPipeline singleCmd = new(
            NullLogger<ExecuteParametricSweepPipeline>.Instance,
            NullPipelineProgressNotifier.Instance,
            pipeMock.Object,
            new ExecuteParametricSweepValidator());

        IActionResult processRes = await controller.Process(singleCmd, new ExecuteParametricSweepPipelineRequest
        {
            Identifier = "sw-1",
            MechanicalModelName = nameof(MechanicalModel.Fung),
            Baseline = new FungConstitutiveParameters(10.0, 2.0, new ReducedRelaxationFunction(0.5, 1.0, 10.0)),
            StrainRange = new RangeParameters { InitialPoint = 0.03 },
            BaseStrain = 0.03,
            RampTimeConsideration = RampTimeConsideration.Disregard,
            InitialTime = 0.0,
            TimeStep = 0.5,
            FinalTime = 5.0,
            RootFindingAlgorithm = RootFindingAlgorithm.StepByStepMethod,
            BaseRootFindingInput = new RootFindingInput(0.0, 5.0, 1e-6, 20)
        });
        Assert.IsType<JsonResult>(processRes);

        ServiceProvider sp = new ServiceCollection().BuildServiceProvider();
        ExecuteParametricSweepFromExperimentalDataCommand fromExpCmd = new(
            NullLogger<ExecuteParametricSweepFromExperimentalDataCommand>.Instance,
            NullPipelineProgressNotifier.Instance,
            Mock.Of<IRepository>(),
            pipeMock.Object,
            new ExecuteParametricSweepFromExperimentalDataValidator(),
            new ServiceLocator(new InMemoryDynamicServiceProvider(sp), sp));

        // Invalid request -> 400
        IActionResult badFromExp = await controller.ProcessFromExperimentalData(fromExpCmd, new ExecuteParametricSweepFromExperimentalDataRequest
        {
            ExperimentalDataIdentifier = "",
            MechanicalModelName = nameof(MechanicalModel.Fung),
            BaseStrain = 0.03,
            RampTimeConsideration = RampTimeConsideration.Disregard,
            InitialTime = 0.0,
            TimeStep = 0.0,
            FinalTime = 0.0,
            RootFindingAlgorithm = RootFindingAlgorithm.StepByStepMethod,
            BaseRootFindingInput = new RootFindingInput(0.0, 5.0, 1e-6, 20)
        });
        JsonResult badResult = Assert.IsType<JsonResult>(badFromExp);
        Assert.Equal(400, badResult.StatusCode);

        // Valid request -> 200 NDJSON stream
        Mock<IRepository> okRepoMock = new();
        okRepoMock.Setup(r => r.GetAsync<
                MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Entities.MechanicalModelCurveFitOutputEntity,
                MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Entities.MechanicalModelCurveFitOutputFilter>(
                It.IsAny<MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Entities.MechanicalModelCurveFitOutputFilter>(),
                null,
                It.IsAny<CancellationToken>()))
            .Returns(OneFungEntityAsync());

        ServiceCollection okServices = new();
        okServices.AddKeyedSingleton<MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.TypeResolvers.IMechanicalModelTypeResolver, MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.TypeResolvers.FungModelTypeResolver>(nameof(MechanicalModel.Fung));
        ServiceProvider okSp = okServices.BuildServiceProvider();
        ExecuteParametricSweepFromExperimentalDataCommand okFromExpCmd = new(
            NullLogger<ExecuteParametricSweepFromExperimentalDataCommand>.Instance,
            NullPipelineProgressNotifier.Instance,
            okRepoMock.Object,
            pipeMock.Object,
            new ExecuteParametricSweepFromExperimentalDataValidator(),
            new ServiceLocator(new InMemoryDynamicServiceProvider(okSp), okSp));

        DefaultHttpContext okHttpContext = new();
        await using MemoryStream okBody = new();
        okHttpContext.Response.Body = okBody;
        controller.ControllerContext = new ControllerContext { HttpContext = okHttpContext };

        TaskCompletionSource sweepDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
        pipeMock.Setup(p => p.ProcessAsync(It.IsAny<ParametricSweepPipelineInput>(), It.IsAny<CancellationToken>()))
            .Callback(() => sweepDone.TrySetResult())
            .ReturnsAsync(Result.CreateSuccessOk("ok"));

        IActionResult okFromExp = await controller.ProcessFromExperimentalData(okFromExpCmd, new ExecuteParametricSweepFromExperimentalDataRequest
        {
            ExperimentalDataIdentifier = "exp-ok",
            MechanicalModelName = nameof(MechanicalModel.Fung),
            BaseStrain = 0.03,
            StrainRange = new RangeParameters { InitialPoint = 0.02, Step = 0.01, FinalPoint = 0.03 },
            RampTimeConsideration = RampTimeConsideration.Disregard,
            InitialTime = 0.0,
            TimeStep = 0.5,
            FinalTime = 5.0,
            RootFindingAlgorithm = RootFindingAlgorithm.StepByStepMethod,
            BaseRootFindingInput = new RootFindingInput(0.0, 5.0, 1e-6, 20)
        });
        Assert.IsType<EmptyResult>(okFromExp);
        Assert.Equal(StatusCodes.Status202Accepted, okHttpContext.Response.StatusCode);
        await sweepDone.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(30);

        static async IAsyncEnumerable<MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Entities.MechanicalModelCurveFitOutputEntity> OneFungEntityAsync()
        {
            await Task.CompletedTask;
            yield return new MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Entities.MechanicalModelCurveFitOutputEntity
            {
                Identifier = "fit-1",
                ExternalIdentifier = "exp-ok",
                MechanicalModelName = nameof(MechanicalModel.Fung),
                InitialAcceptedRange = 0.0,
                FinalAcceptedRange = 0.05,
                LoadResponseRelationship = LoadResponseRelationship.StressStrain,
                RampTimeConsideration = RampTimeConsideration.Disregard,
                ViscoelasticEffect = ViscoelasticEffect.Relaxation,
                ResidualSumOfSquares = 0.01,
                Iterations = 1,
                ConstitutiveParameters = "{\"ElasticStressConstant\":10.0,\"ElasticPowerConstant\":2.0,\"ReducedRelaxationFunction\":{\"RelaxationStiffness\":0.5,\"FastRelaxationTime\":1.0,\"SlowRelaxationTime\":10.0}}"
            };
        }
    }

    /// <summary>
    /// Verifies PipelineProgressController streams NDJSON PipelineProgressEvent items to the HTTP response body.
    /// </summary>
    [Fact]
    public async Task PipelineProgressController_StreamProgressAsync_WritesNdjsonEvents()
    {
        PipelineProgressController controller = new(NullLogger<PipelineProgressController>.Instance);
        DefaultHttpContext httpContext = new();
        await using MemoryStream body = new();
        httpContext.Response.Body = body;
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        Mock<IPipelineProgressNotifier> notifierMock = new();
        notifierMock
            .Setup(n => n.ReadAllAsync("pipe-42", It.IsAny<CancellationToken>()))
            .Returns(EventsAsync());

        await controller.StreamProgressAsync(notifierMock.Object, "pipe-42");

        string ndjson = Encoding.UTF8.GetString(body.ToArray());
        Assert.Contains("Segmenter", ndjson);
        Assert.Contains("\"state\":\"Completed\"", ndjson);

        static async IAsyncEnumerable<PipelineProgressEvent> EventsAsync()
        {
            await Task.CompletedTask;
            yield return new PipelineProgressEvent
            {
                PipelineIdentifier = "pipe-42",
                StepName = "Segmenter",
                Description = "Segmenting",
                State = PipelineStepState.Completed,
                Timestamp = DateTimeOffset.UtcNow,
                UpstreamSteps = [],
                ReceivedItems = 10,
                ProcessedItems = 10,
                Details = "done"
            };
        }
    }

    /// <summary>
    /// Verifies all validation branches in ExecuteExperimentalDataPipelineValidator, ExecuteBatchExperimentalDataPipelineValidator,
    /// ExecuteParametricSweepPipelineValidator, and ExecuteParametricSweepFromExperimentalDataValidator.
    /// </summary>
    [Fact]
    public async Task Validators_CoverAllCommonAndRangeBranches()
    {
        ExecuteExperimentalDataPipelineValidator singleExpValidator = new();
        Result badSingleExp = await singleExpValidator.ValidateAsync(new ExecuteExperimentalDataPipelineRequest
        {
            ExperimentalDataGroupRequest = null!,
            MechanicalModelName = "",
            CurveFitterType = (CurveFitterType)999,
            TargetRSquared = double.NaN,
            ConfidenceLevel = 1.0,
            AsymptoteConsecutivePointsThreshold = -1,
            SimulationTimeStep = 0.0,
            FinalSimulationTime = -1.0,
            DownsamplingSkipTimeStep = -0.1,
            TargetSegments = [(SegmentType)999]
        });
        Assert.False(badSingleExp.Success);

        Result badSingleExpNanBounds = await singleExpValidator.ValidateAsync(new ExecuteExperimentalDataPipelineRequest
        {
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainFileLocation = "",
                StressFileLocation = ""
            },
            MechanicalModelName = "Fung",
            CurveFitterType = CurveFitterType.Alglib,
            TargetRSquared = 1.5,
            ConfidenceLevel = double.NaN,
            SimulationTimeStep = double.NaN,
            FinalSimulationTime = double.NaN,
            DownsamplingSkipTimeStep = double.NaN,
            CoarseTimeStepScales = [],
            TargetSegments = [SegmentType.Ramp]
        });
        Assert.False(badSingleExpNanBounds.Success);
        Assert.Contains(badSingleExpNanBounds.Messages, static message => message.Contains("CoarseTimeStepScales", StringComparison.Ordinal));

        Result badSingleExpInvalidScales = await singleExpValidator.ValidateAsync(new ExecuteExperimentalDataPipelineRequest
        {
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainFileLocation = "strain.csv",
                StressFileLocation = "stress.csv"
            },
            MechanicalModelName = nameof(MechanicalModel.Fung),
            TargetSegments = [SegmentType.Ramp, SegmentType.Relaxation],
            CoarseTimeStepScales = [100.0, 0.0]
        });
        Assert.False(badSingleExpInvalidScales.Success);
        Assert.Contains(badSingleExpInvalidScales.Messages, static message => message.Contains("CoarseTimeStepScales", StringComparison.Ordinal));

        Result badSingleExpNanScales = await singleExpValidator.ValidateAsync(new ExecuteExperimentalDataPipelineRequest
        {
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainFileLocation = "strain.csv",
                StressFileLocation = "stress.csv"
            },
            MechanicalModelName = nameof(MechanicalModel.Fung),
            TargetSegments = [SegmentType.Ramp, SegmentType.Relaxation],
            CoarseTimeStepScales = [double.NaN]
        });
        Assert.False(badSingleExpNanScales.Success);
        Assert.Contains(badSingleExpNanScales.Messages, static message => message.Contains("CoarseTimeStepScales", StringComparison.Ordinal));

        ExecuteParametricSweepValidator sweepValidator = new();
        Result badSweep1 = await sweepValidator.ValidateAsync(new ExecuteParametricSweepPipelineRequest
        {
            MechanicalModelName = "",
            Baseline = null!,
            BaseStrain = double.NaN,
            RampTimeConsideration = (RampTimeConsideration)999,
            RampTime = 0.0,
            InitialTime = double.NaN,
            FinalTime = double.NaN,
            TimeStep = 0.0,
            RootFindingAlgorithm = (RootFindingAlgorithm)999,
            BaseRootFindingInput = null!,
            StrainRange = new RangeParameters { InitialPoint = double.NaN, FinalPoint = double.NaN },
            ConstantVariables = new Dictionary<string, RangeParameters>
            {
                ["nullRange"] = null!,
                ["singlePoint"] = new RangeParameters { InitialPoint = 1.0 },
                ["inverted"] = new RangeParameters { InitialPoint = 5.0, FinalPoint = 1.0, Step = 0.0 },
                ["multBad"] = new RangeParameters { InitialPoint = 0.0, FinalPoint = 2.0, MultiplicativeFactor = 1.0 }
            },
            ArrayVariables = new Dictionary<string, Dictionary<int, RangeParameters>>
            {
                ["nullDict"] = null!,
                ["withNullElem"] = new Dictionary<int, RangeParameters>
                {
                    [0] = null!,
                    [1] = new RangeParameters { InitialPoint = 1.0, FinalPoint = 2.0, Step = double.NaN },
                    [2] = new RangeParameters { InitialPoint = 1.0, FinalPoint = 2.0, MultiplicativeFactor = double.NaN }
                }
            }
        });
        Assert.False(badSweep1.Success);

        Result badSweep2 = await sweepValidator.ValidateAsync(new ExecuteParametricSweepPipelineRequest
        {
            MechanicalModelName = "Fung",
            Baseline = new FungConstitutiveParameters(1.0, 1.0, new ReducedRelaxationFunction(0.5, 1.0, 10.0)),
            BaseStrain = 0.05,
            RampTimeConsideration = RampTimeConsideration.ConsiderWithViscoelasticEffect,
            RampTime = double.NaN,
            InitialTime = 5.0,
            FinalTime = 2.0,
            TimeStep = double.NaN,
            RootFindingAlgorithm = RootFindingAlgorithm.StepByStepMethod,
            BaseRootFindingInput = new RootFindingInput(double.NaN, double.NaN, double.NaN, 0)
        });
        Assert.False(badSweep2.Success);

        Result badSweep3 = await sweepValidator.ValidateAsync(new ExecuteParametricSweepPipelineRequest
        {
            MechanicalModelName = "Fung",
            Baseline = new FungConstitutiveParameters(1.0, 1.0, new ReducedRelaxationFunction(0.5, 1.0, 10.0)),
            BaseStrain = 0.05,
            ConstantVariables = [],
            ArrayVariables = [],
            RampTimeConsideration = RampTimeConsideration.Disregard,
            InitialTime = 0.0,
            FinalTime = 5.0,
            TimeStep = 0.5,
            RootFindingAlgorithm = RootFindingAlgorithm.StepByStepMethod,
            BaseRootFindingInput = new RootFindingInput(5.0, 1.0, 0.0, 10)
        });
        Assert.False(badSweep3.Success);

        ExecuteBatchExperimentalDataPipelineValidator batchExpValidator = new();
        Result nullSingle = await singleExpValidator.ValidateAsync(null!);
        Result nullBatch = await batchExpValidator.ValidateAsync(null!);
        Assert.False(nullSingle.Success);
        Assert.False(nullBatch.Success);
        Result badBatchExp = await batchExpValidator.ValidateAsync(new ExecuteBatchExperimentalDataPipelineRequest
        {
            Groups = [],
            MechanicalModelName = "Fung",
            ExecutionMode = PipelineExecutionMode.Parallel,
            MaxDegreeOfParallelism = 0
        });
        Assert.False(badBatchExp.Success);

        Result badBatchExpNullGroups = await batchExpValidator.ValidateAsync(new ExecuteBatchExperimentalDataPipelineRequest
        {
            Groups = null!,
            MechanicalModelName = "Fung",
            ExecutionMode = PipelineExecutionMode.Parallel,
            MaxDegreeOfParallelism = 1
        });
        Assert.False(badBatchExpNullGroups.Success);

        Result badBatchExpGroups = await batchExpValidator.ValidateAsync(new ExecuteBatchExperimentalDataPipelineRequest
        {
            Groups =
            [
                null!,
                new ExperimentalDataGroupRequest { StrainFileLocation = "", StressFileLocation = "" }
            ],
            MechanicalModelName = "Fung",
            ExecutionMode = (PipelineExecutionMode)999,
            MaxDegreeOfParallelism = 1
        });
        Assert.False(badBatchExpGroups.Success);
    }

    /// <summary>
    /// Verifies ID-based group location resolution and single/batch pipeline execution using storage entry IDs.
    /// </summary>
    [Fact]
    public async Task ExperimentalDataGroupLocationResolver_And_Pipelines_ResolveStorageEntryIds()
    {
        Mock<IRepository> repoMock = new();
        CurrentUserProvider currentUser = new();

        repoMock.Setup(r => r.GetAsync<StorageEntryMetadataEntity>(10L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageEntryMetadataEntity
            {
                Id = 10L,
                UserId = null,
                StorageProvider = StorageProvider.Local,
                StorageEntryType = StorageEntryType.File,
                Location = "/storage/exp/strain.csv",
                Identifier = "exp",
                Context = "SamplesData",
                FileName = "strain.csv"
            });
        repoMock.Setup(r => r.GetAsync<StorageEntryMetadataEntity>(11L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageEntryMetadataEntity
            {
                Id = 11L,
                UserId = null,
                StorageProvider = StorageProvider.Local,
                StorageEntryType = StorageEntryType.File,
                Location = "/storage/exp/stress.csv",
                Identifier = "exp",
                Context = "SamplesData",
                FileName = "stress.csv"
            });
        repoMock.Setup(r => r.GetAsync<StorageEntryMetadataEntity>(12L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageEntryMetadataEntity
            {
                Id = 12L,
                UserId = 99L,
                StorageProvider = StorageProvider.Local,
                StorageEntryType = StorageEntryType.File,
                Location = "/storage/u99/private.csv",
                Identifier = "u99",
                Context = "Uploads",
                FileName = "private.csv"
            });
        repoMock.Setup(r => r.GetAsync<StorageEntryMetadataEntity>(13L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageEntryMetadataEntity
            {
                Id = 13L,
                UserId = null,
                StorageProvider = StorageProvider.Local,
                StorageEntryType = StorageEntryType.Directory,
                Location = "/storage/exp/dir",
                Identifier = "exp",
                Context = "SamplesData"
            });

        ExperimentalDataGroupLocationResolver resolver = new(repoMock.Object, currentUser);

        Result<(string StrainFileLocation, string StressFileLocation)> okRes = await resolver.ResolveAsync(
            new ExperimentalDataGroupRequest { StrainStorageEntryId = 10L, StressStorageEntryId = 11L });
        Assert.True(okRes.Success);
        Assert.Equal("/storage/exp/strain.csv", okRes.Data.StrainFileLocation);
        Assert.Equal("/storage/exp/stress.csv", okRes.Data.StressFileLocation);

        Result<(string StrainFileLocation, string StressFileLocation)> missingRes = await resolver.ResolveAsync(
            new ExperimentalDataGroupRequest { StrainStorageEntryId = 999L, StressStorageEntryId = 11L });
        Assert.Equal(StatusCode.NotFound, missingRes.StatusCode);

        Result<(string StrainFileLocation, string StressFileLocation)> forbiddenRes = await resolver.ResolveAsync(
            new ExperimentalDataGroupRequest { StrainStorageEntryId = 12L, StressStorageEntryId = 11L });
        Assert.Equal(StatusCode.Forbidden, forbiddenRes.StatusCode);

        Result<(string StrainFileLocation, string StressFileLocation)> directoryRes = await resolver.ResolveAsync(
            new ExperimentalDataGroupRequest { StrainStorageEntryId = 13L, StressStorageEntryId = 11L });
        Assert.Equal(StatusCode.BadRequest, directoryRes.StatusCode);

        ExperimentalDataProcessingInput? capturedInput = null;
        TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Mock<IPipeline<ExperimentalDataProcessingInput, string>> pipeMock = new();
        pipeMock
            .Setup(p => p.ProcessAsync(It.IsAny<ExperimentalDataProcessingInput>(), It.IsAny<CancellationToken>()))
            .Callback<ExperimentalDataProcessingInput, CancellationToken>((inp, _) =>
            {
                capturedInput = inp;
                done.TrySetResult();
            })
            .ReturnsAsync(Result.CreateSuccessOk("ok"));

        ExecuteExperimentalDataPipeline singleCmd = new(
            NullLogger<ExecuteExperimentalDataPipeline>.Instance,
            NullPipelineProgressNotifier.Instance,
            pipeMock.Object,
            new ExecuteExperimentalDataPipelineValidator(),
            resolver);

        Result<string> singleStart = await singleCmd.ExecuteAsync(new ExecuteExperimentalDataPipelineRequest
        {
            MechanicalModelName = nameof(MechanicalModel.Fung),
            TargetSegments = [SegmentType.Ramp, SegmentType.Relaxation],
            ExperimentalDataGroupRequest = new ExperimentalDataGroupRequest
            {
                StrainStorageEntryId = 10L,
                StressStorageEntryId = 11L
            }
        });
        Assert.True(singleStart.Success);
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(capturedInput);
        Assert.Equal("/storage/exp/strain.csv", capturedInput.StrainFileLocation);
        Assert.Equal("/storage/exp/stress.csv", capturedInput.StressFileLocation);

        Mock<Microsoft.Extensions.Logging.ILogger<ExecuteBatchExperimentalDataPipeline>> batchLoggerMock = new();
        ExecuteBatchExperimentalDataPipeline batchCmd = new(
            batchLoggerMock.Object,
            NullPipelineProgressNotifier.Instance,
            pipeMock.Object,
            new ExecuteBatchExperimentalDataPipelineValidator(),
            resolver);

        Result<IAsyncEnumerable<string>> batchMixed = await batchCmd.ExecuteAsync(new ExecuteBatchExperimentalDataPipelineRequest
        {
            MechanicalModelName = nameof(MechanicalModel.Fung),
            TargetSegments = [SegmentType.Ramp, SegmentType.Relaxation],
            Groups =
            [
                new ExperimentalDataGroupRequest { Identifier = "missing-group", StrainStorageEntryId = 999L, StressStorageEntryId = 11L },
                new ExperimentalDataGroupRequest { Identifier = "valid-group", StrainStorageEntryId = 10L, StressStorageEntryId = 11L }
            ]
        });
        Assert.True(batchMixed.Success);
        Assert.Equal(StatusCode.Accepted, batchMixed.StatusCode);

        List<string> mixedIds = [];
        await foreach (string id in batchMixed.Data!)
            mixedIds.Add(id);

        Assert.Equal(["valid-group"], mixedIds);
        batchLoggerMock.Verify(
            l => l.Log(
                Microsoft.Extensions.Logging.LogLevel.Error,
                It.IsAny<Microsoft.Extensions.Logging.EventId>(),
                It.Is<It.IsAnyType>((state, _) => (Convert.ToString(state) ?? string.Empty).Contains("missing-group", StringComparison.Ordinal)),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
