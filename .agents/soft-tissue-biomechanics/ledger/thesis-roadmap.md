# Macro Research Planning (1-Year Restriction)

**Provisional Title:** Comparative Analysis of Non-Linear and Viscoelastic Constitutive Models Applied to Porcine Knee Ligaments under Uniaxial Tension.
**Deadline Restriction:** 12 months until defense.
**Architectural Directive:** Strict focus on uniaxial loading, anatomical isolation, and deep statistical comparison between theoretical models against empirical experimental data.
**Core Philosophy (The "Why"):** The documentation of the *reasons* and rationale behind every decision is the single most critical aspect of this research. At every step, the "Why" must be explicitly recorded and justified in the ledger (e.g., why use C#, why choose FEBio, why select a particular mathematical formulation). The justification is always more important than the action itself.

---

## PHASE 1: Review and Foundation (The Theoretical Base)
- **Objective:** Establish a solid theoretical framework from an "Evidence Funnel".
- **Deliverables:**
  - Survey of constitutive models used for soft tissues and knee ligaments.
  - Theoretical mathematical Cheat Sheets of the selected models.

## PHASE 2: Computational Engineering (C# Architecture and Processing)
- **Objective:** Establish a C# ecosystem focused on orchestrating data and processing scalar curves.
- **Deliverables:**
  - **Frontend:** Interactive visual layer for dynamic plot generation and exploration.
  - **Backend (MelloSilveiraTools):** Reusable 1D math, curve fitting, and a sensitivity analysis engine via NuGet.
  - **Backend (SoftTissue):** Orchestrating core of the 3 data sources.

## PHASE 3: External 3D Simulation and Data Aggregation
- **Objective:** Close the data triad (1. Real Data, 2. C# 1D Simulation, 3. FEBio 3D Simulation) and process them for the frontend.
- **Deliverables:**
  - 1D Curve Fitting of porcine ligament experimental data (obtained from Dr. Rodrigo Rodarte's thesis).
  - UDM plugin compilation for missing models in FEBio.
  - 3D tensorial simulation in open-source software (FEBio).

## PHASE 4: Comparative Analysis and Writing (The Core of the Thesis)
- **Objective:** Contrast the models and define limitations.
- **Deliverables:**
  - Model Battle Tables comparing execution time, machine resources, iterations, and mathematical fit (RMSE, $R^2$).
  - Python scripts for generating high-resolution, static publication-ready graphs (complementing the dynamic frontend).
  - Thesis defense.

---

## The Atomic Backlog (Micro-Tasks)

## PHASE 1: Review and Foundation
*Status: In progress*

- **[x] TASK 1.1:** [FUNNEL - STEP 1] Survey the main constitutive models used for soft tissues. *(Ensure "Why" is logged)*. (COMPLETED)
- **[x] TASK 1.2:** [FUNNEL - STEP 2] Narrow the research to models used for knee ligaments. *(Ensure "Why" is logged)*. (COMPLETED)
- **[x] TASK 1.3:** [FUNNEL - STEP 3] Survey FEA technologies. Document the formal justification for using FEBio (open-source) over others. (COMPLETED)
- **[x] TASK 1.4:** Write the mathematical Cheat Sheet for Fung's QLV 3D model. (COMPLETED)
- **[ ] TASK 1.5:** Write the mathematical Cheat Sheet for the **Schapery Non-Linear Model in 3D Tensorial formulation** (uniaxial tension). *(Note: 1D scalar equations are already held by the researcher. Focus strictly on 3D tensorial math).*
- **[ ] TASK 1.6:** Write the mathematical Cheat Sheet for the 3D tensorial formulation of the **Generalized Maxwell / Prony Series**. *(Note: 1D scalar equations are already held by the researcher).*
- **[ ] TASK 1.7:** Write the mathematical Cheat Sheet for the 3D tensorial formulation of the **Weiss Transversely Isotropic Hyperelastic Model**. *(Note: 1D scalar equations are already held by the researcher).*
- **[ ] TASK 1.8:** Write the mathematical Cheat Sheet for the 3D tensorial formulation of the **Poroviscoelasticity** model. *(Note: Typically used for cartilage; investigate and justify application to ligaments. 1D equations are held by the researcher).*
- **[ ] TASK 1.9:** Write the mathematical Cheat Sheet for the **Holzapfel-Gasser-Ogden (HGO) structural model**, highlighting its application to collagen fiber dispersion in knee ligaments.

---

## PHASE 2: Computational Engineering (C# Architecture)
*Status: In progress (`MelloSilveiraTools` v3.0.1 infra & WebUi ready; 1D model/ramp coverage and `SoftTissue` audit pending)*

- **[x] TASK 2.1:** Develop the *Curve Fitting* objective functions for the **Fung QLV 1D** model within the **MelloSilveiraTools** package. *(COMPLETED — `FungRelaxationOnlyCurveFitterStep` & `FungCurveFitterStep` support `[Relaxation]`, `[Ramp]`, `[Ramp, Relaxation]`, and `[]` fallback).*
- **[x] TASK 2.2:** Develop the *Curve Fitting* objective functions for the **Schapery Non-Linear 1D** model within **MelloSilveiraTools**. *(COMPLETED — `SchaperyRelaxationOnlyCurveFitterStep`, `SchaperyCurveFitterStep`, and `ModifiedSuperpositionMethodCurveFitterStep` support `[Relaxation]`, `[Ramp]`, `[Ramp, Relaxation]`, and `[]` fallback).*
- **[x] TASK 2.3:** Develop the *Curve Fitting* objective functions for the **Generalized Maxwell / Prony Series 1D** within **MelloSilveiraTools**. *(COMPLETED — `MaxwellRelaxationOnlyCurveFitterStep`, `MaxwellCurveFitterStep`, `SimplifiedFungRelaxationOnlyCurveFitterStep`, and `SimplifiedFungCurveFitterStep` wired into `MechanicalModelStepFactory` across `[Relaxation]`, `[Ramp]`, `[Ramp, Relaxation]`, and `[]`).*
- **[ ] TASK 2.4:** Develop the *Curve Fitting* objective functions for the **Weiss Transversely Isotropic 1D** model within **MelloSilveiraTools**.
- **[ ] TASK 2.5:** Develop the *Curve Fitting* objective functions for the **Poroviscoelasticity 1D** model within **MelloSilveiraTools**. *(Candidate for Future Works if schedule tightens).*
- **[ ] TASK 2.6:** Develop the *Curve Fitting* objective functions for the **Holzapfel-Gasser-Ogden (HGO) 1D** model within **MelloSilveiraTools**.
- **[ ] TASK 2.7:** Develop and validate the native **1D Sensitivity Analysis Engine** (stress x time, stress x variation, asymptotes) within **MelloSilveiraTools**. *(IN PROGRESS — `ParametricSweepPipeline` and `GET /api/v1/parametric-sweeps/models` implemented for Maxwell, Fung, Simplified Fung, and Schapery across the 4 mandatory scenarios; extend to Weiss, HGO, and strain rate $\dot{\varepsilon}$ axis).*
- **[ ] TASK 2.8:** Inspect and clean the legacy code of the **SoftTissue** sibling project (`../SoftTissue`) to centralize business rules in `MelloSilveiraTools`.
- **[ ] TASK 2.9:** Create the logic, pipelines, and routes in **SoftTissue** / **Tools** aggregating the data triad (`ComparisonRun`).
- **[x] TASK 2.10:** Structure a **Minimalist Frontend** focused exclusively on dynamic data exploration and triggering C# pipelines, strictly avoiding complex UI/UX engineering that drains research time. *(COMPLETED for 1D & platform exploration via `src/MelloSilveiraTools.WebUi` Blazor WASM + locally bundled Apache ECharts + `WebApi.Host` + `Launcher`, updated through v3.0.1; extend plot series slot for 3D FEBio in Phase 3, plus >50k-point stress benchmark and optional Iso-Stress explorer).*

---

## PHASE 3: 3D Simulation and Data Aggregation
*Status: To Do*

- **[ ] TASK 3.1:** Ingest real raw porcine experimental data (from Dr. Rodrigo Rodarte) into the C# API and run the numerical optimizer (MelloSilveiraTools) to generate the scalar constants.
- **[ ] TASK 3.2:** Run the step-by-step 1D numerical simulation in C# to extract the "Scalar" curve.
- **[ ] TASK 3.3:** Investigate literature methods to convert/recalibrate the extracted 1D scalar constants into valid 3D tensorial parameters.
- **[ ] TASK 3.4:** Program custom User-Defined Material (UDM) plugins in C++ for missing models in FEBio (e.g., Schapery). *(Safety Directive: Establish a strict 4-week Time-Box. If numerical convergence in C++ fails, restrict Schapery to C# 1D comparison and proceed with native FEBio models for 3D).* 
- **[ ] TASK 3.5:** Configure geometries, boundaries, and the converted 3D constants within **FEBio**.
- **[ ] TASK 3.6:** Run the FEBio Solver and export the results. Ingest back into SoftTissue Database.

---

## PHASE 4: Comparative Analysis and Writing (The Thesis Document)
*Status: To Do*

- **[ ] TASK 4.1:** Calculate statistical error metrics (RMSE, $R^2$, AIC/BIC) and extract execution metadata (machine resources, execution time, precision, number of iterations) comparing the 1D, 3D, and experimental results across the active constitutive models (Fung, Simplified Fung/Maxwell, Schapery, Weiss, HGO, and Poroviscoelasticity if retained). *(IN PROGRESS — `ComparisonMetricsCalculator`, `ExecutionMetadata`, and DB migration `0004` persist 1D `R²`, `RMSE`, `AIC`, `BIC`, sample/parameter counts, and execution duration in `mechanical_model_curve_fit_outputs`; 3D FEBio comparison remains pending in Phase 3).*
- **[ ] TASK 4.2:** Plot static Comparative Graphs (via Python script for high-res publication) superimposing experimental data and theoretical curves for **Fung, Schapery, Maxwell, Weiss, Poroviscoelasticity, and HGO**.
- **[ ] TASK 4.3:** Write the **"Introduction and Theoretical Framework"** chapters.
- **[ ] TASK 4.4:** Write the **"Materials and Methods"** chapter.
- **[ ] TASK 4.5:** Write the **"Results"** chapter.
- **[ ] TASK 4.6:** Write the **"Discussion and Conclusion"** chapters. *(Explicitly discuss Weiss hyperelasticity showing initial stress = final stress with zero relaxation).*
- **[ ] TASK 4.7:** Pass all chapters through the *High-Standard Paper Reviewer*.
