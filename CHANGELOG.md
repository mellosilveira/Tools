# MelloSilveiraTools

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](http://keepachangelog.com/en/1.0.0/)
and this project adheres to [Semantic Versioning](http://semver.org/spec/v2.0.0.html).

## [Unreleased]
### Added
- Added `IDataflowPipelineBuilder<THead, TTail>.Apply<TNextOut>` (default implementation in `Core` + `DataflowPipelineBuilder`) to keep fluent pipeline construction unbroken when branching via pattern matching.
- Added `CurveCycle` (mandatory `Ramp` and `Relaxation`, optional `Descent?`/`Recovery?`, `Segments`, `Combined`, `OriginTime`, precomputed `RampTime`, `MinStrain`, `PeakStrain`, `Create`, and `Filter`) in `MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models`, preserving `OriginTime` across normalization and filtering.
- Added `CurveSegmentExtensions.Combine(params ReadOnlySpan<SegmentType>)` and `CurveSegmentExtensions.GetRampTime()` in `MelloSilveiraTools.MechanicsOfMaterials.Optimizations`.
- Centralized `CalculateTotalSumOfSquares` using `double[]` on `IStatisticsCalculator`/`StatisticsCalculator` in `MelloSilveiraTools.Mathematics.Statistics`, plus `double[]` and zero-allocation `TState` callback methods (`CalculateResidualSumOfSquares<TState>`, `Calculate<TState>`, and `CalculateFromResidualSumOfSquares(double, double[], int, double)`) on `IGoodnessOfFitCalculator`/`GoodnessOfFitCalculator`.
- Added `GaussLegendreIntegration` (composite 3-point open quadrature), `IntegrationMethodType` (`Simpson`, `GaussLegendre`), and `MathematicsSettings.DefaultIntegrationMethodType` in `MelloSilveiraTools.Mathematics`, registering keyed `IIntegration` services in `AddMathematicsServices` and binding non-keyed `IIntegration` only when `MathematicsSettings` is provided.
- Added `GoodnessOfFitCalculator`, `IGoodnessOfFitCalculator`, and `GoodnessOfFitMetrics` (`AdjustedRSquared`, `RootMeanSquaredError`, `Aic`, `Bic`, `ResidualSumOfSquares`, `SampleCount`, `ParameterCount`) in `MelloSilveiraTools.Mathematics.Statistics` (registered as singleton in `AddMathematicsServices`), pure of internal validation.
- Added DbUp migration `0004_add_metrics_and_execution_metadata_to_curve_fit_outputs.sql` renaming legacy `error` to `residual_sum_of_squares` and adding dedicated scalar columns (`r_squared`, `adjusted_r_squared`, `root_mean_squared_error`, `aic`, `bic`, `sample_count`, `parameter_count`, `confidence_intervals`) to `mechanical_model_curve_fit_outputs`.
- Added `FunctionCurveFitterFactory` (registered as singleton in `AddOptimizationsServices`) resolving keyed `IFunctionCurveFitter` instances by `FunctionType`, simplifying `StrainDependentCurveFitterStepBase`, `SchaperyCurveFitterStep`, `ModifiedSuperpositionMethodCurveFitterStep`, and `MechanicalModelStepFactory`.
- Unified experimental curve fitting into a single step per model (`MaxwellCurveFitterStep`, `FungCurveFitterStep`, `SimplifiedFungCurveFitterStep`, `SchaperyCurveFitterStep`, `ModifiedSuperpositionMethodCurveFitterStep`), removing redundant `*RelaxationOnlyCurveFitterStep`, `MaxwellCurveFitterStepBase`, and `SchaperyCurveFitterStepBase` classes: QLV models (`Fung`, `SimplifiedFung`) now require `[Ramp, Relaxation]` (emitting sequential `(a) ramp -> (b) grouped` under `ConsiderWithoutViscoelasticEffect` and unified global stress under `ConsiderWithViscoelasticEffect`), `[Ramp, Relaxation, Descent]`, or `[Ramp, Relaxation, Descent, Recovery]`, while `Maxwell`, `Schapery`, and `ModifiedSuperpositionMethod` evaluate `[Ramp]` under `Disregard` (excluding `t <= Tolerance` for Schapery/MSM) and combined segments via the global stress equation for all other combinations.
- Added `ModifiedSuperpositionMethodRelaxationOnlyCurveFitterStepAcceptanceTests` validating multi-strain MSM relaxation calibration against real experimental ligament CSV data.
- `MaxwellRelaxationOnlyCurveFitterStep` and `MaxwellParametricSweepGeneratorStep` in `MelloSilveiraTools.MechanicsOfMaterials.Optimizations` (wired into `MechanicalModelStepFactory`, `AddOptimizationsServices`, `GET /api/v1/parametric-sweeps/models`, and `MelloSilveiraTools.WebUi` experimental/sweep workbenches) for linear Maxwell relaxation curve fitting (`Stiffness`, `Viscosity`) and One-At-A-Time sensitivity sweeps.
- Completed `MechanicalParameterConverter` preload kinematics (`CalculatePreloadedStrainFromDisplacement` for finite logarithmic displacements, `CalculatePreloadedDisplacementDerivativeFromStrain`, and `CalculatePreloadedStrainDerivativeFromDisplacement`) with strict physical domain validation (`InitialLength > 0`, `PreLoadLength > 0`, `Area > 0`, and deformed length `InitialLength + displacement > 0`).
- Added `MathematicsSettings` and default singleton bindings for `IRootFinding` and `IDifferentialEquationMethod` in `AddMathematicsServices` (and `AddToolsServices`).
- Added `MechanicalModelCalculatorBase<TConstitutiveParameters>` unifying `CalculateForce`, `CalculateDisplacement`, and `IRootFinding`-based `CalculateStrain` (with `GenericFunction` ramp-and-hold strain parameterization for finite ramp modes) across all constitutive calculators (`Elastic`, `Linear`, `Maxwell`, `QuasiLinear`, `Fung`, `SimplifiedFung`, `Schapery`, `ModifiedSuperpositionMethod`).
### Changed
- Added optional `CoarseTimeStepScales` (`IReadOnlyList<double>?`) across `ExecuteExperimentalDataPipelineRequestBase`, `ExecuteExperimentalDataPipelineValidatorBase` (rejecting empty arrays and non-finite/non-positive entries), `ExecuteExperimentalDataPipeline`, `ExecuteBatchExperimentalDataPipeline`, `ExperimentalDataProcessingInput`, `ExperimentalDataProcessingPipeline`, `MechanicalModelStepFactory.CreateCurveFitterStep`, `MechanicalModelCurveFitterStepBase` (moved `BuildCoarseToFineStages` returning `List<CurveCycle>` from `QuasiLinearCurveFitterStepBase`, defaulting to `DefaultCoarseTimeStepScales = [1000.0, 100.0, 10.0]`), and all curve-fitter step subclasses.
- Refactored `QuasiLinearCurveFitterStepBase` to emit three outputs per cycle: `[relaxation]` under `RampTimeConsideration.Disregard` (fitted on a local `t = 0`-normalized copy of `Relaxation`), `[ramp, relaxation]` under `RampTimeConsideration.ConsiderWithoutViscoelasticEffect`, and `cycle.Segments` under `RampTimeConsideration.ConsiderWithViscoelasticEffect`.
- Centralized `RSS`, `TSS`, and unclamped `R²` (`SumOfSquaresTolerance = 1e-15`) calculations across `GoodnessOfFitCalculator` (fused 2-pass `RSS + TSS`, zero-allocation `TState` callbacks), `CurveFitterBase` (routes `CalculateObjectiveFunction` RSS through `IGoodnessOfFitCalculator.CalculateResidualSumOfSquares<TState>`), `AlglibCurveFitter` (eliminates duplicate `TSS` calculation during GDEMO polish), `MathNetCurveFitter`, `PolynomialCurveFitter`, `QuasiLinearCurveFitterStepBase`, and `StrainDependentCurveFitterStepBase`, eliminating duplicate model evaluation during `R²` computation in `AlglibCurveFitter`/`MathNetCurveFitter`, temporary `predicted[]` allocations in `PolynomialCurveFitter`/`QuasiLinearCurveFitterStepBase`, and redundant `TSS`/`R²` recomputation in `StrainDependentCurveFitterStepBase` (`ComputeRSquaredFromRss` removed).
- Decoupled model-specific `TargetSegments` rules from `ExecuteExperimentalDataPipelineValidatorBase<TRequest>` into `IMechanicalModelTargetSegmentsRule` and `QuasiLinearTargetSegmentsRule` (registered as a singleton in `AddOptimizationsServices` and preserving parameterless constructors on `ExecuteExperimentalDataPipelineValidator` and `ExecuteBatchExperimentalDataPipelineValidator`), while decomposing scalar, segment, and file-source validation into focused helpers.
- Updated `CurveFitOutputPersistenceStep` and `MechanicalModelCurveFitOutputEntity` to persist scalar `ResidualSumOfSquares` (replacing `Error`), `RSquared`, `AdjustedRSquared`, `RootMeanSquaredError`, `Aic`, `Bic`, `SampleCount`, `ParameterCount`, and serialized `ConfidenceIntervals` JSON alongside `ConstitutiveParameters`, and surfaced `R²`, `Adj. R²`, `RMSE`, `AIC`, `BIC`, `RSS`, `ConfidenceIntervals`, and `Maxwell`/`ModifiedSuperpositionMethod` model metadata in `MelloSilveiraTools.WebUi` (`ExperimentalWorkbenchTab`, `ExperimentalSavedRunsSection`).
- Restricted `ExecuteExperimentalDataPipelineValidatorBase.TargetSegments` to require non-empty, duplicate-free `{Ramp, Relaxation, Descent, Recovery}` subsets (enforcing the QLV `[Ramp, Relaxation]`, `[Ramp, Relaxation, Descent]`, and `[Ramp, Relaxation, Descent, Recovery]` rule for `Fung`/`SimplifiedFung`), normalized segment ordering at command boundaries (`ExecuteExperimentalDataPipeline` / `ExecuteBatchExperimentalDataPipeline`), enabled `Descent`/`Recovery` selectors and validation in `MelloSilveiraTools.WebUi` (`ExperimentalWorkbenchTab`), and kept `MechanicalModelStepFactory.CreateCurveFitterStep` free of redundant validation/sorting.
- Improved `MechanicalModelCurveFitterStepBase` hereditary integration time-step selection (`CalculateIntegrationTimeStep`) for multi-scale `[Ramp, Relaxation]` series so coarse relaxation sampling does not under-sample short loading ramps.
- Converted `SpecimenParameter.PreLoadFactor`, `InitialLength`, and `PreLoadDisplacement` to computed properties (preserving values across object initializers and `System.Text.Json` deserialization) with `PreLoadFactor = exp(PreLoadStrain)` when `ConsiderLargeDisplacement = true`, encapsulated preload dispatch (`PreLoadStrain != 0`) internally inside `MechanicalParameterConverter`, and eliminated the `ElasticModelCalculator.CalculateStiffness` discontinuity at the preload equilibrium point (`u = PreLoadDisplacement`).
- Retained `ViscoelasticEffect.Creep` in the enum while explicitly documenting that creep is not supported yet and validating `ViscoelasticEffect` exclusively in the `init` accessor of `MechanicalModelInput.ViscoelasticEffect` (defaulting to `ViscoelasticEffect.Relaxation`, throwing `NotSupportedException` for `Creep`, and `ArgumentOutOfRangeException` for undefined values).
- Removed redundant `ViscoelasticEffect.Relaxation` nested `if` checks and standardized exhaustive `RampTimeConsideration` `switch` guards (including `time <= MathematicConstants.Tolerance` zeroing and explicit `NotImplementedException`/`ArgumentOutOfRangeException` for unsupported/invalid ramp modes) across `LinearModelCalculator`, `QuasiLinearModelCalculator`, `SchaperyModelCalculator`, and `ModifiedSuperpositionMethodCalculator`.
- Removed the `Creep` selector option in `MelloSilveiraTools.WebUi` (`MechanicsWorkbenchTab`) with an explicit stress-relaxation-only notice, and removed legacy Schapery creep keys (`G0`, `G1`, `G2`, `J0`, `TransientCreepCompliance`) from `MechanicsOfMaterialsJsonOptions`, `ParametricSweepSection`, and `ExperimentalWorkbenchTab`.
- Updated `MechanicalModelCurveFitterStepBase` and all relaxation curve-fitter steps (`Maxwell`, `Fung`, `SimplifiedFung`, `Schapery`) to inject the full segment experimental strain trajectory and piecewise-linear time derivative via `GenericFunction` into `MechanicalModelInput.Strain`.
### Fixed
- Fixed `ExperimentalDataDownsamplerStep` dropping the terminal `SegmentType.Unknown` EOF sentinel instead of yielding it through to downstream cycle assembly.
- Fixed parameter-cache staleness bug in `MaxwellCurveFitterStep` (`&&` instead of `||` skipped cache invalidation during single-parameter finite-difference perturbations) by lifting a shared `SequenceEqual`-based `CreateModelEvaluator<TConstitutiveParameters>` helper to `MechanicalModelCurveFitterStepBase`.
- Fixed integer division `3 / 13` (evaluating to `0`, violating lower bound `1e-4`) in `SimplifiedFungCurveFitterStep.RelaxationInitialParameters` to `3.0 / 13.0`.
- Restored `cycles.Count == 0` guard, single-cycle path (skipping consolidation), and `RampTimeConsideration.ConsiderWithViscoelasticEffect`-only execution in `SchaperyCurveFitterStep.ExecuteAsync` (preventing `PowerLaw(0) = +Infinity` under `ConsiderWithoutViscoelasticEffect` and ALGLIB `minbleic` termination `-8`).
- Eliminated `+Infinity`/`NaN` endpoint evaluations (`τ = t`) in power-law hereditary integrals through the open 3-point `GaussLegendreIntegration` implementation (`IIntegration`) and restricted coupled Schapery/MSM ramp+relaxation fitting to `RampTimeConsideration.ConsiderWithViscoelasticEffect`.
### Security
- Upgraded `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.AspNetCore.Components.WebAssembly`, `Microsoft.Extensions.DependencyInjection.Abstractions` to `10.0.16`, `Microsoft.IdentityModel.JsonWebTokens` to `8.25.0`, and pinned patched transitive packages `Microsoft.AspNetCore.Mvc.NewtonsoftJson`, `Microsoft.Bcl.Cryptography`, and `Microsoft.Extensions.Validation` to `10.0.16` — eliminating all `NU1903` high-severity vulnerability warnings across all projects.
### Breaking
- Migrated `CurveSegment` (`TimePoints`, `ExperimentalStrain`, `ExperimentalStress`), `CurveFitInput` (`IndependentVariables`, `DependentVariable`), `IStatisticsCalculator` (`Calculate`, `CalculateTotalSumOfSquares`, `CalculateMean`), and `IGoodnessOfFitCalculator` (`CalculateResidualSumOfSquares`, `Calculate`, `CalculateFromResidualSumOfSquares(rss, observed, ...)`) from `double[]` to `ReadOnlyMemory<double>`, eliminating the 2× point duplication in `CurveCycle` (`Segments` now slice the single contiguous `Combined` backing buffer zero-copy, and `CurveCycle.Filter` slices contiguous prefixes zero-allocation).
- Renamed `CurveSegmentBuilderStep` to `CurveCycleBuilderStep` emitting normalized `CurveCycle` items flushed on the `SegmentType.Unknown` EOF sentinel, split `IMechanicalModelCurveFitterStep` into `ISingleCycleCurveFitterStep` (`CurveCycle`) and `IMultiCycleCurveFitterStep` (`CurveCycle[]`) (removing `RequiresAllCycles` and per-cycle `CurveCycle[1]` wrapping), and removed `targetSegments` from `MechanicalModelStepFactory.CreateCurveFitterStep`, `StrainDependentCurveFitterStepBase`, `SchaperyCurveFitterStep`, and `ModifiedSuperpositionMethodCurveFitterStep` (filtering now occurs via `CurveCycle.Filter` in `ExperimentalDataProcessingPipeline`).
- Simplified `QuasiLinearCurveFitterStepBase`: removed abstract `CreateConstitutiveParameters` (constructed directly via `new()` and `init` properties, removing overrides in `FungCurveFitterStep` and `SimplifiedFungCurveFitterStep`), made `FitSequentialWithoutViscoelasticEffect` and `FitGlobalWithViscoelasticEffect` `private`, reused `MechanicalModelCurveFitterStepBase.CreateModelEvaluator`, `GetFirstRampTime()`, `TotalCount()`, and `AcceptedStrainRange`, eliminated `CycleFitResult`, replaced `SortedSet<int>` in `DownsampleSegment` with `List<int>`, and extracted `BuildConfidenceIntervals`.
- Moved `ParameterConfidenceInterval[]` construction (`BuildConfidenceIntervals` and `CreateZeroWidthConfidenceIntervals`) to `CurveFitterBase` with `protected abstract CalculateStudentTCriticalValue(int, double)` implemented by `AlglibCurveFitter` (`alglib.invstudenttdistribution`) and `MathNetCurveFitter` (`StudentT.InvCDF`), exposed `BuildConfidenceIntervals` on `ICurveFitter`, and removed the direct `MathNet.Numerics` dependency from `PolynomialCurveFitter`.
- Removed redundant `RSquared` from `MechanicalModelCurveFitOutput` (read via `GoodnessOfFit.RSquared`).
- Updated `GoodnessOfFitMetrics` (added `RSquared` and `TotalSumOfSquares`), `GoodnessOfFitCalculator` (constructor requires `IStatisticsCalculator`; fused 2-pass implementation using `double[]` reusing `StatisticsCalculator.CalculateMean` and `CalculateTotalSumOfSquares`; removed `CalculateFromRSquared` and `CalculateTotalSumOfSquaresAndRSquared` in favor of `CalculateFromResidualSumOfSquares(double, double[], int, double)`), `IStatisticsCalculator` (uses `double[]`; added `CalculateTotalSumOfSquares`), `CurveFitOutput` (replaced `ResidualSumOfSquares`, `TotalSumOfSquares`, and `RSquared` with `GoodnessOfFitMetrics GoodnessOfFit`), `CurveFitterBase`/`AlglibCurveFitter`/`MathNetCurveFitter`/`PolynomialCurveFitter` (constructors now require only `IGoodnessOfFitCalculator` for statistics; removed `CurveFitterBase.CalculateRSquared` in favor of calling `GoodnessOfFitCalculator.CalculateFromResidualSumOfSquares` directly), `MechanicalModelCurveFitterStepBase.CreateCurveFitOutput` (now takes `rss` and `totalSumOfSquares`), and `StrainDependentCurveFitterStepBase.EvaluateConsolidatedFit` (now returns `GoodnessOfFitMetrics` directly).
- Refactored `MechanicalModelCurveFitOutput` positional record (`ConfidenceIntervals`, `ConstitutiveParameters`, `GoodnessOfFit`, `RSquared`, ...) and `CurveFitOutput` (`ConfidenceIntervals`, `ResidualSumOfSquares`, `RSquared`, `Iterations`), and updated `MechanicalModelCurveFitterStepBase` and `MechanicalModelStepFactory` primary constructors to require `IGoodnessOfFitCalculator`.
- Standardized Schapery transient power-law parameter labels across `SchaperyRelaxationOnlyCurveFitterStep`, `SchaperyParametricSweepGeneratorStep`, and `MelloSilveiraTools.WebUi` (`ExperimentalWorkbenchTab`) to `TransientRelaxationFunction_C` and `TransientRelaxationFunction_n` (replacing `TransientRelaxationFunction_A`, `TransientRelaxationFunction.C`, and `TransientRelaxationFunction.n`, aligning with $C \cdot t^{-n}$).
- Replaced the 7-parameter constructor of `MechanicalModelParameterConfidenceInterval` with `(string parameterName, ParameterConfidenceInterval parameterConfidenceInterval)` (delegating to the `ParameterConfidenceInterval` copy constructor while preserving inheritance and `ParameterName`), and updated all relaxation curve-fitter steps (`Fung`, `SimplifiedFung`, `Maxwell`, `Schapery`, `ModifiedSuperpositionMethod`).
- Removed `Force` and `Displacement` properties from `MechanicalModelInput`; `ExecuteSpecimenAnalysisCommand` now translates `ForceDisplacement` displacement trajectories into continuum `Strain` histories via `IMechanicalParameterConverter` and `GenericFunction`, and `MechanicalModelCalculatorFacade` / `MechanicalModelCalculatorFactory` derive `Displacement` and `DisplacementDerivative` outputs from `Strain` via `IMechanicalParameterConverter`.
- Removed obsolete `CalculateDelta` and `CalculatePercentageDelta` methods from `MechanicalModelOutput` and all derived output records (`ElasticModelOutput`, `ViscoelasticModelOutput`, `MaxwellModelOutput`, `QuasiLinearModelOutput`, `SchaperyModelOutput`, `ModifiedSuperpositionMethodOutput`); use `SimulationDeltaOutput.Calculate` instead.
- Removed optional scalar override parameters (`displacement`, `strain`, `force`, `stress`) from `IMechanicalModelCalculator<T>`, `IViscoelasticModelCalculator<T>`, `IQuasiLinearModelCalculator<T, TReduced>`, `IMechanicalModelCalculatorFacade`, and all concrete calculator implementations so every constitutive evaluation operates exclusively on `(input, time)` and full temporal history.
- Removed all residual `Creep` execution paths, creep-only methods/properties, attributes, and compliance properties across `MelloSilveiraTools.MechanicsOfMaterials` and `MelloSilveiraTools.MechanicsOfMaterials.Optimizations`: `CalculateCreepCompliance` (`IViscoelasticModelCalculator`, `LinearModelCalculator`, `MaxwellModelCalculator`, `QuasiLinearModelCalculator`, `ModifiedSuperpositionMethodCalculator`, `SchaperyModelCalculator`), `ISchaperyModelCalculator` creep methods (`CalculateTransientCreepCompliance`, `CalculateRetardationTimeFunction`, `CalculateTemperatureShiftFactor`), `IElasticModelCalculator.CalculateStiffnessThroughForce`, `IMechanicalParameterConverter.CalculateStressDerivativeFromForce`, `MechanicalModelOutput.{StressDerivative,ForceDerivative}`, `ViscoelasticModelOutput.CreepCompliance`, `SchaperyModelOutput.TransientCreepCompliance`, `SchaperyConstitutiveParameters` creep constants (`G0`, `G1`, `G2`, `J0`, `TransientCreepCompliance`), `SchaperyParametricSweepGeneratorStep` creep variations, `MechanicalModelCalculatorFacade` / `ExecuteSpecimenAnalysisCommand` `Creep` branches, and `[MechanicalModelParameter*(..., ViscoelasticEffect.Creep)]` attributes.

## [3.0.1] - 2026-12-14
### Added
- `NOTICE` file containing project copyright and the third-party ALGLIB attribution notice, packed into NuGet packages via `Directory.Build.props` and registered in `MelloSilveiraTools.sln`.
- JOSS submission status badge and `NOTICE` reference in `README.md`.
### Changed
- Standardized `LICENSE` to the canonical GNU GPL v3.0 text (moving custom header and third-party notices to `NOTICE`) for automated OSI license recognition.
- Updated `paper/paper.bib` with the verified DOI for `Silveira2022` (`10.26678/ABCM.ENEBI2022.EEB22-0070`) and the proceedings URL for `Blandford2017`.
- Refined `# Research impact statement` in `paper/paper.md` to focus on `MelloSilveiraTools` adoption and ongoing PPEMM/UFCIRJ thesis workflows without reporting unpublished numerical results from a manuscript in preparation.
### Removed
- Removed third-party book markdown `.agents/soft-tissue-biomechanics/base-literature/markdown-books/fung-biomechanics-base.md` from version control and updated `.agents/soft-tissue-biomechanics/base-literature/README.md`.

## [3.0.1] - 2026-11-30
### Added
- `StorageEntryType` (`File`, `Directory`) in `MelloSilveiraTools.Core.Files.Models`.
- Mandatory `StorageEntryType`, `Identifier`, and `Context` columns (plus `ix_storage_entry_metadata_identifier_context`) to `storage_entry_metadata` (`0003_add_identifier_context_to_storage_entry_metadata.sql`) and direct filters on `StorageEntryMetadataEntity` / `StorageEntryMetadataFilter` matching `StorageEntryMetadata`.
- `AnonymousStorageLocationJsonTypeInfoResolver` in `MelloSilveiraTools.WebApi` (wired into `AddWebApiServices` and `ConfigureToolsHttpJsonOptions`) so serialized HTTP JSON responses omit `StorageEntryMetadata.Location` for anonymous callers while preserving it for authenticated users and keeping `Core.StorageEntryMetadata` unchanged.
- `StrainStorageEntryId` and `StressStorageEntryId` support on `ExperimentalDataGroupRequest` (and `WebUi`'s `ExperimentalDataGroupDto`), `ExperimentalDataGroupLocationResolver`, `ExecuteExperimentalDataPipelineValidatorBase`, and `ExecutePipeline.ResolveInputAsync` so anonymous callers and the `WebUi` workbench can run pipelines using storage metadata IDs without exposing physical paths.
- `GET /api/v1/parametric-sweeps/models` (`GetParametricSweepModelsCommand`, `ParametricSweepModelMetadata`, and `ConstantVariableNames` / `ArrayVariableNames` on `IParametricSweepGeneratorStep` / `ParametricSweepGeneratorStepBase`) alongside shared folder/spooling helpers across `FileStorageServiceBase` and `CloudFileStorageServiceBase`.
- Overhauled `MelloSilveiraTools.WebUi` workbench components and client helpers: `AuthGateView`, `HomeOverviewTab`, `ParametricSweepSection`, `ExperimentalSavedRunsSection`, [`DynamicJsonFields`](src/MelloSilveiraTools.WebUi/Components/DynamicJsonFields.razor) / `DynamicJsonFieldHelper` (structured recursive typed JSON editors with `$type` preservation and top `"Commons"` chip strip), `UiIcon`, `WorkbenchComponentBase`, `CsvChartParser`, `UiFormatters`, `file-download.js`, global `ErrorBoundary` recovery (`App.razor`), and locally bundled ECharts (`wwwroot/lib/echarts/echarts.min.js`) replacing the external CDN script.
- Pinned `.NET SDK 10.0.404` (`rollForward: latestMinor`) via `global.json`.
### Changed
- Standardized `StorageEntryMetadata`, `StorageEntryMetadataEntity`, and `StorageEntryMetadataFilter` around `(StorageProvider, StorageEntryType, Location, Identifier, Context, SizeBytes, CreatedAt/CreationTimestamp, FileName)` and extracted `StorageEntryResultMapper` as a pure DI mapper for `StorageEntryResultData`.
- Consolidated `LocalFileStorageService`, `AwsS3FileStorageService`, and `BlobStorageFileStorageService` directory, partition, spooling, and listing logic into `FileStorageServiceBase` and `CloudFileStorageServiceBase`.
- Made `StrainFileLocation` and `StressFileLocation` optional on `ExperimentalDataGroupRequest` when paired storage entry IDs are provided, and updated `ExecuteBatchExperimentalDataPipeline` to resolve ID-based inputs inline during enumeration via `ExperimentalDataGroupLocationResolver` (logging per-group errors and continuing while preserving `202 Accepted`).
- Redesigned `MelloSilveiraTools.WebUi` (`Home.razor`, `ExperimentalWorkbenchTab`, `MechanicsWorkbenchTab`, `StorageWorkbenchTab`, `PluginsWorkbenchTab`, and responsive wide-screen `.container` styling in `app.css`), set `HttpClient.Timeout = Timeout.InfiniteTimeSpan` (`Program.cs`), aligned local dev URLs to `24263`/`26324` (`launchSettings.json`), updated `biomechanics-charts.js` (`ResizeObserver`, `clearChart`, `{ notMerge: true }`, sensitivity `dataZoom`), and aligned `ExperimentalUploadResponseDto` / `SampleDatasetDto` with redacted anonymous `Location` handling.
- Added `**/secrets.json` to `.gitignore` and registered `.gitignore`, `global.json`, and `.github/workflows/release_main.yml` as solution items in `MelloSilveiraTools.sln`.
### Fixed
- Fixed swapped `(Context, pipelineIdentifier)` order in `ExperimentalDataFileWriterStep.CreateAsync` so artifacts persist under the canonical `{Identifier}/{Context}/{FileName}` layout.
### Breaking
- Replaced `protected abstract ExecutePipeline<TRequest, TInput, TOutput>.MapToInput(TRequest)` with `protected abstract ResolveInputAsync(TRequest, CancellationToken)` returning `Task<Result<TInput>>`.
- Removed optional `= null` default on the `ILogger` constructor parameter in `RootFinding`, `BisectionMethod`, and `StepByStepMethod` (`MelloSilveiraTools.Mathematics`).
- Removed the unused `DateTimeOffset creationTimestamp` parameter from `PluginSubmissionPersistence.WriteAndPersistAsync` (`MelloSilveiraTools.Plugins`).
- Removed `Directory`, `IsFile`, and `IsDirectory` from `StorageEntryMetadata`, removed `Directory` and `ExtractDirectory` from `StorageEntryMetadataEntity`, and removed `Directory` from `StorageEntryMetadataFilter` and migration `0003_add_identifier_context_to_storage_entry_metadata.sql`.
- Simplified `IFileStorageService` and `FileStorageServiceBase`: merged `ListFilesAsync` and `ListEntriesAsync` into `ListEntriesAsync(identifier, context, StorageEntryType? entryType = null, cancellationToken)`, removed `ExtractDirectory` and redundant 3-arg `(identifier, context, fileName)` overloads of `OpenReadAsync`/`ExistsAsync`/`GetMetadataAsync`/`DeleteAsync`/`ComputeSha256Async`/`MoveAsync`, dropped `Directory` from `WriteAndHashAsync` tuple output, and strictly enforced non-empty `Identifier` and `Context` partitions across all storage providers.
- Removed optional `= null` defaults and redundant `Identifier`/`Context` properties from `StorageEntryResultData` (now read via `StorageEntryResultData.Metadata`).

## [3.0.0] - 2026-11-27
### Added
- **Turnkey Quickstart, Web Workbench & Multi-Platform Launcher (`WebApi.Host`, `WebUi`, `Launcher`, `Docker`, `CI`)**:
  - Added the `MelloSilveiraTools.WebApi.Host` API server (REST/Minimal APIs, OpenAPI/Swagger, JWE authentication, bundled ligament sample dataset, and real-time NDJSON streaming) alongside the Blazor WebAssembly `MelloSilveiraTools.WebUi` workbench featuring an overview Home screen, interactive Apache ECharts visualizations, experimental fitting/sweep tools, mechanics/fatigue calculators, storage explorer, and plugin moderation.
  - Added dual local HTTP (`26324`) and HTTPS (`24263`) endpoint support via native Kestrel (`https-cert.pfx` configured in `appsettings` at the application root) and `UseForwardedHeaders`, with the Launcher prompting users for a custom `.pfx` certificate or generating a local one on demand.
  - Added the standalone cross-platform `MelloSilveiraTools.Launcher` CLI and GitHub Actions release workflow (`.github/workflows/publish_launcher_executables.yml`) for `win-x64`, `win-arm64`, `osx-x64`, `osx-arm64`, `linux-x64`, and `linux-arm64` that checks or installs prerequisites (PostgreSQL, Docker, `.NET 10`, Git), reuses existing Docker PostgreSQL containers, resolves port conflicts interactively, clones the chosen branch, runs and cleans up migrations, and launches the application.
- **Database Schema Migrator (`Database.Migrator`)**:
  - Added a standalone DbUp CLI runner and Docker image executing contextual PostgreSQL migrations (`All`, `Common`, `Optimizations`, `Plugins`) for users, storage metadata, curve fits, simulations, parametric sweeps, and plugin governance.
- **Biomechanics Optimization, Sensitivity Analysis & Mechanics APIs (`MechanicsOfMaterials`, `Optimizations`, `Mathematics`)**:
  - Added single and parallel/sequential batch experimental data processing pipelines (automated phase segmentation, constrained ALGLIB/MathNet constitutive parameter fitting with confidence intervals, and real-time NDJSON progress streaming).
  - Added One-At-A-Time (OAAT) parametric sensitivity sweep pipelines (`ParametricSweepPipeline` and `ExecuteParametricSweepFromExperimentalDataCommand`) with numerical asymptote detection and variable-partitioned CSV export, plus `ExponentialIntegralFunction` and `VandermondeLeastSquares` analytical polynomial fitting.
  - Added `GetMechanicalModelsCommand` (returning representative example JSONs for constitutive parameters and outputs across static and plugin models) and `ExecuteSpecimenAnalysisCommand` (with REST/Minimal API endpoints) for direct 3D specimen load-sharing analysis and classical fatigue calculations.
- **Multi-Provider Storage, Pipeline Telemetry & Host Operations (`Core`, `Database`, `WebApi`)**:
  - Added unified `IFileStorageService` providers (`Local`, `DFS`, `Azure Blob`, `AWS S3`) with streaming CSV/upload helpers and `FileStorageHealthCheck`.
  - Added `IPipelineProgressNotifier` for bounded NDJSON progress streaming, lossless `DataflowFanOut`, and `IEnumerablePipelineStep<TIn, TOut>`.
  - Added `PostgresHealthCheck`, `CheckHealthCommand` (`GET /api/health`), rate limiting (`AddDefaultRateLimiting`), CORS configuration (`AddDefaultCors`), and JWE user authentication endpoints (`Register`, `Login`, `RefreshToken`, `ValidateToken`, `GET /api/v1/auth/me`).
- **Community Plugin Governance (`Plugins`)**:
  - Added storage-agnostic collectible assembly loading (`PluginLoadContext`), community submission and superuser moderation workflows (`SubmitPlugin`, `ApprovePluginSubmission`, `RejectPluginSubmission`, `CancelPluginSubmission`, `InspectPlugins`), and strict managed IL-only assembly validation.
- **JOSS Publication Readiness & Community Governance (`CI`, `Docs`)**:
  - Re-licensed the repository under `GPL-3.0-or-later`, added the JOSS manuscript (`paper/paper.md`, `paper/paper.bib`, `.github/workflows/draft-pdf.yml`), community governance files (`CODE_OF_CONDUCT.md`, `CONTRIBUTING.md`, GitHub issue templates), root and per-package `README.md` guides, NuGet package validation (`Directory.Build.targets`), and `coverlet.runsettings` coverage rules.
### Changed
- **Native AOT Compatibility & Pure Npgsql Persistence (`Core`, `Database`, `WebApi.Host`)**:
  - Replaced Dapper with pure `Npgsql` (`NpgsqlSlimDataSourceBuilder` and single-round-trip `NpgsqlBatch` queries), added trimming/AOT annotations and compiled-expression fallbacks, and standardized `TimeProvider` injection across services and pipelines.
- **Unified Domain Contracts & Pipelines (`Core`, `MechanicsOfMaterials`, `Optimizations`, `Plugins`, `WebApi`)**:
  - Standardized `StorageEntryMetadata` and `PluginInfo` models across storage, database, plugin, and WebUi layers, and unified simulation/CSV output writing around `IFileStorageService`.
  - Converted `IValidator<T>` to `ValueTask<Result> ValidateAsync(...)`, standardized `Result` factory methods, enforced explicit `CancellationToken` passing outside request DTOs, and replaced static service helpers with DI-registered singletons.
  - Replaced legacy Morris sensitivity prototypes with the unified OAAT `ParametricSweepPipeline` and converted `PipelineFactory` into an injectable singleton service.
### Breaking
- **Core, Storage & Pipeline Contracts (`Core`, `Database`, `MechanicsOfMaterials`, `Optimizations`, `Plugins`, `WebApi`)**:
  - Replaced `IFileManager`/`FileMetadata` with `IFileStorageService`/`StorageEntryMetadata`, standardized `Result`/`CommandBase` and `ValueTask<Result> IValidator<T>.ValidateAsync`, and removed Dapper (`DynamicParameters`, `DbDataReaderExtensions`).
  - Replaced `IProgress<PipelineProgressEvent>` with DI-injected `IPipelineProgressNotifier`, converted `PipelineFactory` from static to singleton, removed static service helpers from `PluginFileProcessor` and `UserContextMiddleware`, and replaced `CurveFittingController`/`FitCurve` with the unified `ExperimentalData` and `ParametricSweep` pipelines.
### Fixed
- **SQL Generation, Numerical Stability & Serialization (`Core`, `Database`, `Mathematics`, `MechanicsOfMaterials`, `Optimizations`, `Plugins`, `WebApi`)**:
  - Fixed `PostgresSqlProvider` `INSERT`/`TryInsert`/`BulkInsert`/`UPDATE` generated column handling (`id`, `creation_timestamp`) and FK join alias disambiguation.
  - Fixed culture-invariant `Vector3D` parsing/formatting (`CultureInfo.InvariantCulture`), JSON reference cycles and polymorphic JSON serialization/deserialization on `Function` and `PronySeries`, `LogarithmicCurveFitter` zero-based indexing, `ConstantFunction`/`FunctionFactory` edge cases, `ResultExtensions` immutable record chaining, and file-handle scoping in `JsonFilePluginCachePersistence`.
  - Fixed `WriteLineAsNdJsonAsync` NDJSON serialization in `WebApi` to honor configured `JsonSerializerOptions` with string enum conversion, and improved test isolation and reliability across unit and PostgreSQL acceptance suites.
### Security
- **PostgreSQL Row-Level Security & Platform Hardening (`Core`, `Database`, `Database.Migrator`, `WebApi`, `Plugins`)**:
  - Enforced per-operation PostgreSQL Row-Level Security (RLS) separating public reference datasets from private authenticated workspaces and superuser moderation, backed by startup non-superuser role validation.
  - Removed privilege claims from JWE tokens in favor of live database user/superuser checks in `UserContextMiddleware`, migrated password hashing to BCL `Rfc2898DeriveBytes.Pbkdf2`, hardened `LocalFileStorageService` against path traversal and case-collision escapes, and enforced `CorFlags.ILOnly` / `AllowUnmanagedDlls = false` on plugin assemblies.

## [2.0.0] - 2026-10-08
### Added
- `LogarithmicFunction` in `MelloSilveiraTools.Mathematics.Functions`.
- `CsvStreamReader` in `MelloSilveiraTools.Core.Managers.File`: High-performance, zero-allocation streaming CSV reader utilizing native `System.IO.Pipelines.PipeReader` and `System.Buffers.Text.Utf8Parser`. Returns parsed numerical rows as `double[]`, supporting arbitrary column counts, custom delimiters, empty line skipping, and header/invalid line filtering.
- **New Package: `MelloSilveiraTools.MechanicsOfMaterials.Optimizations`**:
  - High-throughput experimental data processing and segmentation engine (`IExperimentalDataService`, `ExperimentalDataService`):
    - Stream processing with persistence and segmentation: `ProcessAsync(identifier, outputFileUri, strainStream, stressStream, options)` returns `Result<(string OutputFileName, CurveSegment[] CurveSegments)>`, consuming numerical streams and driving a reactive TPL Dataflow pipeline via `PipelineFactory.StartDataflow`, `ExperimentalDataSegmenterStep`, `AddBroadcastStep`, `ExperimentalDataFileWriterStep`, `AddGroupWhileStep`, and `CurveSegmentBuilderStep`.
    - Sliding-window segment classification supporting continuous stream processing of strain and stress tests into classified segments (`Ramp`, `Relaxation`, `Descent`, `Recovery`).
    - Buffer pooling using `ArrayPool<ExperimentalDataPoint>.Shared` with safe return in `finally`, eliminating heap allocations during continuous point streaming.
    - Remainder buffer processing on stream completion to prevent dropping trailing points that do not reach a full `BufferSize`.
    - Robust `SliceBuffer` algorithm supporting 3-phase interior transitions (`startIndex > 0 && endIndex < bufferCount - 1`), eliminating `InvalidOperationException` when phase boundaries occur interior to a single buffer window.
    - Precomputed single `timeDelta` per point in `BuildProcessedDataPoint`.
    - `ExperimentalDataSettings`: Topology execution settings configuring `FileWriterOptions`, `GroupingOptions`, `SegmentBuilderOptions`, and `SegmenterOptions` via `PipelineStepOptions`.
    - `ExperimentalDataSegmenterStep`: Dedicated `IAsyncEnumerablePipelineStep<(Stream StrainStream, Stream StressStream), SegmentedDataPoint>` and `IAsyncDisposable` ingesting CSV streams and yielding classified `SegmentedDataPoint` items.
    - `ExperimentalDataFileWriterStep`: Dedicated `IAsyncPipelineStep<SegmentedDataPoint, SegmentedDataPoint>` and `IAsyncDisposable` persisting processed data points to a CSV file.
    - `CurveSegmentBuilderStep`: Dedicated `ISyncPipelineStep<SegmentedDataPoint[], CurveSegment>` transforming grouped data points into classified curve segments with downsampling.
  - Extensible curve fitting suite: `ICurveFitter` interface with `MathNetCurveFitter` and `AlglibCurveFitter` (bundled ALGLIB):
    - `CurveFitProfile` enum (`Automatic`, `Standard`, `RuleConstrained`) providing domain-agnostic optimization routing.
    - `AlglibCurveFitter` multi-strategy engine:
      - `Standard`: Executes local gradient optimization via `alglib.minbleic` (L-BFGS with bounds) for fast quadratic convergence on smooth analytical curves.
      - `RuleConstrained`: Executes derivative-free global optimization via `alglib.mindf` with GDEMO (Success-History Based Differential Evolution / SHADE), supporting short-circuit boolean constraint rejection (`1e12` barrier) without numerical gradient distortion.
      - `Automatic`: Automatically resolves to `RuleConstrained` if boolean validation rules are present, defaulting to `Standard` otherwise.
    - Centralized determination coefficient computation (`CalculateRSquared`) in `CurveFitterBase` ($R^2 = 1 - \frac{SSR}{SST}$).
    - `CurveFitOutput`: Exposes `RSquared` metric alongside `OptimizedParameters`, `FinalError`, and `Iterations`.
    - `CurveFitInput` and `MathematicalCurveFitInput`: Added `Profile`, boolean domain rule validation delegate `ValidateParameters: Func<double[], bool>?`, `TargetRSquared: double?`, and `PopulationMultiplier: int`.
    - Integrated physical domain rules into `FungRelaxationOnlyCurveFitterStep` (fast relaxation time < slow relaxation time) and `SimplifiedFungRelaxationOnlyCurveFitterStep` (ordered Prony series decay times).
  - Global sensitivity analysis via Morris Elementary Effects Method: `MorrisAnalyzer`, `MorrisInput`, `MorrisOutput`, `MorrisMetrics`, `MorrisPoint`, `MorrisParameterBoundary`, and `ExpressionPathResolver`.
  - Optimization Web API commands & endpoints: `FitCurve`, `FitCurveRequest`, `FitCurveResultData`, `ParameterGroupResultData`, `OptimizationOptionsRequest`, and `CurveFittingController`.
  - Domain models for optimization: `CurveFitInput`, `CurveFitResult`, `CurveSegment`, `ExperimentalDataPoint`, `SegmentType`, `ExperimentalDataProcessingOptions`, `ProcessedDataPoint`, `SegmentedDataPoint`, `OptimizationOptions`, and parameter range models (`RangeFunction`, `RangeParameters`, `RangePowerLaw`, `RangePronySeries`, `RangeReducedRelaxationFunction`).
  - Added missing properties `Identifier`, `RampTime`, `ExperimentalStress`, `TimeStep`, `TimePoints`, and `Simulation` to `MechanicalModelCurveFitOutput` to support forward simulation.
  - Real-time streaming Experimental Data Processing Pipeline (`IExperimentalDataProcessingPipeline`, `ExperimentalDataProcessingPipeline`):
    - Reactive DAG stream topology in `ProcessAsync(input, cancellationToken)` returning a `Result<string>` containing the processing run identifier.
    - Continuous pipeline steps:
      - `ExperimentalDataDownsamplerStep`: Sequential streaming step (`IAsyncEnumerablePipelineStep<SegmentedDataPoint, SegmentedDataPoint>`) enforcing downsampling by `skipTimeStep`.
      - `CurveSegmentAccumulatorStep`: Real-time stateful accumulator step (`IAsyncEnumerablePipelineStep<SegmentedDataPoint, CurveSegment>`) grouping points by `SegmentType` without full-array batching overhead.
      - `IdentifierBuilderStep`: Deterministic identification step (`ISyncPipelineStep<MechanicalModelCurveFitOutput, string>`) computing a SHA-256 hash over model metadata, range, and polymorphic constitutive parameters.
      - `CurveFitOutputPersistenceStep`: Non-mutating database persistence step (`IAsyncPipelineStep<(string Identifier, MechanicalModelCurveFitOutput CurveFitOutput)>`) persisting fitted parameters via `IRepository.TryInsertAsync` using polymorphic `.GetType()` serialization.
      - `NumericalSimulationStep`: Forward numerical simulation step (`ISyncPipelineStep<MechanicalModelCurveFitOutput, MechanicalModelSimulationPayload>`) integrating material behavior through `IMechanicalModelCalculatorFactory`.
      - Parallel simulation analysis steps: `AsymptoteMonitoringStep` (detects steady-state relaxation asymptotes), `DeltaCalculatorStep` (computes comparative boundary deltas as `SimulationDeltaOutput`), and `MechanicalModelOutputFileWriterStep` (streams simulation time-histories to CSV).
      - `MechanicalModelOutputPersistenceStep`: Convergence persistence step (`IAsyncPipelineStep<MechanicalModelOutputPersistenceInput, string>`) computing a deterministic simulation hash and persisting `MechanicalModelSimulationEntity`.
    - `OptimizationJsonOptions`: Centralized JSON options provider (`OptimizationJsonOptions.SignificantFigures7`) using `SignificantFiguresDoubleJsonConverter(7)` across all optimization persistence steps.
    - Pipeline domain models: `ExperimentalDataProcessingInput`, `ExperimentalDataSegmenterInput`, `MechanicalModelOutputPersistenceInput`, and `SimulationDeltaOutput`.
- **Mechanics of Materials Facade & Type Cache**:
  - `IMechanicalModelCalculatorFactory`: Re-implemented matching SoftTissue project pattern, using `IMechanicalModelTypeResolver` to decouple model mappings.
  - `IMechanicalModelTypeResolver`: Interface and concrete keyed singleton implementations in `TypeResolvers/` for every mechanical model.
  - Generic input architecture (`GenericMechanicalModelInput` and `MechanicalModelCalculatorFacade`) updated to use the factory with keyed DI resolvers.
- **Pipelines Engine (`MelloSilveiraTools.Core.Pipelines`)**:
  - `IPipelineStep`: Core non-generic metadata contract defining `string Name { get; }` for telemetry, distributed tracing, and fault localization.
  - `IAsyncPipelineStep<in TIn>`: Consumer/terminal asynchronous execution contract (`Task ExecuteAsync(TIn input, CancellationToken ct)`) implementing `IAsyncDisposable`.
  - `IAsyncPipelineStep<in TIn, TOut>`: Asynchronous execution contract (`Task<TOut> ExecuteAsync(TIn input, CancellationToken ct)`) implementing `IAsyncDisposable`.
  - `ISyncPipelineStep<in TIn, out TOut>`: Synchronous execution contract (`TOut Execute(TIn input)`) implementing `IDisposable` without `IAsyncDisposable` inheritance.
  - `IAsyncEnumerablePipelineStep<in TIn, out TOut>`: Streaming 1-to-many execution contract (`IAsyncEnumerable<TOut> ExecuteAsync(TIn input, CancellationToken ct)`) implementing `IAsyncDisposable`.
  - `PipelineFactory`: Unified factory entry point for building streaming push-based (TPL Dataflow) and request/response pull-based (Fluent) execution pipelines.
  - TPL Dataflow Pipelines (`IDataflowPipelineBuilder<T>`, `IDataflowPipeline<T>`):
    - Fluent stage configuration: `.AddStep()` (overloaded for sync, async, and `IAsyncEnumerable`), `.AddDataMapping()`, `.AddForkingStep()`, `.AddFilterStep()`, `.AddGroupWhileStep()`, `.AddCollectAllStep()`, `Fork` (2-way and 3-way, accepting branch delegates or step instances directly), `AddBroadcastStep` (side-effect observer and mapped transform observer), and `BuildTerminal()`.
    - Completion propagation: `DataflowExtensions.LinkTo` C# 13 extension members overriding TPL Dataflow defaults with `PropagateCompletion = true` on block linkages, guaranteeing automatic and graceful graph draining on `pipeline.Complete()`.
    - Resource cleanup: `DataflowPipeline<TIn>.DisposeAsync` encloses step disposal in a `try ... finally` block, ensuring all `IDisposable` and `IAsyncDisposable` step resources are reclaimed even if graph completion faults.
    - Integrated resilience: dead-letter queue routing (`WithDeadLetterQueue()`) to isolate faulted items without halting pipeline throughput, and bounded capacity backpressure (`PipelineStepOptions.MaxBufferSize`).
    - Telemetry and tracing: OpenTelemetry `ActivitySource` tracing and structured Serilog logging via `TelemetryExtensions`.
  - Fluent Pipelines (`IFluentPipelineBuilder`, `IFluentPipeline<TIn, TOut>`): Composable sequential step execution for request/response operations with `.AddStep()` supporting sync, async, and streaming steps.
- **Command Pattern Infrastructure (`MelloSilveiraTools.Core.Application.Commands`)**:
  - Unified command hierarchy replacing legacy `OperationBase`: `CommandBase<TRequest, TResult>`, `CommandBaseWithData<TRequest, TData>`, `ListedCommandBase<TRequest, TData>`, `PagedCommandBase<TRequest, TFilter, TData>`, `CommandBaseWithDefaultResponse<TRequest>`, `CommandBaseWithoutRequest<TResult>`, and `DefaultCommandBase`.
  - Integrated request validation via `IValidator<TRequest>`.
- **Result Monad (`MelloSilveiraTools.Core.Models`)**:
  - Domain-agnostic Result monad replacing `OperationResponse`: `ResultBase`, `Result`, `Result<T>`, `ListedResult<T>`, and `PagedResult<T>`.
  - Rich error tracking with `ResultError`, `StatusCode` enum, and functional flow branching (`OnSuccess`, `OnError`, `Match`).
  - Response projection extensions: `ToHttpResult` (ASP.NET Core minimal APIs `IResult`), `BuildHttpResponse` (MVC `JsonResult`), and asynchronous variants (`ToHttpResultAsync`, `BuildHttpResponseAsync`).
  - Asynchronous client result contract `AsyncResult<T>` for `ApiServiceAgentBase`.
- **Dynamic Service Providers & Service Locator (`MelloSilveiraTools.Core.Providers`)**:
  - Extracted `IDynamicServiceProvider` and `InMemoryDynamicServiceProvider` into `MelloSilveiraTools.Core.Providers.Dynamics` for runtime service registration and dynamic resolution.
  - Added thread-safe `ServiceLocator` singleton for global service lookup.
- **Web API & Middleware Modernization**:
  - `ExceptionHandlingHttpMiddleware` replacing `ExceptionHandlingMiddleware`, with dedicated handling for `NdjsonException` to preserve streaming response integrity.
  - Minimal API endpoint mappings: `AddEndpoints`, `CrudEndpoints`, `StreamEndpoints`.
  - Migrated CRUD operations to the new Command pattern (`AddEntity`, `DeleteEntity`, `ReadEntityById`, `ReadEntityPaged`, `UpdateEntity`).
- **Dynamic Plugins Subsystem**:
  - Migrated plugin operations to the new Command pattern (`ClearPluginCache`, `PersistPluginCache`, `RestorePluginCache`, `GetPlugins`, `LoadPlugins`, `ReloadPlugins`).
  - Added `PluginValidator` implementing `IValidator<PluginsRequest>`.
- **Mechanics of Materials Facade & Type Cache**:
  - `IMechanicalModelCalculatorFacade` and `MechanicalModelCalculatorFacade` for dynamically resolving model calculators based on runtime `ConstitutiveParameters` types.
  - `IMechanicalModelTypeCache` and `MechanicalModelTypeCache` for thread-safe caching of mechanical model types and calculators.
- `ConstitutiveParameters` abstract base record acting as the foundational domain constraint for all mechanical and viscoelastic material properties.
- `IRepository.TryInsertAsync<TEntity>(TEntity, CancellationToken)` — insert-or-get-existing semantics. Returns `(Inserted, Id)`; on unique-key conflict leaves the existing row intact and returns its primary key. Atomic single statement (CTE + UNION ALL). Requires the entity to declare at least one `[UniqueColumn]` property; otherwise throws `InvalidOperationException`.
- `ISqlProvider.GetTryInsertSql<T>()` plus the `TryInsertTemplate.sql` resource that backs it.
- `IRepository.GetByUniqueColumnAsync<TEntity>(object, CancellationToken)` — typed lookup by the entity's single `[UniqueColumn]`-annotated column. Returns the entity or `null`. Removes the need to declare a `FilterBase`-derived filter just for unique-column lookups (common pattern when the unique column is a hash-based identifier produced by a database trigger). Throws `InvalidOperationException` when the entity has zero or more than one `[UniqueColumn]` property.
- `ISqlProvider.GetSelectByUniqueColumnSql<T>()`. The generated SQL binds the value to the literal parameter name `@UniqueColumnValue` regardless of the underlying property name.
- `EnumerableExtensions.ForeachAsync<T>(...)` and `Foreach<T>(...)` overloads supporting structured telemetry via `ILogger` instead of using raw `Console.WriteLine`. Exceptions captured inside these overloads are logged as errors alongside a context dictionary containing the specific failed item, preventing complete loop degradation while maintaining tracking.
- Integrated standard `Microsoft.Extensions.Logging` across all packages, backed by Serilog for structured JSON file logging.
- `BoundaryStatisticalSummary`, `BoundaryValues` and `BoundaryValue` types to capture the statistical distribution of boundary conditions.
- FileManager service to build a file with timebased name.
### Changed
- Refactored `ICurveFitter` and its implementations to support functions with multiple independent variables.
- Updated `Schapery` and `Fung` constitutive model implementations in alignment with specialized bibliographies.
- Refactored mechanical model curve fitter steps (e.g., `SchaperyRelaxationOnlyCurveFitterStep`, `FungCurveFitterStep`) to streamline pipeline integration and yield `MechanicalModelCurveFitOutput`, replacing previous base abstractions.
- Validated and maintained Fung QLV 1D model objective function curve fitting mapping via inline lambdas in `FungRelaxationOnlyCurveFitterStep`, adhering to the established architectural standard without redundant file generation.
- All mechanical model calculators (e.g., `SchaperyModelCalculator`, `FungModelCalculator`, `ModifiedSuperpositionMethodCalculator`, `LinearModelCalculator`) now isolate and route physical properties through the `input.ConstitutiveParameters` property instead of reading them directly from a flattened input object.
- `Expression` abstract class in `MelloSilveiraTools.Mathematics` renamed to `MathExpression`.
- `Vector3DExtension` renamed to `Vector3DExtensions`.
- Renamed enum `MechanicalBehaviorType` to `LoadResponseRelationship` across the domain, attributes, steps, models, and caches.
- `MechanicalModelCurveFitOutput`: Renamed `Precision` property to `RSquared` for domain consistency with `CurveFitOutput` ($R^2 = 1 - \frac{SSR}{SST}$); updated XML doc comment replacing invalid HTML entity `&sup2;` with `²`.
- `MechanicalModelStepFactory`: Handled empty `TargetSegments` collection (`[]`) matching default model behavior instead of throwing `ArgumentException`.
- Refactored `ExperimentalDataProcessingPipeline` to log errors when `pipeline.SendAsync` fails instead of returning an error result, maintaining execution continuity.
- Extracted `ExperimentalDataProcessingInput` and `ExperimentalDataSegmenterInput` from `ExperimentalDataProcessingPipeline.cs` into standalone model files under `Pipelines/ExperimentalData/Models/`.
- **`EnumerableExtensions.ForeachAsync<T>(...)` and `Foreach<T>(...)` safety regression fallback**: The vanilla overload without an `ILogger` parameter no longer swallows and suppresses internal iteration exceptions; it now bubbles up failures directly to the caller, adhering to standard sequential execution expectations.
- Enums to inherit from int.
### Breaking
- **OperationBase Architecture Deprecation & Replacement with Command Pattern**: Removed `OperationBase`, `OperationRequestBase`, and `OperationResponse` in `MelloSilveiraTools.WebApi`. All application operations (CRUD and Plugins) now inherit from `CommandBase<TRequest, TResult>` (or its specialized variants in `MelloSilveiraTools.Core.Application.Commands`) and return `Result<T>` instead of `OperationResponse`.
- **OperationResponse Replacement with Result Monad**: Completely removed `OperationResponse` and `OperationResponseExtensions`. Migrated all controller endpoints, minimal APIs, and `ApiServiceAgentBase` to `Result<T>`, `ListedResult<T>`, and `PagedResult<T>`.
- **Dynamic Service Provider Relocation**: Moved `IDynamicServiceProvider` and `DynamicServiceProvider` (renamed `InMemoryDynamicServiceProvider`) from `MelloSilveiraTools.Plugins.Infrastructure.Providers` to `MelloSilveiraTools.Core.Providers.Dynamics`.
- **ExceptionHandlingMiddleware Replacement**: Replaced `ExceptionHandlingMiddleware` with `ExceptionHandlingHttpMiddleware`.
- **Removal of LoadSharing Module**: Removed `ILoadSharingCalculator`, `LoadShare1DTissueThreeDimensionalSpaceCalculator`, and related load-sharing models (`MechanicalSystem`, `LoadSharingConsideration`, `LoadSharingResult`, `SpecimenLoadSharingResult`, `FailureCondition`) from `MelloSilveiraTools.MechanicsOfMaterials`.
- **Mathematics Expression & Differentiation Renaming**: Renamed `Expression` to `MathExpression`, and `IDerivative` / `Derivative` to `IDifferentiation` / `Differentiation`.
- **Architectural Overhaul (Mechanical Models Input).** Introduced a strong-typed generic constraint for mechanical model inputs. All `IMechanicalModelCalculator` and `IViscoelasticModelCalculator` interfaces and their implementations now strictly require the wrapper `MechanicalModelInput<TConstitutiveParameters>` instead of specific inherited flat input classes.
- **Constitutive Parameters Renaming & Inheritance.** Specific model input classes were refactored into parameter records inheriting from the newly introduced `ConstitutiveParameters` base class:
  - `MaxwellModelInput` → `MaxwellConstitutiveParameters`
  - `ModifiedSuperpositionMethodInput` → `ModifiedSuperpositionMethodConstitutiveParameters`
  - `SchaperyModelInput` → `SchaperyConstitutiveParameters`
  - `QuasiLinearModelInput<T>` → `QuasiLinearConstitutiveParameters<T>`
  - `SimplifiedFungModelInput` → `SimplifiedFungConstitutiveParameters`
  - `FungModelInput` → `FungConstitutiveParameters`
- **Mechanical Model Facade Initialization.** `MechanicalModelCalculatorFacade`'s reflection engine was updated to unpack the new generic architecture. Consumers instantiating the Facade must now provide the non-generic base `MechanicalModelInput`, which internally carries the strongly-typed `ConstitutiveParameters`.
- `MechanicalBehaviorType` → `MechanicalBehaviorType`.  
- **Namespace flattening (Core).** Removed the `Domain.` and `Infrastructure.` segments from every `MelloSilveiraTools.Core` namespace:
  - `MelloSilveiraTools.Core.Domain.Models.*` → `MelloSilveiraTools.Core.Models.*`
  - `MelloSilveiraTools.Core.Domain.Services.*` → `MelloSilveiraTools.Core.Services.*`
  - `MelloSilveiraTools.Core.Infrastructure.Caching.*` → `MelloSilveiraTools.Core.Caching.*`
  - `MelloSilveiraTools.Core.Infrastructure.Logger.*` → `MelloSilveiraTools.Core.Logger.*`
  - `MelloSilveiraTools.Core.Infrastructure.ResiliencePipelines.*` → `MelloSilveiraTools.Core.ResiliencePipelines.*`
  - `MelloSilveiraTools.Core.Infrastructure.Services.Email.*` → `MelloSilveiraTools.Core.Services.Email.*`
  - `MelloSilveiraTools.Core.Infrastructure.Services.Encryption.*` → `MelloSilveiraTools.Core.Services.Encryption.*`
- **Namespace flattening + rename (Database).** Removed `Domain.` and `Infrastructure.` segments and renamed `Infrastructure.Database` → `RelationalDatabase` (signals room for non-relational stores in the future):
  - `MelloSilveiraTools.Database.Domain.Repositories.*` → `MelloSilveiraTools.Database.Repositories.*`
  - `MelloSilveiraTools.Database.Infrastructure.Database.Attributes.*` → `MelloSilveiraTools.Database.RelationalDatabase.Attributes.*`
  - `MelloSilveiraTools.Database.Infrastructure.Database.Models.*` → `MelloSilveiraTools.Database.RelationalDatabase.Models.*`
  - `MelloSilveiraTools.Database.Infrastructure.Database.Repositories.*` → `MelloSilveiraTools.Database.RelationalDatabase.Repositories.*`
  - `MelloSilveiraTools.Database.Infrastructure.Database.Settings.*` → `MelloSilveiraTools.Database.RelationalDatabase.Settings.*`
  - `MelloSilveiraTools.Database.Infrastructure.Database.Sql.*` → `MelloSilveiraTools.Database.RelationalDatabase.Sql.*`
  - `MelloSilveiraTools.Database.Infrastructure.ResiliencePipelines.*` → `MelloSilveiraTools.Database.ResiliencePipelines.*`
- **WebApi Commands folder restructure.** `Add*.cs`, `DeleteEntity*.cs`, `ReadEntity*.cs` and `UpdateEntity*.cs` moved from `Application/Commands/` (flat) into `Application/Commands/Crud/{Add,Delete,Read,Update}/`. Namespace updates required: `MelloSilveiraTools.WebApi.Application.Commands.Add` → `MelloSilveiraTools.WebApi.Application.Commands.Crud.Add` (and equivalents for Delete / Read / Update).
- **Calculator response contract realignment (Result vs Output).** Renamed all calculator execution response classes from `*Result` to `*Output` across the engine domain (e.g., `MechanicalModelResult` → `MechanicalModelOutput`, `FatigueResult` → `FatigueOutput`, `NumericalMethodResult` → `NumericalMethodOutput`). This breaking change decouples pure mathematical data structures from the application's Result pattern pipeline, establishing that calculator blocks emit raw numerical projections rather than operation-status monads. Consumers invoking calculator engines must update their variable declarations and type bindings to the new `*Output` contract.
- `IRepository.TryInsertAsync` to return `Result<long>` instead of tuple `(bool, long)`.
- **Custom Logger Abstraction Removed:** Removed the custom in-house logging abstraction (`MelloSilveiraTools.Core.Infrastructure.Logger.ILogger`, `LocalFileLogger`, `LoggerBase`, and `LoggerSettings`). Consumers must migrate their constructors to use the standard `Microsoft.Extensions.Logging.ILogger<T>`.
- **Curve Fitting Modernization**:
  - `CurveFitInput`: Replaced legacy scalar penalty delegate `EvaluateConstraintsAndPenalties` with short-circuit boolean rule validator `ValidateParameters`, added `Profile`, `TargetRSquared`, and `PopulationMultiplier`.
  - `CurveFitOutput`: Extended record constructor to include `double RSquared`.
  - `AlglibCurveFitter`: Primary constructor now requires `ILogger<AlglibCurveFitter>` for structured failure reporting and diagnostics.
  - `ExperimentalDataPersistenceStep`: Updated execution return type to `Task<MechanicalModelCurveFitOutput>` (returning `output with { Identifier = identifierHash }`) to maintain model pipeline continuity.
  - `LinearModelCalculator`, `ModifiedSuperpositionMethodCalculator`, and `SchaperyModelCalculator`: Corrected `IntegralInput` parameter ordering (`new IntegralInput(time, input.TimeStep)`).
### Removed
- `MelloSilveiraTools.WebApi.Application.Operations.*`: Removed legacy `OperationBase`, `OperationRequestBase`, `OperationResponse`, and old operation classes.
- `MelloSilveiraTools.WebApi.ExtensionMethods.OperationResponseExtensions` and `ResultExtensions`.
- `MelloSilveiraTools.MechanicsOfMaterials.Calculators.LoadSharing.*` and associated models.
- `DifferentialEquationMethodFactory` in `MelloSilveiraTools.Mathematics` (differential equation solvers are now resolved via Keyed DI or direct dependency injection).
- `MelloSilveiraTools.Core.ExtensionMethods.DoubleExtensions` — the canonical implementation now lives at `MelloSilveiraTools.Mathematics.Extensions.DoubleExtensions`. Consumers that imported the Core variant must add a reference to `MelloSilveiraTools.Mathematics` and update the `using` directive.
- **Experimental Data Pipeline cleanup:** Removed obsolete properties `OutputTypeName`, `InitialTime`, `InitialStrain`, `InitialStress`, `FinalTime`, `FinalStrain`, `FinalStress`, `DeltaStrain`, `DeltaStress`, `DeltaStrainPercentage`, `DeltaStressPercentage`, and `HasReachedAsymptote` from `MechanicalModelSimulationEntity`.
- Removed `Asymptote` complex type from `MechanicalModelSimulationOutput`, replaced entirely by `AsymptoteTime`.
- Removed obsolete `EvaluateConstraintsAndPenalties` delegate from `CurveFitInput` and `MathematicalCurveFitInput` in favor of short-circuit boolean rule validation.
- Removed orphaned dead code struct `CurveSegmentBuilderInput`.

## [1.4.0] - 2026-05-01
### Added
- **Mathematics — function system.** `Function` abstract class (unidimensional f(x)) with lazy `Derivative` and `Integral` properties. Concrete implementations: `ConstantFunction`, `PolynomialFunction`, `ExponencialFunction`, `SineFunction`, `CosineFunction`, `PowerLaw`, `GenericFunction`. `FunctionFactory` creates instances by `FunctionType`.
- **Mathematics — expressions.** `Expression` abstract class (sum of multiple `Function` instances). `PronySeries` concrete expression: `f(x) = c + Σ aₙ·e^(aₙx)`.
- **Mathematics — numerical integration and differentiation.** `IIntegration` + `SimpsonRuleIntegration`; `IDerivative` + `Derivative` (finite-difference numerical derivative).
- **Mathematics — root-finding.** `IRootFinding` interface + `BisectionMethod`, `BrentMethod`, `RootFinding` (composite dispatcher), `StepByStepMethod`. `RootFindingInput` carries interval, tolerance and max-iteration settings. `NonConvergenceException` is thrown when the algorithm fails to converge.
- **Mathematics — statistics.** `IStatisticsCalculator` + `StatisticsCalculator`; `StatisticalData` result record.
- **Mathematics — 3D geometry and utilities.** `Point3D` and `Vector3D` value types; `Vector3DExtension` and `DoubleExtensions`; `UnitConverter`; `CustomMath` and `MathematicConstants` constant holders.
- **MechanicsOfMaterials — mechanical models.** Generic `IMechanicalModelCalculator<TInput>` interface (CalculateForce / CalculateDisplacement / CalculateStress / CalculateStrain) and `MechanicalModelCalculatorBase`.
  - *Elastic:* `IElasticModelCalculator` / `ElasticModelCalculator` + `ElasticModelInput` / `ElasticModelOutput`.
  - *Linear viscoelastic:* `ILinearModelCalculator` / `LinearModelCalculator`; `IMaxwellModelCalculator` / `MaxwellModelCalculator` + `MaxwellModelInput` / `MaxwellModelResult`.
  - *Non-linear viscoelastic:* `ISchaperyModelCalculator` / `SchaperyModelCalculator` + `SchaperyModelInput` / `SchaperyModelResult`; `IModifiedSuperpositionMethodCalculator` / `ModifiedSuperpositionMethodCalculator` + corresponding input/result.
  - *Quasi-linear viscoelastic:* `IQuasiLinearModelCalculator` / `QuasiLinearModelCalculator`; `IFungModelCalculator` / `FungModelCalculator` + `FungModelInput`; `ISimplifiedFungModelCalculator` / `SimplifiedFungModelCalculator` + `SimplifiedFungModelInput`; `ReducedRelaxationFunction` helper type.
- **MechanicsOfMaterials — load sharing.** `ILoadSharingCalculator` / `LoadShare1DTissueThreeDimensionalSpaceCalculator` — computes specimen displacement, angle, force projection and their derivatives within a 3-D system.
- **MechanicsOfMaterials — supporting types.** `MechanicalParameter` (displacement / strain / force / stress descriptor), `SpecimenParameter`, `Asymptote`, `AnalysisType`, `AnalysisResult`, `MechanicalModelType`, `MechanicalBehaviorType`, `ParameterNameConstant`, `MechanicalModelConstants`, `RampTimeConsideration`, `ViscoelasticEffect`, `AcceptedRange`, `LoadSharingConsideration`, `MechanicalSystem`, `FailureCondition`, `LoadSharingResult`, `SpecimenLoadSharingResult`.
- **MechanicsOfMaterials — attributes.** `MechanicalModelParameterAttribute` and `MechanicalModelParameterCalculationAttribute` for annotating model-parameter properties.
- **MechanicsOfMaterials — converter.** `IMechanicalParameterConverter` + `MechanicalParameterConverter`.
### Changed
- `MelloSilveiraTools.MechanicsOfMaterials` now takes a `ProjectReference` on `MelloSilveiraTools.Mathematics` (required by `ILoadSharingCalculator` which uses `Vector3D`). Consumers that install `MechanicsOfMaterials` without the meta-package will pull in `Mathematics` as a transitive dependency.

## [1.3.0] - 2026-04-26
### Added
- `OperationResponseExtensions.BuildHttpResponseAsync<T>(this Task<T>)` — async counterpart to `BuildHttpResponse`: awaits a `Task<T> where T : OperationResponse` and returns a `JsonResult` with the matching HTTP status code. Mirrors `ToHttpResultAsync` (minimal APIs) on the controller side.
- `ApiServiceAgentBase.GetStreamAsync<T>(requestUri, timeoutInMilliseconds, methodName, cancellationToken)` — protected `async IAsyncEnumerable<T>` for consuming NDJSON-streaming endpoints. Opens the response body with `HttpCompletionOption.ResponseHeadersRead`, deserializes each newline-delimited JSON record on arrival, and after the body is fully consumed validates the `X-Stream-Status: true` trailer written by `WriteNdjsonAsync` — logging an error when the trailer is absent.
- **Plugin architecture** for discovering, loading and hot-swapping external assemblies dropped into a configured folder, with their services automatically wired into the DI container:
  - File-based discovery: DLLs named `{name}.v{major}.{minor}.{patch}.dll` are scanned by `PluginFileProcessor`. Loaded files are moved to a `loaded/` subfolder.
  - `PluginVersion` (readonly record struct) with `Parse`/`TryParse`/`SafeParse` and full ordering operators.
  - Two-level `PluginCache` (level 1 = name, level 2 = version) tracking the pipeline `DiscoveredPlugin` -> `LoadedPlugin` -> `RegisteredPlugin` (`IsFullyLoaded`, `FullyLoadedAt`).
  - `IPluginTypeProcessor` extension point for consumer-supplied registration logic per base type, receiving a `PluginRegistrationContext` (`ForStartup` / `ForRuntime`) so the same processor can target either the static `IServiceCollection` or an `IDynamicServiceProvider`.
  - `IPluginService` (`PluginService`) with `LoadPluginsOnStartup` / `LoadPluginsOnRuntime`, `ReloadPluginsOnStartup` / `ReloadPluginsOnRuntime`, `GetPlugins`, `Clear`, `PersistCacheAsync`, `RestoreCacheAsync`.
  - `IPluginCachePersistence` registered as keyed services; the `{target}` route segment on cache endpoints picks the implementation at runtime. Built-in keys: `PluginCacheTargets.File` (JSON file) and `PluginCacheTargets.Database`. Consumers can register additional keyed implementations without touching the endpoints.
  - HTTP-friendly application operations under `Application/Operations/Plugins/`: `GetPlugins`, `LoadPlugins`, `ReloadPlugins`, `ClearPluginCache`, `PersistPluginCache`, `RestorePluginCache`.
  - `AddPluginServices(pluginSettings)` registers the whole stack and eagerly runs `LoadPluginsOnStartup` against the supplied `IServiceCollection` before returning, because the collection is sealed once the host is built.
  - `PluginOrchestratorBackgroundService` (registered automatically) periodically inspects the plugin folder, promotes newer versions through `LoadPluginsOnRuntime`, ignores files older than the currently-loaded version (logging a warning), and evicts obsolete cached versions, keeping the immediately-previous version until `PluginSettings.PreviousVersionRetention` elapses.
  - `PluginSettings`: `Directory`, `PollInterval` (default 30 s), `PreviousVersionRetention` (default 24 h), `DefaultCacheTarget` (default `PluginCacheTargets.File`, used when no HTTP `{target}` route value is available, e.g. inside the orchestrator).
- `Infrastructure.Logger.LocalFileLogger` is now a working implementation: appends one JSON entry per line, rolls daily and by size, retains the last N files. Configurable via the new `LoggerSettings` record (directory, file name prefix, daily roll, max file size, max retained files). `AddToolsServices` accepts an optional `LoggerSettings` parameter and falls back to `new LoggerSettings()` when omitted.
- `<example>` snippets to `OperationBase.ProcessAsync`, `IRepository.GetAsync` and `IFatigueCalculator.CalculateFatigueResult`.
- `<exception>` documentation across public surfaces that throw (`IAuthenticationTokenService.RefreshAsync`, `EnumerableExtensions.FirstWithoutValidate`, `TypeExtensions.GetDbTypeFromPropertyType`, `IRepository`).
- Minimal-API endpoint extensions (`MapCrud<TEntity, TFilter>`, `MapPluginEndpoints`, `WriteNdjsonAsync`) added alongside the existing controllers. Both styles are supported; controllers remain for backward compatibility.
### Fixed
- Postgres repository now honors the configured `CommandTimeout` on every command path (previously defaulted on some repositories).
- `unique_hash` computation for filter clauses is now stable across process restarts.
- Swagger generation picks up the correct calling assembly when multiple assemblies are loaded in the host.
- `JOIN` column resolution no longer leaks columns from unrelated tables when two entities share column names.
- `FilterClause` expansion correctly flattens nested groups and preserves operator precedence.
- `Force` (Mechanics of Materials): magnitude (`AbsoluteValue`) is now always consistent with `X`/`Y`/`Z` after `Sum`/`Subtract`/`Round`/`Divide`/`Abs`/`Create`.
- `EnumerableExtensions.FirstWithoutValidate` exception message corrected ("No element matched the predicate.").
### Changed
- `CrudController` (all four CRUD actions) and `CustomControllerBase.Add` now use the fluent `BuildHttpResponseAsync`.
- NuGet metadata populated on both `MelloSilveiraTools` and `MelloSilveiraTools.MechanicsOfMaterials` projects (PackageId, Description, Tags, README, license, symbols).
- Both packages now target `net10.0` (`MechanicsOfMaterials` was previously on `net9.0`).
- XML documentation is now generated and shipped inside the `.nupkg` so consumers get IntelliSense.
- Documented contracts that were previously implicit: `ISqlProvider` template placeholders (`#TABLE_NAME`, `#COLUMNS`, `#WHERE`, `#ORDERBY`, `#LIMIT`, `#OFFSET`, `#JOIN`, etc.); `PostgresSqlProvider` static cache lifetime and thread-safety; `PostgresRepository` resilience pipeline / timeout behavior; `ExceptionHandlingMiddleware` exception→status mapping; `AuthenticationJweTokenService` 32-byte UTF-8 key requirement; Newmark / Newmark-β stability characteristics in `IDifferentialEquationMethod`.
### Breaking
- `MelloSilveiraTools.MechanicsOfMaterials.Models.Force.AbsolutValue` renamed to `AbsoluteValue` (typo fix).
- `Force` `X`/`Y`/`Z`/`AbsoluteValue` setters are now `private`; `Force` instances are immutable after construction. Use `Sum`/`Subtract`/`Round`/`Divide`/`Abs`/`Create` to derive new instances.

## [1.2.1] - 2026-01-06
### Fixed
- `OperationBase` now uses a generic method instead of casting `OperationResponse` when handling unexpected errors.

## [1.2.0] - 2026-01-06
### Added
- `DifferentialEquationMethodFactory` and `CurveType` enum.
- `CreateSuccessOk` overload on `OperationResponseBase` that carries response data.
- `CreateConflict` and `CreateUnprocessableEntity` helpers on `OperationResponse`.
- `MelloSilveiraTools.MechanicsOfMaterials` companion package.
### Renamed
- `Fatigue` → `FatigueCalculator`.
- `GeometricProperty` → `GeometricPropertyCalculator`.
- `MechanicsOfMaterials` → `ConstitutiveEquationsCalculator`.

## [1.1.0] - 2025-11-29
### Added
- File-based `ILogger` implementation.
- `GetDeleteByPrimaryKeyQuery`, `GetSelectByPrimaryKeyQuery` and `GetUpdateByPrimaryKeyQuery` on `ISqlProvider`.
- Extension methods for Npgsql types, `IFormFile`, `Type` and `string`.
- JWE authentication (`AddJweAuthentication`, `AuthenticationJweTokenService`).
- Swagger bootstrap helpers (`AddSwaggerDocsWithJwtAuthentication`, `UseSwaggerDocs`).
- Encryption service.
- Pooled/stack-allocating string builder.
- Default resilience pipeline and PostgreSQL-specific pipeline (Polly).
- Base `IRepository` contract and `PostgresRepository` implementation.
- `OperationBase` and use-case operation scaffolding.
- Base HTTP service agent.
- Initial Mechanics of Materials primitives.
### Removed
- `ReferencedPropertyName` from `ForeignKeyColumnAttribute`.

## [1.0.3] - 2025-06-11
### Added
- `TableAttribute` constructor accepting name and alias.

## [1.0.2] - 2025-06-10
### Fixed
- Project metadata.

## [1.0.1] - 2025-06-10
### Removed
- Unnecessary build files.

## [1.0.0] - 2025-06-10
### Added
- First public release.
