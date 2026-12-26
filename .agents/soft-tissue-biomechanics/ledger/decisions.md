# Decisions and Scientific Traceability Ledger

> **Consolidated Scientific Ledger** — Maintains the permanent triple-record traceability (`What / From where / Why`) of all scientific, methodological, bibliographic, and core architectural decisions for the PPEMM/UFCIRJ Master's Thesis and `MelloSilveiraTools` JOSS submission.
>
> *Transient software-sprint QA gates (Storage API phases, portability hotfixes, batch mutex orchestration) were pruned on 2026-11-19; implementation history remains tracked in Git and `CHANGELOG.md`. For thematic guides, see [`consolidated-thesis-guide.md`](../consolidated-thesis-guide.md) and [`consolidated-joss-and-publications.md`](../consolidated-joss-and-publications.md).*

---

## Index of Core Decisions

| Date | Task ID | Category | Summary |
|---|---|---|---|
| 2026-10-06 | `baseline-style-guide-and-previous-cycle` | Decision & Execution | Academic Style Guide (3 sig. figs. in text) & Schapery 1D baseline (81 joint scenarios, 0% vs. 3% pre-strain). |
| 2026-10-06 | `methodological-directive-evidence-funnel` | Decision | 4-stage Evidence Funnel (Soft Tissues → Knee Ligaments → FEA Tech → FEBio Validation) to prevent confirmation bias. |
| 2026-10-06 | `safeguard-anti-hallucination-guardrails` | Decision | Human-in-the-Loop QA gate, short loops, deterministic validation scripts, zero invented DOIs/URLs. |
| 2026-10-07 | `scope-uniaxial-and-architecture-pivot` | Decision | Focus strictly on isolated uniaxial porcine knee ligaments; C# 1D engine (`MelloSilveiraTools`) + 3D FEBio triad. |
| 2026-10-08 | `evidence-funnel-and-hgo-inclusion` | Decision & Execution | Completed 301-DOI Evidence Funnel (Tasks 1.1–1.3); confirmed FEBio; expanded guiding models to 6 (added HGO). |
| 2026-10-08 / 14 | `1d-fitters-and-sensitivity-engine` | Execution & Decision | Implemented Fung QLV 2-stage (Task 2.1), Schapery 3-stage (Task 2.2), and OAAT Sensitivity Engine (Task 2.7). |
| 2026-10-16 | `target-journals-and-dual-publication` | Decision | Audited 301 DOIs across 137 journals → Top 3 (*Scientific Reports*, *JBME*, *JMBBM*) + JOSS software paper strategy. |
| 2026-10-28 | `production-first-anti-tdd-directive` | Decision | Production-First implementation directive (validate clean production architecture before test scaffolding). |
| 2026-11-09 | `register-sensitivity-theory-basis` | Execution & Decision | Registered 10 CrossRef/ISBN-audited references for sensitivity gradients and continuation (`sensitivity-analysis-and-continuation.md`). |
| 2026-11-09 | `advisor-academic-title-standardization` | Decision & Style | Standardized advisor formal title as **Prof. Dr. Paulo Pedro Kenedi** (PPEMM/UFCIRJ). |
| 2026-11-09 | `focus-strictly-on-stress-relaxation` | Scope Refinement | Purged creep compliance and Kelvin-Voigt; aligned formulations and codebase strictly to stress relaxation. |
| 2026-11-09 | `streamline-axial-single-ligament-scope` | Scope Refinement | Pruned rotational kinematics (Polar Decomposition, Spin, dynamic inertia) for coaxial quasi-static uniaxial tension; retained dual Lagrangian/Eulerian kinematics, experimental bridge, and 4 major 3D continuum theories in `Consolidated_Biomechanical_Formulations.docx` (246 eqs). |
| 2026-11-10 | `soft-tissue-vs-polymers-comparative-mechanics` | Execution & Gap | 60 CrossRef-verified papers comparing native soft tissues vs. synthetic polymers (`comparative-mechanics-soft-tissues-vs-polymers.md`). |
| 2026-11-17 | `future-works-explainable-ai-traceability` | Future Work & Directive | Mandatory Explainable AI (XAI) step-by-step theoretical and experimental traceability in any AI-synthesized final analysis. |
| 2026-11-20 | `launcher-docker-self-contained-and-aot-evaluation` | Decision & Architecture | Self-contained Docker + ReadyToRun AOT (`PublishReadyToRun=true`); full `PublishAot` recorded in `future-works.md`. |
| 2026-11-26 | `pure-npgsql-webui-governance-and-qa-hardening` | Execution & Architecture | Pure Npgsql (`NpgsqlSlimDataSourceBuilder`/`NpgsqlBatch`, zero `Dapper`), non-partitioned RLS (`storage_entry_metadata`), `WebApi.Host` + `WebUi` + `Launcher`, Model 2 plugin governance, distributed health checks (`AddWebApiHealthChecks`), `EnablePackageValidation=true`, and `coverlet.runsettings` scope. |
| 2026-12-01 | `agents-sync-v3-0-1-and-roadmap-reconciliation` | Execution & Governance | Reconciled `.agents/` with `v3.0.1` (`CHANGELOG.md`, `src/`, `test/`, `.github/workflows/`), reopened `TASK 2.1`/`2.2`/`2.7` to relaxation-only status, synced `WebUi`/`eval-*` audits, and verified build (`0` warnings/errors), `UnitTests` (`931/931`), and non-slow `AcceptanceTests` (`57/57`). |
| 2026-12-01 | `remove-creep-paths-keep-enum-guard` | Execution & Breaking | Kept `ViscoelasticEffect.Creep` reserved with explicit unsupported XML docs, enforced `NotSupportedException` in `MechanicalModelInput.ViscoelasticEffect { get; init; }`, and removed all residual creep methods, properties (`G0`/`G1`/`G2`/`J0`/`TransientCreepCompliance`/`CreepCompliance`), branches, and `WebUi` selector options. |
| 2026-12-04 | `mechanical-model-calculator-base-and-mathematics-settings` | Execution & Breaking | `MathematicsSettings`, `MechanicalModelCalculatorBase<T>`, continuum-only `MechanicalModelInput` (`Strain` required, `Stress` default `0`, `Tolerance`, `MaxIterations`). |
| 2026-12-06 | `user-boundary-validation-and-formulation-alignment` | Architecture & Thesis | Enforced user-boundary-only data validation, constructor-only `SpecimenParameter`, unified `IMechanicalParameterConverter` (`Lα`/`α`), and rebuilt `Consolidated_Biomechanical_Formulations.docx` (Sec. 1.6 three cases + Ch. 5 stress reduction). |
| 2026-12-06 | `metrics-metadata-and-ramp-msm-fitters` | Execution & Architecture | Implemented `ComparisonMetricsCalculator` (`R²`/`RMSE`/`AIC`/`BIC`), `ExecutionMetadata` (`TimeProvider`), migration `0004`, and unified `[Relaxation]`, `[Ramp]`, and `[Ramp, Relaxation]` curve fitters across Maxwell, Fung, SimplifiedFung, Schapery, and MSM. |

