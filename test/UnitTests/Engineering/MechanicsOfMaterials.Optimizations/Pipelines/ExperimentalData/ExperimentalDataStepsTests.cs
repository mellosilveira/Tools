using MelloSilveiraTools.Core.Files.Models;
using MelloSilveiraTools.Core.Files.Providers;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.Core.Providers.Dynamics;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.TypeResolvers;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.Fung;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.SimplifiedFung;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Elasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathExpressions;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Entities;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Fung;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.SimplifiedFung;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Text;

namespace UnitTests.MechanicsOfMaterials.Optimizations.Pipelines.ExperimentalData;

/// <summary>
/// Unit tests for experimental data processing steps: segmentation, downsampling, curve segment building,
/// CSV writing, identifier hashing, persistence steps, simulation step, and curve fitter step edge branches.
/// </summary>
public sealed class ExperimentalDataStepsTests
{
    /// <summary>
    /// Verifies ExperimentalDataSegmenterStep classifies Ramp, Relaxation, Descent, and Recovery segments,
    /// skips below-threshold/mismatched/non-positive rows, flushes buffers, and appends a terminal Unknown point.
    /// </summary>
    [Fact]
    public async Task ExperimentalDataSegmenterStep_ClassifiesAllFourSegmentTypesAndAppendsTerminalUnknown()
    {
        StringBuilder strainCsv = new("Time,Strain\n");
        StringBuilder stressCsv = new("Time,Stress\n");

        // Pre-threshold (t < 1.0), mismatched stress time, and non-positive strain (filtered out)
        strainCsv.Append("0.5,0.01\n1.0,0.01\n1.1,0.0\n");
        stressCsv.Append("0.5,1.0\n9.9,1.0\n1.1,1.0\n");

        // Segment 1: Ramp (t = 2..5, strain 0.01->0.04, stress 1->3.2), plus a duplicate timestamp at 2.0 to exercise close-timestamp skip
        strainCsv.Append("2.0,0.01\n2.0,0.01\n3.0,0.02\n4.0,0.03\n5.0,0.04\n");
        stressCsv.Append("2.0,1.0\n2.0,1.0\n3.0,2.0\n4.0,3.0\n5.0,3.2\n");

        // Segment 2: Relaxation (t = 6..9, strain constant 0.04, stress convex decay: 3.2, 3.05, 2.95, 2.90)
        double[] relaxStress = [3.2, 3.05, 2.95, 2.90];
        for (int i = 0; i < relaxStress.Length; i++)
        {
            double t = 6.0 + i;
            strainCsv.Append($"{t.ToString(System.Globalization.CultureInfo.InvariantCulture)},0.04\n");
            stressCsv.Append($"{t.ToString(System.Globalization.CultureInfo.InvariantCulture)},{relaxStress[i].ToString(System.Globalization.CultureInfo.InvariantCulture)}\n");
        }

        // Segment 3: Descent (t = 10..13, strain 0.04->0.01, stress 2.90->1.3)
        double[] descentStress = [2.90, 2.2, 1.7, 1.3];
        for (int i = 0; i < descentStress.Length; i++)
        {
            double t = 10.0 + i;
            strainCsv.Append($"{t.ToString(System.Globalization.CultureInfo.InvariantCulture)},{(0.04 - 0.01 * i).ToString(System.Globalization.CultureInfo.InvariantCulture)}\n");
            stressCsv.Append($"{t.ToString(System.Globalization.CultureInfo.InvariantCulture)},{descentStress[i].ToString(System.Globalization.CultureInfo.InvariantCulture)}\n");
        }

        // Segment 4: Recovery (t = 14..17, strain constant 0.01, stress concave recovery: 1.3, 1.6, 1.8, 1.9)
        double[] recoveryStress = [1.3, 1.6, 1.8, 1.9];
        for (int i = 0; i < recoveryStress.Length; i++)
        {
            double t = 14.0 + i;
            strainCsv.Append($"{t.ToString(System.Globalization.CultureInfo.InvariantCulture)},0.01\n");
            stressCsv.Append($"{t.ToString(System.Globalization.CultureInfo.InvariantCulture)},{recoveryStress[i].ToString(System.Globalization.CultureInfo.InvariantCulture)}\n");
        }

        Mock<IFileStorageService> storageMock = new();
        storageMock.Setup(s => s.OpenReadAsync("strain.csv", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream(Encoding.UTF8.GetBytes(strainCsv.ToString())));
        storageMock.Setup(s => s.OpenReadAsync("stress.csv", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream(Encoding.UTF8.GetBytes(stressCsv.ToString())));

        await using ExperimentalDataSegmenterStep step = new(
            NullLogger<ExperimentalDataSegmenterStep>.Instance,
            new Differentiation(),
            storageMock.Object);

        Assert.Equal("ExperimentalDataSegmenter", step.Name);

        ExperimentalDataSegmenterInput input = new(
            StartExperimentalTimeThreshold: 1.0,
            StrainFileLocation: "strain.csv",
            StressFileLocation: "stress.csv",
            Options: new ExperimentalDataProcessingOptions(BufferSize: 4, AccelerationTolerance: 0.5));

        List<SegmentedDataPoint> output = [];
        await foreach (SegmentedDataPoint point in step.ExecuteAsync(input, CancellationToken.None))
            output.Add(point);

        Assert.NotEmpty(output);
        Assert.Equal(SegmentType.Unknown, output[^1].SegmentType);
        Assert.Contains(output, p => p.SegmentType == SegmentType.Ramp);
        Assert.Contains(output, p => p.SegmentType == SegmentType.Relaxation);
        Assert.Contains(output, p => p.SegmentType == SegmentType.Descent);
        Assert.Contains(output, p => p.SegmentType == SegmentType.Recovery);
    }

    /// <summary>
    /// Verifies ExperimentalDataSegmenterStep skips out-of-order/non-increasing timestamps cleanly
    /// and emits only strictly monotonic normalized points followed by end-of-stream Unknown.
    /// </summary>
    [Fact]
    public async Task ExperimentalDataSegmenterStep_NonMonotonicTimestamps_SkipsOutOfOrderPointsCleanly()
    {
        string strainCsv = "Time,Strain\n100.0,0.02\n103.0,0.01\n102.0,0.05\n104.0,0.04\n";
        string stressCsv = "Time,Stress\n100.0,1.0\n103.0,2.0\n102.0,3.0\n104.0,4.0\n";

        Mock<IFileStorageService> storageMock = new();
        storageMock.Setup(s => s.OpenReadAsync("s1.csv", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream(Encoding.UTF8.GetBytes(strainCsv)));
        storageMock.Setup(s => s.OpenReadAsync("s2.csv", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream(Encoding.UTF8.GetBytes(stressCsv)));

        await using ExperimentalDataSegmenterStep step = new(
            NullLogger<ExperimentalDataSegmenterStep>.Instance,
            new Differentiation(),
            storageMock.Object);

        ExperimentalDataSegmenterInput input = new(
            0.0,
            "s1.csv",
            "s2.csv",
            new ExperimentalDataProcessingOptions(BufferSize: 4));

        List<SegmentedDataPoint> output = [];
        await foreach (SegmentedDataPoint point in step.ExecuteAsync(input, CancellationToken.None))
            output.Add(point);

        Assert.Equal(4, output.Count);
        Assert.Equal(SegmentType.Unknown, output[^1].SegmentType);

        List<double> emittedTimes = [];
        for (int i = 0; i < output.Count - 1; i++)
        {
            Assert.NotEqual(SegmentType.Unknown, output[i].SegmentType);
            emittedTimes.Add(output[i].ProcessedDataPoint.Time);
        }

        double[] expectedTimes = [0.0, 3.0, 4.0];
        Assert.Equal(expectedTimes, emittedTimes);

        for (int i = 1; i < emittedTimes.Count; i++)
            Assert.True(emittedTimes[i] > emittedTimes[i - 1]);

        Assert.DoesNotContain(output, static p =>
        {
            double diff = Math.Abs(p.ProcessedDataPoint.Time - 2.0);
            return p.SegmentType != SegmentType.Unknown && diff < 1e-9;
        });
    }

    /// <summary>
    /// Verifies ExperimentalDataDownsamplerStep and CurveSegmentBuilderStep filter, group, and emit segments accurately.
    /// </summary>
    [Fact]
    public async Task DownsamplerAndCurveSegmentBuilder_FilterAndGroupCorrectly()
    {
        await using ExperimentalDataDownsamplerStep downsampler = new(skipTimeStep: 2.0);
        await using CurveSegmentBuilderStep builder = new();

        Assert.Equal(nameof(ExperimentalDataDownsamplerStep), downsampler.Name);
        Assert.Equal(nameof(CurveSegmentBuilderStep), builder.Name);

        SegmentedDataPoint[] raw =
        [
            new(SegmentType.Ramp, new ProcessedDataPoint(0.0, 0.01, 0.01, 0, 1.0, 1.0, 0)),
            new(SegmentType.Ramp, new ProcessedDataPoint(1.0, 0.02, 0.01, 0, 2.0, 1.0, 0)), // skipped by 2.0 step
            new(SegmentType.Ramp, new ProcessedDataPoint(2.0, 0.03, 0.01, 0, 3.0, 1.0, 0)),
            new(SegmentType.Relaxation, new ProcessedDataPoint(4.0, 0.03, 0, 0, 2.5, -0.1, 0.01)),
            new(SegmentType.Unknown, default)
        ];

        List<CurveSegment> segments = [];
        foreach (SegmentedDataPoint p in raw)
        {
            await foreach (SegmentedDataPoint ds in downsampler.ExecuteAsync(p, CancellationToken.None))
            {
                await foreach (CurveSegment seg in builder.ExecuteAsync(ds, CancellationToken.None))
                    segments.Add(seg);
            }
        }

        Assert.Equal(2, segments.Count);
        Assert.Equal(SegmentType.Ramp, segments[0].Type);
        Assert.Equal([0.0, 2.0], segments[0].TimePoints);
        Assert.Equal(SegmentType.Relaxation, segments[1].Type);
        Assert.Equal([4.0], segments[1].TimePoints);
    }

    /// <summary>
    /// Verifies ExperimentalDataFileWriterStep creates storage streams and writes formatted CSV rows.
    /// </summary>
    [Fact]
    public async Task ExperimentalDataFileWriterStep_WritesHeaderAndRows()
    {
        await using MemoryStream buffer = new();
        Mock<IFileStorageService> storageMock = new();
        storageMock
            .Setup(s => s.CreateWriteTimebasedAsync("pipe-1", "ExperimentalData", FileExtensions.CommaSeparatedValues, It.IsAny<CancellationToken>()))
            .ReturnsAsync((buffer, "storage/pipe-1/ExperimentalData/file.csv"));

        (string location, ExperimentalDataFileWriterStep step) = await ExperimentalDataFileWriterStep.CreateAsync(storageMock.Object, "pipe-1");
        Assert.Equal("storage/pipe-1/ExperimentalData/file.csv", location);
        Assert.Equal(location, step.Location);
        Assert.Equal(nameof(ExperimentalDataFileWriterStep), step.Name);

        await step.ExecuteAsync(new SegmentedDataPoint(SegmentType.Ramp, new ProcessedDataPoint(1.0, 0.02, 0.01, 0.0, 5.0, 2.0, 0.0)));
        await step.DisposeAsync();

        string written = Encoding.UTF8.GetString(buffer.ToArray());
        Assert.Contains("Time,Strain,Stress,SegmentType,StrainRate,StrainAcceleration,StressRate,StressAcceleration", written);
        Assert.Contains("1,0.02,5,1", written);
    }

    /// <summary>
    /// Verifies CurveFitOutputIdentifierBuilderStep, CurveFitOutputPersistenceStep, and MechanicalModelOutputPersistenceStep
    /// handle success, conflict, and error repository results.
    /// </summary>
    [Fact]
    public async Task PersistenceAndIdentifierSteps_HandleSuccessConflictAndError()
    {
        using CurveFitOutputIdentifierBuilderStep idBuilder = new();
        Assert.Equal(nameof(CurveFitOutputIdentifierBuilderStep), idBuilder.Name);

        ElasticConstitutiveParameters elasticParams = new() { YoungModulus = 100.0 };
        MechanicalModelCurveFitOutput fitOutput = new(
            [],
            [
                new MechanicalModelParameterConfidenceInterval(
                    new MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models.ParameterConfidenceInterval(0, 100.0, 95.0, 105.0, 2.5, 0.95),
                    nameof(ElasticConstitutiveParameters.YoungModulus))
            ],
            elasticParams,
            new GoodnessOfFitMetrics(0.985, 0.01, -50.0, -48.5, 0.001, 100, 1),
            new AcceptedRange(0.0, 0.05),
            LoadResponseRelationship.StressStrain,
            ViscoelasticEffect.Relaxation,
            RampTimeConsideration.Disregard,
            0.99,
            5);

        string id1 = idBuilder.Execute(fitOutput);
        string id2 = idBuilder.Execute(fitOutput);
        Assert.Equal(64, id1.Length);
        Assert.Equal(id1, id2);

        Mock<IRepository> repoMock = new();
        MechanicalModelCurveFitOutputEntity? capturedEntity = null;
        repoMock.SetupSequence(r => r.TryInsertAsync(It.IsAny<MechanicalModelCurveFitOutputEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.CreateSuccessOk(1L))
            .ReturnsAsync(Result.CreateConflict(0L, "dup"))
            .ReturnsAsync(Result.CreateError(StatusCode.BadRequest, "err"));
        repoMock.Setup(r => r.TryInsertAsync(It.IsAny<MechanicalModelCurveFitOutputEntity>(), It.IsAny<CancellationToken>()))
            .Callback<MechanicalModelCurveFitOutputEntity, CancellationToken>((e, _) => capturedEntity ??= e)
            .ReturnsAsync(Result.CreateSuccessOk(1L));

        await using CurveFitOutputPersistenceStep fitPersistence = new(
            NullLogger<CurveFitOutputPersistenceStep>.Instance,
            repoMock.Object,
            "pipe-1",
            nameof(MechanicalModel.Elastic));

        Assert.Equal(nameof(CurveFitOutputPersistenceStep), fitPersistence.Name);
        await fitPersistence.ExecuteAsync((id1, fitOutput));
        Assert.NotNull(capturedEntity);
        Assert.Equal(0.001, capturedEntity.ResidualSumOfSquares);
        Assert.Equal(0.99, capturedEntity.RSquared);
        Assert.Equal(0.985, capturedEntity.AdjustedRSquared);
        Assert.Equal(0.01, capturedEntity.RootMeanSquaredError);
        Assert.Equal(-50.0, capturedEntity.Aic);
        Assert.Equal(-48.5, capturedEntity.Bic);
        Assert.Equal(100, capturedEntity.SampleCount);
        Assert.Equal(1, capturedEntity.ParameterCount);
        Assert.Contains(nameof(ElasticConstitutiveParameters.YoungModulus), capturedEntity.ConfidenceIntervals);
        Assert.Contains("95", capturedEntity.ConfidenceIntervals);
        Assert.Contains("105", capturedEntity.ConfidenceIntervals);
        await fitPersistence.ExecuteAsync((id1, fitOutput));
        await fitPersistence.ExecuteAsync((id1, fitOutput));

        Mock<IFileStorageService> storageMock = new();
        storageMock
            .Setup(s => s.GetMetadataAsync("exp.csv", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageEntryMetadata(StorageProvider.Local, StorageEntryType.File, "exp.csv", "pipe-1", "Elastic", 123, DateTimeOffset.UtcNow, "exp.csv"));

        repoMock.SetupSequence(r => r.TryInsertAsync(It.IsAny<StorageEntryMetadataEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.CreateSuccessOk(10L))
            .ReturnsAsync(Result.CreateConflict(0L, "dup-file"))
            .ReturnsAsync(Result.CreateError(StatusCode.BadRequest, "err-file"))
            .ReturnsAsync(Result.CreateSuccessOk(11L))
            .ReturnsAsync(Result.CreateSuccessOk(12L))
            .ReturnsAsync(Result.CreateSuccessOk(13L));

        repoMock.SetupSequence(r => r.TryInsertAsync(It.IsAny<MechanicalModelSimulationEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.CreateSuccessOk(20L))
            .ReturnsAsync(Result.CreateConflict(0L, "dup-sim"))
            .ReturnsAsync(Result.CreateError(StatusCode.BadRequest, "err-sim"));

        await using MechanicalModelOutputPersistenceStep simPersistence = new(
            NullLogger<MechanicalModelOutputPersistenceStep>.Instance,
            storageMock.Object,
            repoMock.Object,
            "pipe-1",
            nameof(MechanicalModel.Elastic));

        Assert.Equal(nameof(MechanicalModelOutputPersistenceStep), simPersistence.Name);

        SimulationDeltaOutput delta = new(
            new ElasticModelOutput { Stress = 10.0 },
            new ElasticModelOutput { Stress = 10.0 },
            new ElasticModelOutput { Stress = 0.0 },
            new ElasticModelOutput { Stress = 0.0 });
        MechanicalModelOutputPersistenceInput simInput = new(
            "exp.csv",
            id1,
            2.5,
            delta,
            new StorageEntryMetadata(StorageProvider.Local, StorageEntryType.File, "sim.csv", "pipe-1", "Elastic", 456, DateTimeOffset.UtcNow, "sim.csv"));

        string hash1 = await simPersistence.ExecuteAsync(simInput);
        string hash2 = await simPersistence.ExecuteAsync(simInput);
        Assert.Equal(hash1, hash2);
        Assert.Equal(64, hash1.Length);

        repoMock.Verify(r => r.TryInsertAsync(It.IsAny<MechanicalModelSimulationEntity>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        await simPersistence.ExecuteAsync(simInput with { AsymptoteTime = null });
    }

    /// <summary>
    /// Verifies MechanicalModelSimulationStep runs forward simulation across Ramp and Relaxation segments,
    /// extrapolates to finalSimulationTime, detects asymptotes, and writes simulation CSV output.
    /// </summary>
    [Fact]
    public async Task MechanicalModelSimulationStep_SimulatesAndExtrapolatesWithAsymptoteDetection()
    {
        await using MemoryStream csvBuffer = new();
        Mock<IFileStorageService> storageMock = new();
        storageMock
            .Setup(s => s.CreateWriteTimebasedAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((csvBuffer, "sim-out.csv"));
        storageMock
            .Setup(s => s.GetMetadataAsync("sim-out.csv", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageEntryMetadata(StorageProvider.Local, StorageEntryType.File, "sim-out.csv", "pipe-1", "Elastic", 100, DateTimeOffset.UtcNow, "sim-out.csv"));

        Mock<IMechanicalModelTypeResolver> resolverMock = new();
        resolverMock.SetupGet(r => r.MechanicalModelName).Returns(nameof(MechanicalModel.Elastic));
        resolverMock.SetupGet(r => r.Output).Returns(typeof(MechanicalModelOutput));
        resolverMock.SetupGet(r => r.ConstitutiveParameters).Returns(typeof(ElasticConstitutiveParameters));
        IMechanicalModelTypeResolver resolver = resolverMock.Object;

        Mock<IMechanicalModelCalculatorFacade> facadeMock = new();
        facadeMock
            .Setup(f => f.Calculate(It.IsAny<double>()))
            .Returns(new MechanicalModelOutput { Stress = 5.0 });

        Mock<IMechanicalModelCalculatorFactory> factoryMock = new();
        factoryMock
            .Setup(f => f.CreateCalculatorFacade(resolver, It.IsAny<GenericMechanicalModelInput>()))
            .Returns(facadeMock.Object);

        await using MechanicalModelSimulationStep step = new(
            storageMock.Object,
            resolver,
            factoryMock.Object,
            "pipe-sim",
            simulationTimeStep: null,
            finalSimulationTime: 5.0,
            asymptoteConsecutivePointsThreshold: 2);

        Assert.Equal(nameof(MechanicalModelSimulationStep), step.Name);

        CurveSegment ramp = new()
        {
            Type = SegmentType.Ramp,
            TimePoints = [0.0, 1.0],
            ExperimentalStrain = [0.0, 0.05],
            ExperimentalStress = [0.0, 5.0]
        };
        CurveSegment relaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = [1.0, 2.0, 3.0],
            ExperimentalStrain = [0.05, 0.05, 0.05],
            ExperimentalStress = [5.0, 5.0, 5.0]
        };

        MechanicalModelCurveFitOutput fitOutput = new(
            [ramp, relaxation],
            [],
            new ElasticConstitutiveParameters { YoungModulus = 100.0 },
            new GoodnessOfFitMetrics(1.0, 0.0, 0.0, 0.0, 0.0, 5, 1),
            new AcceptedRange(0.0, 0.05),
            LoadResponseRelationship.StressStrain,
            ViscoelasticEffect.Relaxation,
            RampTimeConsideration.Disregard,
            1.0,
            1);

        (double? asymptoteTime, SimulationDeltaOutput delta, StorageEntryMetadata meta) = await step.ExecuteAsync(fitOutput);

        Assert.NotNull(asymptoteTime);
        Assert.Equal("sim-out.csv", meta.Location);
        Assert.Equal(0.0, delta.AbsoluteDelta.Stress);

        // Also cover explicit simulationTimeStep, Ramp-only (initialOutput ??= lastOutput), initialValue == 0.0 in CalculateDelta,
        // and asymptote reached during finalSimulationTime extrapolation (varying during segment, constant during extrapolation)
        storageMock
            .Setup(s => s.CreateWriteTimebasedAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => (new MemoryStream(), "sim-out.csv"));

        Mock<IMechanicalModelCalculatorFacade> varyingFacadeMock = new();
        varyingFacadeMock
            .Setup(f => f.Calculate(It.IsAny<double>()))
            .Returns((double t) => new MechanicalModelOutput { Stress = t < 2.0 ? t : 0.0 });
        factoryMock
            .Setup(f => f.CreateCalculatorFacade(resolver, It.IsAny<GenericMechanicalModelInput>()))
            .Returns(varyingFacadeMock.Object);

        await using MechanicalModelSimulationStep stepExtrapolatedAsymptote = new(
            storageMock.Object,
            resolver,
            factoryMock.Object,
            "pipe-sim-2",
            simulationTimeStep: 0.5,
            finalSimulationTime: 4.0,
            asymptoteConsecutivePointsThreshold: 2);

        MechanicalModelCurveFitOutput rampOnlyFitOutput = fitOutput with
        {
            CurveSegments = [ramp]
        };
        (double? extrapAsymptote, SimulationDeltaOutput rampOnlyDelta, _) = await stepExtrapolatedAsymptote.ExecuteAsync(rampOnlyFitOutput);
        Assert.NotNull(extrapAsymptote);
        Assert.Equal(0.0, rampOnlyDelta.PercentageDelta.Stress);

        await using MechanicalModelSimulationStep stepNoExtrap = new(
            storageMock.Object,
            resolver,
            factoryMock.Object,
            "pipe-sim-3",
            simulationTimeStep: 0.5,
            finalSimulationTime: null,
            asymptoteConsecutivePointsThreshold: 10);
        (double? noAsymptote, _, _) = await stepNoExtrap.ExecuteAsync(rampOnlyFitOutput);
        Assert.Null(noAsymptote);
    }

    /// <summary>
    /// Verifies remaining edge branches in Fung, SimplifiedFung, and Schapery curve fitter steps:
    /// relaxation-only without preceding ramp, non-ramp/non-relaxation segment reset,
    /// empty Schapery Unknown segment, single-strain Helmholtz branch, and Helmholtz all-failed exception.
    /// </summary>
    [Fact]
    public async Task CurveFitterSteps_EdgeBranches_ExecuteCorrectly()
    {
        Mock<ICurveFitter> fitterMock = new();
        fitterMock.Setup(f => f.Fit(It.IsAny<CurveFitInput>()))
            .Returns((CurveFitInput i) =>
            {
                _ = i.Calculate(i.InitialParameters, i.IndependentVariables[0]);
                _ = i.ValidateParameters?.Invoke(i.InitialParameters);
                List<ParameterConfidenceInterval> cis = [.. i.InitialParameters.Select((v, idx) => new ParameterConfidenceInterval(idx, v * 0.9 + 0.1, 0.0, 20.0, 0.01, 0.95))];
                return new CurveFitOutput(cis, 0.01, 0.98, 5);
            });

        CurveSegment ramp = new()
        {
            Type = SegmentType.Ramp,
            TimePoints = [0.0, 1.0],
            ExperimentalStrain = [0.0, 0.03],
            ExperimentalStress = [0.0, 1.0]
        };
        CurveSegment descent = new()
        {
            Type = SegmentType.Descent,
            TimePoints = [1.0, 2.0],
            ExperimentalStrain = [0.03, 0.01],
            ExperimentalStress = [1.0, 0.2]
        };
        CurveSegment relaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = [2.0, 3.0, 4.0],
            ExperimentalStrain = [0.03, 0.03, 0.03],
            ExperimentalStress = [1.0, 0.8, 0.7]
        };

        Mock<IFungModelCalculator> fungCalcMock = new();
        GoodnessOfFitCalculator goodnessOfFitCalculator = new();
        await using FungCurveFitterStep fungStep = new(fungCalcMock.Object, fitterMock.Object, goodnessOfFitCalculator, 0.90);

        List<MechanicalModelCurveFitOutput> fungOutputs = [];
        await foreach (MechanicalModelCurveFitOutput item in fungStep.ExecuteAsync([ramp, relaxation]))
            fungOutputs.Add(item);
        Assert.Equal(2, fungOutputs.Count);

        Mock<ISimplifiedFungModelCalculator> simplifiedCalcMock = new();
        await using SimplifiedFungCurveFitterStep simplifiedStep = new(
            simplifiedCalcMock.Object,
            fitterMock.Object,
            goodnessOfFitCalculator,
            0.90);

        List<MechanicalModelCurveFitOutput> simplifiedOutputs = [];
        await foreach (MechanicalModelCurveFitOutput item in simplifiedStep.ExecuteAsync([ramp, relaxation]))
            simplifiedOutputs.Add(item);
        Assert.Equal(2, simplifiedOutputs.Count);

        // Schapery edge branches: empty input, single coupled cycle, and all Helmholtz fitters fail
        Mock<ISchaperyModelCalculator> schaperyCalcMock = new();
        Mock<IFunctionCurveFitter> failingFnFitter = new();
        failingFnFitter.Setup(f => f.TryFit(It.IsAny<MathematicalCurveFitInput>()))
            .Returns((MathematicalCurveFitInput _) => ("mock", (CurveFitInput?)null, new InvalidOperationException("fail")));

        ServiceCollection fnServices = new();
        fnServices.AddKeyedSingleton<IFunctionCurveFitter>(FunctionType.Logarithmic, (_, _) => failingFnFitter.Object);
        fnServices.AddKeyedSingleton<IFunctionCurveFitter>(FunctionType.Exponential, (_, _) => failingFnFitter.Object);
        fnServices.AddKeyedSingleton<IFunctionCurveFitter>(FunctionType.Polynomial, (_, _) => failingFnFitter.Object);
        ServiceProvider fnProvider = fnServices.BuildServiceProvider();
        FunctionCurveFitterFactory fnFactory = new(new ServiceLocator(new InMemoryDynamicServiceProvider(fnProvider), fnProvider));

        await using SchaperyCurveFitterStep schaperySingle = new(
            NullLogger<SchaperyCurveFitterStep>.Instance,
            schaperyCalcMock.Object,
            fitterMock.Object,
            goodnessOfFitCalculator,
            [SegmentType.Ramp, SegmentType.Relaxation],
            new FunctionFactory(),
            fnFactory,
            0.90);

        // Empty -> zero items
        List<MechanicalModelCurveFitOutput> emptyOut = [];
        await foreach (MechanicalModelCurveFitOutput item in schaperySingle.ExecuteAsync([]))
            emptyOut.Add(item);
        Assert.Empty(emptyOut);

        // Single coupled cycle -> single ConsiderWithViscoelasticEffect output
        List<MechanicalModelCurveFitOutput> singleOut = [];
        await foreach (MechanicalModelCurveFitOutput item in schaperySingle.ExecuteAsync([ramp, relaxation]))
            singleOut.Add(item);
        Assert.Single(singleOut);

        // Multi-strain when all Helmholtz fitters fail -> throws InvalidOperationException
        CurveSegment rampHigher = ramp with { ExperimentalStrain = [0.0, 0.05] };
        CurveSegment relaxHigher = relaxation with { ExperimentalStrain = [0.05, 0.05, 0.05] };
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await foreach (MechanicalModelCurveFitOutput _ in schaperySingle.ExecuteAsync([ramp, relaxation, rampHigher, relaxHigher]))
            {
            }
        });
    }

    /// <summary>
    /// Verifies MaxwellCurveFitterStep recovers synthetic exponential relaxation parameters
    /// and handles non-decaying initial-parameter fallback cleanly.
    /// </summary>
    [Fact]
    public async Task MaxwellCurveFitterStep_RecoversRelaxationParametersAndSkipsNonRelaxationSegments()
    {
        MaxwellModelCalculator calculator = new(new SimpsonRuleIntegration(), new MechanicalParameterConverter(), new BrentMethod(NullLogger<BrentMethod>.Instance));
        AlglibCurveFitter fitter = new(NullLogger<AlglibCurveFitter>.Instance, new CurveFitterSettings { Seed = 42 });

        await using MaxwellCurveFitterStep step = new(calculator, fitter, new GoodnessOfFitCalculator(), targetRSquared: 0.9999, confidenceLevel: 0.95);
        Assert.Equal(nameof(MaxwellCurveFitterStep), step.Name);

        // Synthetic Maxwell cycle: Stiffness = 200 MPa, Viscosity = 1000 MPa·s (tau = 5 s), strain = 0.04, rampTime = 1.0 s
        const double trueStiffness = 200.0;
        const double trueViscosity = 1000.0;
        const double heldStrain = 0.04;
        const double rampDuration = 0.2;
        const double strainRate = heldStrain / rampDuration;
        double[] rampTimes = [0.0, 0.05, 0.1, 0.15, 0.2];
        double[] rampStrains = [.. rampTimes.Select(t => strainRate * t)];

        MelloSilveiraTools.Mathematics.Functions.GenericFunction trueStrainFn = new(
            0.0,
            25.0,
            t => t <= rampDuration ? strainRate * t : heldStrain,
            t => t < rampDuration ? strainRate : 0.0);
        MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.MechanicalModelInput<MaxwellConstitutiveParameters> trueInput = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Maxwell),
            AcceptedStrainRange = new AcceptedRange(0.0, heldStrain),
            LoadResponseRelationship = LoadResponseRelationship.StressStrain,
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = RampTimeConsideration.ConsiderWithViscoelasticEffect,
            RampTime = rampDuration,
            Strain = new MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalParameter(0.0, trueStrainFn),
            Stress = new MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalParameter(0.0),
            TimeStep = 0.05,
            ConstitutiveParameters = new MaxwellConstitutiveParameters { Stiffness = trueStiffness, Viscosity = trueViscosity }
        };

        double[] rampStresses = [.. rampTimes.Select(t => calculator.CalculateStress(trueInput, t))];
        CurveSegment rampSegment = new()
        {
            Type = SegmentType.Ramp,
            TimePoints = rampTimes,
            ExperimentalStrain = rampStrains,
            ExperimentalStress = rampStresses
        };

        double[] times = [0.4, 0.8, 1.2, 1.8, 2.5, 3.5, 4.5, 6.0, 8.0, 10.0, 12.0, 15.0, 18.0, 22.0, 25.0];
        double[] strains = [.. Enumerable.Repeat(heldStrain, times.Length)];
        double[] stresses = [.. times.Select(t => calculator.CalculateStress(trueInput, t))];

        CurveSegment relaxationSegment = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = times,
            ExperimentalStrain = strains,
            ExperimentalStress = stresses
        };

        List<MechanicalModelCurveFitOutput> outputs = [];
        await foreach (MechanicalModelCurveFitOutput item in step.ExecuteAsync([rampSegment, relaxationSegment]))
            outputs.Add(item);

        Assert.Equal(2, outputs.Count);
        MechanicalModelCurveFitOutput fit = outputs[1];
        Assert.Equal(RampTimeConsideration.ConsiderWithViscoelasticEffect, fit.RampTimeConsideration);
        MaxwellConstitutiveParameters recovered = Assert.IsType<MaxwellConstitutiveParameters>(fit.ConstitutiveParameters);
        Assert.InRange(recovered.Stiffness, 194.0, 206.0);
        Assert.InRange(recovered.Viscosity, 900.0, 1100.0);
        Assert.True(fit.RSquared > 0.999);
        Assert.Equal(2, fit.ConfidenceIntervals.Count);
        Assert.Equal(nameof(MaxwellConstitutiveParameters.Stiffness), fit.ConfidenceIntervals[0].ParameterName);
        Assert.Equal(nameof(MaxwellConstitutiveParameters.Viscosity), fit.ConfidenceIntervals[1].ParameterName);

        // Also cover non-decaying stress fallback branch in EstimateInitialParameters (initialStress <= finalStress)
        Mock<ICurveFitter> mockFitter = new();
        mockFitter
            .Setup(f => f.Fit(It.IsAny<CurveFitInput>()))
            .Returns((CurveFitInput inp) =>
            {
                _ = inp.Calculate(inp.InitialParameters, [inp.IndependentVariables[0][0]]);
                return new CurveFitOutput(
                    [
                        new ParameterConfidenceInterval(0, inp.InitialParameters[0], 0.0, 1000.0, 0.1, 0.95),
                        new ParameterConfidenceInterval(1, inp.InitialParameters[1], 0.0, 10000.0, 0.1, 0.95)
                    ],
                    0.0,
                    1.0,
                    1);
            });

        await using MaxwellCurveFitterStep fallbackStep = new(calculator, mockFitter.Object, new GoodnessOfFitCalculator(), 0.90);
        CurveSegment flatRelaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = [5.0, 6.0, 7.0],
            ExperimentalStrain = [0.02, 0.02, 0.02],
            ExperimentalStress = [4.0, 4.0, 4.0]
        };

        List<MechanicalModelCurveFitOutput> fallbackOutputs = [];
        await foreach (MechanicalModelCurveFitOutput item in fallbackStep.ExecuteAsync([rampSegment, flatRelaxation]))
            fallbackOutputs.Add(item);

        Assert.Equal(2, fallbackOutputs.Count);
    }
}
