# Feature Implementation Plans

This directory collects detailed technical and architectural implementation plans across **MelloSilveiraTools** domains (Engineering / Soft-Tissue Biomechanics and Legal / Standalone Finance & Platform Hardening).

Plans are structured by **logical phases and technical dependencies**, **without fixed calendar dates or artificial deadlines**.

---

## Index of Implementation Plans

### Engineering & Soft-Tissue Biomechanics

| Plan File | Target Capability | Primary Technical Focus |
|---|---|---|
| [`interactive-frontend-dynamic-charting-layer.md`](./interactive-frontend-dynamic-charting-layer.md) | **Module 08: Interactive Frontend Layer** | Scientific Blazor WebAssembly (`.NET 10`) workbench containerized in Docker, Canvas/WebGL rendering (Apache ECharts / Plotly.js) to prevent freezes on dense time series, real-time NDJSON progress streaming, and edge physical input validation with zero local business rules. *(Core workbench implemented in `src/Hosts/MelloSilveiraTools.WebUi`.)* |
| [`febio-3d-tensorial-simulation-integration.md`](./febio-3d-tensorial-simulation-integration.md) | **Module 07: FEBio Integration & 3D Tensorial Simulation** | Closing the Data Triad (Experimental vs. 1D C# vs. 3D FEBio), deriving 3D tensorial cheat sheets, analytical $1\text{D} \to 3\text{D}$ parameter recalibration for uniaxial tension, C++ UDM subroutine for Schapery with strict effort contingency trigger, and headless FEBio solver automation with PostgreSQL persistence. |
| [`publication-charts-and-model-battle-tables-automation.md`](./publication-charts-and-model-battle-tables-automation.md) | **Module 09: Publication Charts & Model Battle Tables Automation** | Containerized Python pipeline (Matplotlib, Seaborn, Pandas) generating journal-grade static figures (vector PDF and TIFF $\ge 300\text{ DPI}$) and compiling LaTeX (`booktabs`) + Markdown Model Battle tables directly from PostgreSQL and generated CSVs. |

### Legal (JurisVault), Standalone Finance/Accounting & Platform Hardening

| Plan File | Target Capability | Primary Technical Focus |
|---|---|---|
| [`jurisvault-dotnet-migration-plan.md`](./jurisvault-dotnet-migration-plan.md) | **JurisVault → `.NET 10` Migration Plan (Fases 1–6)** | Architectural decisions, folder reorganization (`Common/`, `Engineering/`, `Legal/`, `Hosts/`), multi-tenant auth/OAuth/MFA/RBAC, 27-table Legal schema + `ClientPortal` RLS, Deno ports, transactional finance engine, React 18 SPA coexistence (`/legal/` + `/engineering/`), and Phase 6 OFX + Stone/Pagar.me V5 PoC. |
| [`jurisvault-dotnet-migration-progress.md`](./jurisvault-dotnet-migration-progress.md) | **JurisVault Migration Execution Log** | Phase-by-phase commit ledger (`d7da5de` → `62e9ed2`), live Docker/Testcontainers PostgreSQL verification (`4/4`), post-Phase 6 micro-adjustments (`119be0a`), and `NU1903` cleanup (`43a8791`). |
| [`stone-banking-roadmap.md`](./stone-banking-roadmap.md) | **Standalone `src/Finance/`, `src/Accounting/` & Banking Go-Live** | Audited roadmap covering Phase E.0 banking fixes, decoupled `src/Finance/` + `legal_finance_links` + `RunGroupOrder`, Stone OpenBank & Pagar.me V5 Go-Live, `src/Accounting/` double-entry + tax withholdings + NFS-e, Cash-Out v2 (FIDO2/OCRA + Maker-Checker), and Inter/Cora/Open Finance BYOK. |
| [`jurisvault-post-migration-audit-and-optimizations.md`](./jurisvault-post-migration-audit-and-optimizations.md) | **Post-Migration 5-Agent Audit & 4-Wave Remediation** | Consolidated read-only review (`.NET`, `DBA`, `Frontend`, `PM`, `QA/CI`) detailing UI↔API↔SQL contract bugs, security/RLS hardening, computational/bundle/Docker optimizations, `~1.950–2.500 LOC` simplification opportunities, CI/HTTP test gaps, and a 4-wave execution plan. |

---

## Cross-Cutting Directives Applied to Plans

1. **The "Why" Foundation:** Every plan explicitly records the rationale behind each technology or method choice, ensuring epistemological traceability in the Scientific Ledger.
2. **Strictly Containerized Execution:** Custom non-solver tools run isolated in Docker containers (Nginx/Blazor or `WebApi.Host` container, Python 3.12 container for publication, PostgreSQL for persistence). Only third-party native binaries (FEBio solver) are permitted as host-installed tools.
3. **Zero Business Rules on the Edge:** The frontend layer strictly handles presentation and edge input-range checks. All optimization, residual evaluation, and constitutive equations reside in the `MelloSilveiraTools` backend.
4. **Numerical Precision & Full Traceability:** Zero tolerance for manual transcription of results into publication tables. Comparative tables are computed directly from database records and tracked CSV artifacts.