---

### 2026-10-06 — Baseline Style Guide, Previous Cycle & Evidence Funnel
* **Task_ID:** `baseline-style-guide-and-previous-cycle`, `methodological-directive-evidence-funnel`, `safeguard-anti-hallucination-guardrails`
* **Category:** Decision & Execution
* **What:**
  1. **Style Guide:** Academic, impersonal, rigorous continuum mechanics and viscoelastic terminology; LaTeX math (`$...$`, `$$...$$`); variables defined immediately after equations; heavy deductions in appendices; numbers rounded to **3 significant figures only in prose** (full precision in code/ledger).
  2. **Previous Cycle Baseline:** 1D Schapery load-sharing framework across 81 combinatorial porcine knee scenarios under 75 N vertical distraction: 0% pre-strain dropped to 43.07 N; 3% pre-strain mitigated decay to 60.48 N (MCL showed highest relative drop).
  3. **Evidence Funnel Directive:** Mandatory 4-step literature funnel (Broad Soft Tissue Models → Knee Ligaments → Computational/FEA Technologies → Specific Tool Validation) to eliminate confirmation bias.
  4. **Anti-Hallucination & Automated Parsing Guardrails:** Short processing loops, mandatory human-in-the-loop QA gate for automated PDF/OCR parsing (`markdown-books/` + `temp_images/` targeted formula healing — never blindly trust automated equation extraction), deterministic verification scripts, zero fabricated DOIs/URLs.
* **From where:** Researcher baseline manuscript (`Texto base para revista_Schapery.docx`) and explicit user directives.
* **Why:** Establishes editorial rigor, prevents confirmation bias in literature reviews, and guarantees verifiable scientific integrity.

---

### 2026-10-07 — Uniaxial Scope, Data Triad & FEBio Architecture Pivot
* **Task_ID:** `scope-uniaxial-and-architecture-pivot`
* **Category:** Decision (Scope & Software Architecture)
* **What:**
  1. **Uniaxial Isolated Focus:** Restricted thesis scope to uniaxial tensile testing of the 4 isolated porcine knee ligaments (ACL, PCL, MCL, LCL) from Dr. Rodrigo Rodarte's dataset; full-knee articular contact deferred to post-thesis work.
  2. **1D C# Engine + 3D FEBio Triad:** `MelloSilveiraTools` (C# / .NET 10) remains strictly **1D scalar** (curve fitting, simulation, sensitivity, data orchestration) to avoid reimplementing finite element meshing/solvers. 3D tensorial simulation is delegated to **FEBio** (open-source, native biphasic/soft-tissue support, C++ UDM extensibility).
  3. **Guiding Constitutive Models:** Initially 5 models (Fung QLV, Schapery, Generalized Maxwell/Prony, Weiss Transversely Isotropic, Poroviscoelasticity); expanded to **6 models** on 2026-10-08 with **Holzapfel-Gasser-Ogden (HGO)** based on Evidence Funnel findings.
  4. **UDM Time-Box Safety:** C++ UDM development for non-native FEBio models (e.g., Schapery) capped at a strict 4-week time-box with documented fallback to 1D comparison.
* **From where:** Researcher / Human directive and `biomechanics-co-advisor`.
* **Why:** Achieves a defensible, high-rigor Master's thesis within a 12-month window by leveraging C# fluency for 1D automation and open-source FEBio for 3D continuum validation.

---

### 2026-10-08 — Evidence Funnel Validation (301 Unique DOIs)
* **Task_ID:** `task-1.1`, `task-1.2`, `task-1.3`, `roadmap-revision-phase1-findings`
* **Category:** Decision & Execution
* **What:** Audited 358 reference records consolidated into **301 unique verified entries** ([`base-literature/evidence-funnel-bibliography.md`](../base-literature/evidence-funnel-bibliography.md)):
  * Confirmed hyperelastic + viscoelastic formulations (Fung QLV, Prony/Maxwell, Weiss, HGO) as dominant for knee ligaments;
  * Added **HGO** to capture collagen fiber angular dispersion ($\kappa$);
  * Validated **FEBio** over Abaqus/ANSYS for hydrated soft-tissue biomechanics and open-source reproducibility.
* **From where:** `senior-applied-biomechanics-researcher-deep-research` (validated via CrossRef/EuropePMC APIs).
* **Why:** Grounds constitutive model selection and solver choice in systematic empirical literature rather than intuition.

---

### 2026-10-08 to 2026-10-14 — 1D Constitutive Fitters & Sensitivity Analysis Engine
* **Task_ID:** `task-2.1`, `task-2.2`, `task-2.7`
* **Category:** Execution & Decision
* **What:**
  1. **Fung QLV 1D (`FungRelaxationOnlyCurveFitterStep`):** Two-stage decoupling (Stage 1: normalized relaxation for $c, \tau_1, \tau_2$ with $\tau_1 < \tau_2$ via ALGLIB Differential Evolution; Stage 2: ramp elastic constants $A, B$).
  2. **Schapery Non-Linear 1D (`SchaperyRelaxationOnlyCurveFitterStep`):** Three-stage hierarchical identification (Stage 1: linear anchor segment for $G_e, g_1, n$; Stage 2: pointwise Helmholtz multipliers $h_e, h_2$; Stage 3: continuous function competition among `Logarithmic`, `Exponential`, `Polynomial` selected by min SSR).
  3. **OAAT Sensitivity Engine (`ParametricSweepPipeline`):** Concurrent TPL Dataflow pipeline evaluating all 4 mandatory scenarios ($\sigma(t_0)$, $\sigma(t_f)$, $t_{\text{asymptote}}$, $\Delta\sigma / \%\Delta\sigma$) across Fung, Simplified Fung, and Schapery, using pre-compiled expression trees in `MechanicalModelTypeCache`.
* **From where:** `senior-backend-software-engineer-net` and `experimental-data-analyst`.
* **Why:** Eliminates parameter collinearity during non-linear regression, removes commercial toolbox dependency (MATLAB/OriginLab), and automates high-throughput parametric sensitivity analyses.

---

### 2026-10-16 — Storage Abstraction (`IFileStorageService`) & NDJSON Progress Streaming Architecture
* **Task_ID:** `task-storage-api-phase2-3`, `task-storage-api-phase4-5`, `task-storage-write-simplification`, `task-storage-create-and-optional-prefix`
* **Category:** Decision & Execution (Software Architecture)
* **What:**
  1. Standardized `IFileStorageService` with storage-agnostic partitioned paths (`Create` / `CreateTimebased`, optional prefix, `StorageEntryMetadataEntity` persisted in PostgreSQL `storage_entry_metadata`, formerly `stored_files`).
  2. Standardized CSV pipeline persistence via composition (`CsvFileWriter` — 128 KB buffer, 1,000-row batching, UTF-8 no-BOM, `CultureInfo.InvariantCulture`).
  3. Adopted real-time pipeline progress streaming via `IPipelineProgressNotifier` (`ChannelPipelineProgressNotifier`) exposed as `application/x-ndjson` (`WriteNdjsonAsync` with `X-Stream-Status: true` trailer).
* **From where:** `senior-backend-software-engineer-net` (details tracked in `CHANGELOG.md` and package `README.md` files).
* **Why:** Decouples scientific file outputs from local host paths (enabling Local/S3/Blob/DFS portability) and gives long-running curve-fitting/sweep campaigns timeout-free observability.

---

### 2026-10-16 — Target Journal Mapping & Dual-Publication Strategy (JOSS + Scientific Article)
* **Task_ID:** `target-journals-and-dual-publication`
* **Category:** Decision
* **What:** Systematic 4-step bibliometric intersection over the 301 verified DOIs (137 journals → 16 Fung/QLV/Prony → 27 open-source/in-house → **8 exact intersection journals**). Selected dual-publication roadmap:
  1. **Primary Scientific Paper:** *Scientific Reports* (Top 1), *JBME/ASME* (Top 2), or *JMBBM/Elsevier* (Top 3) comparing Fung QLV continuous vs. Simplified Fung/Prony on knee ligaments.
  2. **Software Paper:** *Journal of Open Source Software* (**JOSS**) presenting `MelloSilveiraTools` under `GPL-3.0-or-later` (compatible with bundled ALGLIB `GPL-2.0-or-later`).
* **From where:** `senior-applied-biomechanics-researcher-deep-research` + `biomechanics-co-advisor` (see [`consolidated-joss-and-publications.md`](../consolidated-joss-and-publications.md)).
* **Why:** Maximizes academic impact by separating software engineering architecture (JOSS) from empirical biomechanical characterization (Q1/Q2 biomechanics journal).

---

### 2026-10-28 — Production-First Development Directive
* **Task_ID:** `production-first-anti-tdd-directive`
* **Category:** Decision
* **What:** Established **Production-First** engineering workflow (implement and stabilize clean production code and contracts before building/updating unit and acceptance test suites), explicitly avoiding test-first scaffolding churn.
* **From where:** User directive.
* **Why:** Prevents wasted effort refactoring brittle tests during rapid scientific API evolution while maintaining high final test coverage (automated unit tests + Testcontainers acceptance tests).

---

### 2026-11-09 — Canonical Biomechanical Formulations (`Consolidated_Biomechanical_Formulations.docx`)
* **Task_ID:** `register-sensitivity-theory-basis`, `advisor-academic-title-standardization`, `focus-strictly-on-stress-relaxation`, `chapter-3-didactic-progression-restructure`, `chapter-5-general-gradient-and-solver-formulations`, `streamline-axial-single-ligament-scope`, `dual-lagrangian-eulerian-experimental-bridge-and-operators`
* **Category:** Execution, Scope Refinement & Pedagogy
* **What:**
  1. Standardized advisor title to **Prof. Dr. Paulo Pedro Kenedi** (PPEMM/UFCIRJ).
  2. Consolidated all thesis equations into a single ABNT/PPEMM-formatted Word document ([`thesis/Consolidated_Biomechanical_Formulations.docx`](../thesis/Consolidated_Biomechanical_Formulations.docx), **246 sequential OMML equations**, 100% auto-black typography) generated deterministically by `scripts/build-consolidated-thesis.py`.
  3. **Strict Stress-Relaxation Scope:** Purged all creep compliance formulations and Kelvin-Voigt model.
  4. **Coaxial Uniaxial Specialization & Dual Formulations (Cap. 1):** Pruned rotational kinematics (Polar Decomposition, Spin, dynamic inertial terms); retained dual Lagrangian ($\mathbf{X}, \mathbf{U}, \mathbf{C}, \mathbf{E}$) and Eulerian ($\mathbf{x}, \mathbf{u}, \mathbf{B}, \mathbf{e}$) kinematics with explicit experimental LVDT/load-cell bridge, operator guide, isochoric area scaling ($A = A_0/\lambda$) backed by Flory/Ogden/Fung/Holzapfel/Humphrey/Weiss, and the 4 major 3D continuum theories (hyperelasticity, viscoelasticity, viscohyperelasticity, viscoporoelasticity).
  5. **Didactic Restructuring (Cap. 3 & Cap. 5):** Chapter 3 separates general hereditary convolution → step relaxation → elastic exponential law → continuous Fung ($E_1$) vs. discrete Simplified Fung (Prony). Chapter 5 isolates general sensitivity gradients, Levenberg-Marquardt, iso-stress continuation, and settling-time zero-crossing from model-specific partial derivatives (backed by 10 CrossRef/ISBN references in `theory-cheat-sheets/sensitivity-analysis-and-continuation.md`).
* **From where:** User directives executed by `academic-writer-biomechanics-specialist` and `senior-applied-biomechanics-researcher-deep-research`.
* **Why:** Eliminates duplicated/divergent Word drafts, aligns 100% of mathematical formulations with the uniaxial stress-relaxation experimental protocol, and delivers publication-ready thesis material.

---

### 2026-11-10 — Soft Tissues vs. Polymers Comparative Mechanics (60 Verified Studies)
* **Task_ID:** `task-deep-research-soft-tissue-vs-polymers-comparative-mechanics`
* **Category:** Execution & Opportunity/Gap
* **What:** Audited 60 peer-reviewed papers (100% CrossRef-validated DOIs) in [`base-literature/comparative-mechanics-soft-tissues-vs-polymers.md`](../base-literature/comparative-mechanics-soft-tissues-vs-polymers.md) across 5 domains: toe-region crimp vs. entropic elasticity; viscoelastic relaxation/creep; preconditioning vs. Mullins effect; multiscale fracture toughness vs. Lake-Thomas limit; anisotropic fibrous vs. isotropic hyperelastic modeling.
* **From where:** `senior-applied-biomechanics-researcher-deep-research`.
* **Why:** Provides empirical justification for adapting polymer-origin models (Schapery, Prony series) to knee ligaments and surfaces future research avenues (fractional viscoelasticity, damage vs. preconditioning, synthetic UHMWPE/PET grafts).

---

### 2026-11-17 — Explainable AI (XAI) & Theoretical-Experimental Traceability Directive
* **Task_ID:** `task-future-works-explainable-ai-traceability`
* **Category:** Future Work & Methodological Directive
* **What:** Any final analysis, conclusion, or report — even when synthesized by AI agents — must explicitly expose: (1) full step-by-step analytical/computational derivation; (2) formal theoretical backing (kinematic hypotheses, tensors/scalars, constitutive equations); and (3) contextualized experimental grounding (specimen, $L_0$, deformation phase segmentation, fitted parameters, $R^2$/RMSE).
* **From where:** User directive (2026-11-17).
* **Why:** Eliminates black-box outputs and guarantees full scientific auditability for the Master's defense and international peer-reviewed journals.


---

### 2026-11-20 — Self-Contained Docker & ReadyToRun AOT (`PublishReadyToRun=true`) vs. NativeAOT (`PublishAot=true`)
* **Task_ID:** `launcher-docker-self-contained-and-aot-evaluation`
* **Category:** Decision & Architecture
* **What:** Evaluated `PublishAot=true` on `MelloSilveiraTools.WebApi.Host` (blocked by missing C++ platform linker locally and architectural incompatibilities with MVC `AddControllers`, Swashbuckle, Dapper IL emit, `Plugins` dynamic loading, and `WebUi` `browser-wasm` propagation). Adopted `--self-contained true` + `PublishReadyToRun=true` (`EnableReadyToRun=true` scoped to `WebApi.Host` and `Database.Migrator`) on `mcr.microsoft.com/dotnet/runtime-deps:10.0` for Docker mode, and `EnableReadyToRun=true` for `Launcher` Local mode, registering full NativeAOT migration in [`future-works.md`](./future-works.md).
* **From where:** Empirical `dotnet publish` validation and user directive (2026-11-20).
* **Why:** Guarantees AOT-compiled ReadyToRun startup performance and self-contained Docker images without imposing C++ linker prerequisites or breaking MVC/Swagger/Dapper/Plugins before JOSS submission.

---

### 2026-11-26 — Pure Npgsql Persistence, Interactive Quickstart (`WebApi.Host` / `WebUi` / `Launcher`), Health Checks & QA Governance
* **Task_ID:** `pure-npgsql-webui-governance-and-qa-hardening`
* **Category:** Execution & Software Architecture
* **What:**
  1. Removed `Dapper` completely and migrated `MelloSilveiraTools.Database` to pure `Npgsql` (`NpgsqlSlimDataSourceBuilder`, `NpgsqlBatch` single-round-trip transaction-local RLS scoping, `[DynamicallyAccessedMembers(PublicProperties)]`, `<IsAotCompatible>true</IsAotCompatible>` across the 8 NuGet packages).
  2. Replaced `PARTITION BY LIST (user_id)` with non-partitioned Row-Level Security across `storage_entry_metadata` (renamed from `stored_files`), `mechanical_model_curve_fit_outputs`, `mechanical_model_simulations`, `parametric_sweeps`, `plugin_cache`, and `plugin_submissions` (Model 2 community plugin governance).
  3. Delivered the turnkey runtime stack (`src/MelloSilveiraTools.WebApi.Host`, `src/MelloSilveiraTools.WebUi` Blazor WASM + Apache ECharts, `src/MelloSilveiraTools.Launcher`), distributed health checks (`AddWebApiHealthChecks`, `FileStorageHealthCheck`, `PostgresHealthCheck`, `HealthCheckEntryResultData`), NuGet package validation (`Directory.Build.targets`), and `coverlet.runsettings` broad coverage scope (8 core NuGet packages vs. 4 exempted app/UI/CLI projects).
* **From where:** Repository implementation commits (`b6c6e56`–`5d60f11`), `CHANGELOG.md`, `Directory.Build.targets`, `coverlet.runsettings`, and user architectural directives.
* **Why:** Eliminates Dapper reflection/IL-emit overhead, simplifies PostgreSQL RLS without partition DDL churn, delivers interactive zero-C#-setup execution for JOSS reviewers and thesis analysis, and stabilizes NuGet ABI/coverage governance.

---

### 2026-12-01 — `.agents/` Synchronization with `v3.0.1`, Workflow Audit & Roadmap Reconciliation
* **Task_ID:** `agents-sync-v3-0-1-and-roadmap-reconciliation`
* **Category:** Execution & Governance
* **What:**
  1. **Roadmap Status Alignment (`ledger/thesis-roadmap.md`, `consolidated-thesis-guide.md`):** Reopened `TASK 2.1`, `TASK 2.2`, and `TASK 2.7` from `[x]` to `[ ]` (`IN PROGRESS`) to reflect that fitters cover `SegmentType.Relaxation` only and OAAT sweeps cover Fung, Simplified Fung, and Schapery without strain rate ($\dot{\varepsilon}$); confirmed `Maxwell`, `Weiss`, `HGO`, `Poroviscoelasticity`, `FEBio`, `Rodarte`, `RMSE`, persisted `RSquared`, `AIC/BIC`, and `ExecutionMetadata` remain absent in `src/` and `test/`.
  2. **JOSS & CI Workflow Reconciliation (`consolidated-joss-and-publications.md`):** Updated package version baseline to `v3.0.1`, corrected workflow filenames to `.github/workflows/{release_candidate,release_main,publish_nuget_package,publish_launcher_executables,draft-pdf}.yml`, added `GET /api/v1/parametric-sweeps/models` and `MechanicsOfMaterialsEndpoints` routes, and reopened Pre-Submission item 4 pending `Release` + `Slow` test verification and `draft-pdf.yml` `paper.pdf` check for `v3.0.1`.
  3. **Audit & Frontend Plan Sync (`outputs/eval-backend-vs-research.md`, `outputs/eval-frontend-vs-research.md`, `outputs/README.md`, `prompts/feature-planning/interactive-frontend-dynamic-charting-layer.md`):** Replaced stale references (`CurveFittingController`, `StoredFilesController`, `stored_files`, `ToolsApiClient.cs`, pre-`WebUi` snapshot) with actual `v3.0.1` symbols (`StorageEntryMetadataEndpoints`, `storage_entry_metadata`, `ApiClientService.cs`, local ECharts bundle, `AuthGateView`, `HomeOverviewTab`, `ParametricSweepSection`, `ExperimentalSavedRunsSection`, `DynamicJsonFields`).
  4. **Empirical Verification:** Confirmed `dotnet build MelloSilveiraTools.sln` (`0` warnings, `0` errors), `UnitTests` (`931/931` passed), and `AcceptanceTests --filter "Category!=Slow"` (`57/57` passed) on `2026-12-01`.
* **From where:** Direct repository inspection (`CHANGELOG.md`, `Directory.Build.props`, `.github/workflows/`, `src/`, `test/`, `paper/`) and local `dotnet build`/`test` execution (`documentation-and-tracking-secretary` + `senior-backend-software-engineer-net`).
* **Why:** Eliminates factual drift between `.agents/` documentation and the `v3.0.1` codebase so co-advisory planning, JOSS readiness checks, and Phase 2–3 execution start from verified ground truth.

---

### 2026-12-01 — Removal of `Creep` Execution Paths & Property-Level `ViscoelasticEffect.Creep` Guard
* **Task_ID:** `remove-creep-paths-keep-enum-guard`
* **Category:** Execution & Breaking
* **What:**
  1. Kept `ViscoelasticEffect.Creep` in `ViscoelasticEffect` with explicit XML documentation stating creep is not currently supported.
  2. Defaulted `MechanicalModelInput.ViscoelasticEffect` to `ViscoelasticEffect.Relaxation` and added `NotSupportedException` (`Creep`) / `ArgumentOutOfRangeException` (undefined enum) validation exclusively inside `init` on `MechanicalModelInput.ViscoelasticEffect`, eliminating redundant `ViscoelasticEffect.Relaxation` nested `if`s and enforcing exhaustive `RampTimeConsideration` switches across `LinearModelCalculator`, `QuasiLinearModelCalculator`, `SchaperyModelCalculator`, and `ModifiedSuperpositionMethodCalculator`.
  3. Removed all remaining creep calculation methods, parameters, outputs, attributes, and UI options (`CalculateCreepCompliance`, `ISchaperyModelCalculator` creep methods, `IElasticModelCalculator.CalculateStiffnessThroughForce`, `IMechanicalParameterConverter.CalculateStressDerivativeFromForce`, `MechanicalModelOutput.{StressDerivative,ForceDerivative}`, `SchaperyConstitutiveParameters.{G0,G1,G2,J0,TransientCreepCompliance}`, `ViscoelasticModelOutput.CreepCompliance`, `SchaperyModelOutput.TransientCreepCompliance`, `SchaperyParametricSweepGeneratorStep` creep sweeps, `MechanicalModelCalculatorFacade` / `ExecuteSpecimenAnalysisCommand` creep branches, `MechanicsWorkbenchTab` `<option value="Creep">`, and `ParametricSweepSection` fallback keys).
* **From where:** User architectural directive (2026-12-01) promoting the `Creep` removal item from `ledger/future-works.md` (`senior-backend-software-engineer-net` + `documentation-and-tracking-secretary`).
* **Why:** Eliminates dead/unimplemented creep surfaces across calculators, serializers, sweeps, and UI before adding new 1D models (`Maxwell` fitter, `Weiss`, `HGO`) and persistence migrations, while keeping `ViscoelasticEffect.Creep` explicitly reserved and rejected at initialization.

---

### 2026-12-01 — Linear Maxwell 1D Relaxation Fitter & OAAT Sensitivity Generator (`Slice 2A`)
* **Task_ID:** `task-2.3`, `task-2.7`
* **Category:** Execution
* **What:**
  1. Implemented `MaxwellRelaxationOnlyCurveFitterStep` ($\sigma(t) = \mu \varepsilon_0 e^{-t / (\eta / \mu)}$, analytical log-decay initial estimation for `Stiffness` $\mu$ and `Viscosity` $\eta$, 95% confidence intervals) and wired `(nameof(MechanicalModel.Maxwell), [SegmentType.Relaxation])` in `MechanicalModelStepFactory`.
  2. Implemented `MaxwellParametricSweepGeneratorStep` (`Stiffness`, `Viscosity`) and registered it in `AddOptimizationsServices`, exposing `Maxwell` automatically through `GET /api/v1/parametric-sweeps/models` and adding `WebUi` fallback metadata (`ExperimentalWorkbenchTab`, `ParametricSweepSection`).
* **From where:** `senior-backend-software-engineer-net` + `experimental-data-analyst`.
* **Why:** Establishes the single-element linear Maxwell viscoelastic baseline alongside the 3-term Generalized Maxwell / Prony QLV (`SimplifiedFung`) model so exponential single-time-constant limitations on porcine ligaments can be quantitatively contrasted against multi-spectrum Prony, continuous Fung QLV, and non-linear Schapery models.

---

### 2026-12-01 — Completion of Preloaded Kinematic Conversions (`MechanicalParameterConverter` & `SpecimenParameter`)
* **Task_ID:** `mechanical-parameter-converter-preload-kinematics`
* **Category:** Execution & Mathematical Consistency
* **What:**
  1. Implemented all missing preloaded kinematic methods in `MechanicalParameterConverter` (`u = L - L_0`, strain relative to $L_p$): `CalculatePreloadedStrainFromDisplacement` for finite logarithmic strain ($\varepsilon = \ln(1 + (u - u_p)/L_p)$), `CalculatePreloadedDisplacementDerivativeFromStrain` ($\dot{u} = L_p e^{\varepsilon}\dot{\varepsilon}$ / $L_p \dot{\varepsilon}$), and `CalculatePreloadedStrainDerivativeFromDisplacement` ($\dot{\varepsilon} = \dot{u}/(L_0 + u)$ / $\dot{u}/L_p$), plus strict physical domain guards.
  2. Converted `SpecimenParameter.PreLoadFactor`, `InitialLength`, and `PreLoadDisplacement` to computed properties (fixing `0.0` defaults on object initializers / JSON deserialization) with $\lambda_p = e^{\varepsilon_p}$ when `ConsiderLargeDisplacement = true` and $1 + \varepsilon_p$ when `false`.
  3. Encapsulated preload dispatch (`PreLoadStrain != 0`) inside `MechanicalParameterConverter` itself so `ElasticModelCalculator`, `LinearModelCalculator`, `QuasiLinearModelCalculator`, `SchaperyModelCalculator`, and `ModifiedSuperpositionMethodCalculator` remain free of preload branching, and fixed the secant-to-tangent stiffness discontinuity at $u = u_p$ in `ElasticModelCalculator.CalculateStiffness` (`u - PreLoadDisplacement`, `PreLoadLength`).
  4. Retained constant reference area $A$ (nominal / 1st Piola-Kirchhoff stress) in `CalculateForceFromStress` / `CalculateStressFromForce` for now, registering instantaneous isochoric cross-sectional area ($A(t) = A / \lambda$) in `ledger/future-works.md`.
* **From where:** User alignment decisions (`A1`–`A4`, 2026-12-01) and continuum kinematics verification (`senior-backend-software-engineer-net`).
* **Why:** Guarantees exact analytical invertibility, time-derivative consistency, JSON serialization safety, and $C^\infty$ stiffness continuity across infinitesimal and Hencky finite-strain preload regimes without breaking public NuGet interface signatures.

---

### 2026-12-04 — Pure Temporal-History Calculator Signatures `(input, time)` & `GenericFunction` Curve-Fitter History
* **Task_ID:** `calculator-temporal-history-signatures`
* **Category:** Execution & Breaking
* **What:**
  1. Removed optional scalar override parameters (`displacement`, `strain`, `force`, `stress`) from `IMechanicalModelCalculator<T>`, `IViscoelasticModelCalculator<T>`, `IQuasiLinearModelCalculator<T, TReduced>`, `IMechanicalModelCalculatorFacade`, and all concrete calculator classes (`Elastic`, `Linear`, `Maxwell`, `QuasiLinear`, `Schapery`, `ModifiedSuperpositionMethod`, `MechanicalModelCalculatorFacade`), preserving internal `private` scalar cores for `ForceDisplacement` conversion paths.
  2. Updated `MechanicalModelCurveFitterStepBase.CreateModelInput` and `Maxwell` / `Fung` / `SimplifiedFung` / `Schapery` curve-fitter steps to wrap the segment's experimental strain trajectory `(timePoints, ExperimentalStrain)` and piecewise-linear time derivative in `GenericFunction` on `MechanicalModelInput.Strain` once per segment.
* **From where:** User architectural directive (2026-12-04).
* **Why:** Viscoelastic constitutive models require the complete temporal history of the independent variable rather than point-in-time scalar overrides, while reusing `GenericFunction` feeds exact experimental strain trajectories and derivatives into hereditary integrals and eliminates per-iteration input allocations in curve fitters.

---

### 2026-12-04 — Continuum-Only `MechanicalModelInput` (`Strain`/`Stress`), `MathematicsSettings` & `MechanicalModelCalculatorBase`
* **Task_ID:** `mechanical-model-calculator-base-and-mathematics-settings`
* **Category:** Execution & Breaking Architecture
* **What:**
  1. Added `MathematicsSettings` (`DefaultRootFindingAlgorithm`, `DefaultDifferentialEquationMethodType`) and non-keyed singleton registrations for `IRootFinding` and `IDifferentialEquationMethod` in `AddMathematicsServices` / `AddToolsServices`.
  2. Removed `Force` and `Displacement` from `MechanicalModelInput`, converting `ForceDisplacement` displacement histories into continuum `Strain` trajectories in `ExecuteSpecimenAnalysisCommand` (`GenericFunction` + `IMechanicalParameterConverter`) and deriving `Displacement`/`DisplacementDerivative` outputs in `MechanicalModelCalculatorFacade` / `MechanicalModelCalculatorFactory`.
  3. Created `MechanicalModelCalculatorBase<TConstitutiveParameters>` implementing `CalculateForce` (`CalculateStress` + `IMechanicalParameterConverter`), `CalculateDisplacement` (`CalculateStrain` + `IMechanicalParameterConverter`), and `CalculateStrain` (`IRootFinding` over `AcceptedStrainRange` with `GenericFunction` ramp-and-hold parameterization for `ConsiderWithViscoelasticEffect` / `ConsiderWithoutViscoelasticEffect`, without internal data validation), refactoring all constitutive calculators to inherit it and implement only `CalculateStress`.
* **From where:** User architectural directive (2026-12-04).
* **Why:** Eliminates duplicated force/displacement/strain-inversion boilerplate across every constitutive model, enforces continuum `Strain`/`Stress` as the canonical solver boundary representation, and enables unified numerical inversion across linear, quasi-linear, and non-linear viscoelastic models.

---

### 2026-12-06 — User-Boundary-Only Validation, `Lα`/`α` Unification & Formulations Manual Restructure
* **Task_ID:** `user-boundary-validation-and-formulation-alignment`
* **Category:** Architecture, Refinement & Thesis Documentation
* **What:**
  1. **User-Boundary Validation Only (`AGENTS.md`):** Restricted data validation strictly to user-entry layers (`*Validator`, `*Command`, Endpoints/Controllers, `WebUi`, `Launcher`, and DI settings registration), removing validation guards from scientific models, calculators, `MechanicalParameterConverter`, `MechanicalModelCalculatorBase`, `NewmarkMethod`, `NewmarkBetaMethod`, and `PowerLaw`; updated `SimpsonRuleIntegration` to return `0.0` when `divisions == 0` so callers do not duplicate zero-interval guards before `integration.Calculate`.
  2. **Preload & Immutable Kinematics Unification:** Restricted `SpecimenParameter` to constructor-only creation (`[JsonConstructor]`, read-only `{ get; }`), unified `IMechanicalParameterConverter` onto the single `Lα = α · L0` reference length (removing `CalculatePreloaded*`), made `MechanicalModelInput.Strain` `required` (`Stress` defaulting to `0.0`), and exposed `Tolerance` / `MaxIterations`.
  3. **Formulations Document Restructure (`Consolidated_Biomechanical_Formulations.docx`):** Aligned Chapter 1–8 terminology with the author's papers (`displacement` $\delta$ vs. `elongation/stretch` $\lambda = 1 + \varepsilon$, `Lα`/`α`), expanded Section 1.6 with the 1D motion equation, the three soft-tissue cases ($\det(\mathbf{F}) > 1$, $\det(\mathbf{F}) = 1$, $\det(\mathbf{F}) < 1$ with literature suggestions for $\lambda_T$), tensor sets `(a)`–`(f)` ($\mathbf{F}, \det(\mathbf{F}), \mathbf{U}, \mathbf{J}, \mathbf{C}=\mathbf{B}, \mathbf{E}, \mathbf{e}, \mathbf{E}_{\text{lin}}$), 1D Hencky baseline, velocity, and area scaling, and moved all stress sections into a new Chapter 5 after viscoelasticity (**265** sequential OMML equations across 8 chapters).
* **From where:** Researcher architectural and biomechanical formulation directives (2026-12-05 to 2026-12-06).
* **Why:** Eliminates duplicated validation/conversion paths across scientific layers, reconciles continuum kinematics with the 1D analytical solver, and establishes an exact, publication-consistent theoretical manual for the Master's thesis.

---

### 2026-12-06 — Statistical Comparison Metrics, Execution Metadata, Ramp/Coupled Fitters & MSM (`Passo 2B` + `Passo 2C`)
* **Task_ID:** `metrics-metadata-and-ramp-msm-fitters`
* **Category:** Execution & Architecture (`TASK 2.1`, `TASK 2.2`, `TASK 2.3`, `TASK 4.1`)
* **What:**
  1. **Comparison Metrics & Timing (`Passo 2B`):** Implemented `ComparisonMetricsCalculator` (`R²`, `RMSE`, `AIC`, `BIC`, `SSR`) in `MelloSilveiraTools.Mathematics.Statistics`, `ExecutionMetadata` (`SampleCount`, `ParameterCount`, `ExecutionDurationMs`, `ExecutedAt`) using mandatory `TimeProvider`, DbUp migration `0004` adding scalar telemetry columns to `mechanical_model_curve_fit_outputs`, and WebUi display updates (`ExperimentalWorkbenchTab`, `ExperimentalSavedRunsSection`).
  2. **Unified Ramp, Coupled `[Ramp, Relaxation]` & MSM Fitting (`Passo 2C`):** Expanded `MechanicalModelStepFactory` across **Maxwell**, **Fung**, **SimplifiedFung**, **Schapery**, and **ModifiedSuperpositionMethod** for `[Relaxation]`, `[Ramp]`, `[Ramp, Relaxation]`, and empty `[]` fallback using shared template bases (`QuasiLinearCurveFitterStepBase`, `StrainDependentCurveFitterStepBase`, `SchaperyCurveFitterStepBase`, `CurveSegmentCombinationHelper`) while preserving existing `*RelaxationOnlyCurveFitterStep` contracts.
  3. **Numerical Quadrature & Singularity Hygiene:** Added `GaussLegendreIntegration` (composite 3-point open quadrature) and `IntegrationMethodType` alongside `MathematicsSettings.DefaultIntegrationMethodType` so `AddMathematicsServices` registers keyed `IIntegration` implementations (`Simpson`, `GaussLegendre`) and binds non-keyed `IIntegration` strictly via caller-supplied settings (`AddMechanicalModels` keeps standard DI resolution without pinning a quadrature rule), kept calculators free of non-finite fallback guards, restricted coupled Schapery/MSM fits to `ConsiderWithViscoelasticEffect`, and updated `MechanicalModelCurveFitterStepBase.CalculateIntegrationTimeStep` for multi-scale `[Ramp, Relaxation]` series.
* **From where:** Researcher execution directive approving Passo 2B and Passo 2C sequentially (2026-12-06).
* **Why:** Completes comparative goodness-of-fit telemetry (`R²`, `RMSE`, `AIC`, `BIC`) required by `TASK 4.1` and closes the ramp/coupled/MSM fitting coverage gaps across the active 1D viscoelastic suite.
