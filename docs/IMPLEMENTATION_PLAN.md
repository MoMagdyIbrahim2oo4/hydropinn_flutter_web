# HydroPINN AI Implementation Plan

Status: implementation started in feature/ai-integration. This plan remains the scope and scientific release gate. The Flutter dashboard now calls the deterministic station and grounded retrieval services. The PINN notebook, synthetic demo asset and external datasets remain unchanged.

## Decision summary

Proceed first with source verification and a deterministic, traceable station reference service for the supplied 20-station Chennai matrix. Treat the current Egypt-context dashboard and its embedded synthetic aquifer data as a separate demo. Do not join those sources or replace the demo without an explicit product decision. Keep PINN inference blocked until its physical formulation, data meaning, and leakage-safe evaluation are reviewed. An LLM, RAG, and agents are not currently justified.

## Work packages and order

| ID | Work package | Priority | Complexity | Dependencies | Expected deliverables | Acceptance criteria | Main risks |
|---|---|---|---|---|---|---|---|
| WP1 | Data engineering | Must-have | Medium | Domain owner confirms data dictionary and provenance | Versioned source manifest; duplicate-resolution decision; validation and preprocessing spec; split manifest | Duplicate tuples are accounted for; units/CRS are documented or explicitly unknown; split prevents location/time leakage for the selected forecast target; repeatable data checks | Silent aggregation, wrong units, leakage, missing provenance |
| WP2 | PINN validation and improvement | Must-have before any inference | High | WP1; hydrogeologist/model owner supplies physical parameters and boundary/forcing information | Equation/units note; normalized derivative derivation; boundary-condition specification; experiment protocol; model card | Independent held-out evaluation exists; PDE residual is in consistent physical units; physical consistency and out-of-domain limits are reported; notebook remains preserved | Mis-specified physics, overclaiming in-sample fit, unidentifiable parameters |
| WP3 | Decision support service | Must-have first usable AI capability | Medium | Matrix provenance and approved meaning of fields/recommendations; WP1 coordinate semantics | Deterministic lookup rules; versioned matrix manifest; structured JSON response and explanation | Exact station lookup returns source row and provenance; coordinate lookup states distance/tie behavior; recommendations reproduce the matrix verbatim; unknown/out-of-radius queries abstain | Ambiguous duplicate locations, stale policy, false precision in nearest lookup |
| WP4 | Backend architecture | Must-have before Flutter calls services | Medium-high | WP3 contract; WP2 model readiness for inference route | Modular API service, schemas, validation, error contract, version/provenance headers, deployment notes | Decision endpoint usable without model dependencies; inference route disabled until a validated model is registered; errors are typed and observable | Premature coupling, model/runtime mismatch, deployment/security gaps |
| WP5 | LLM opportunities | Should-have assessment only; implementation deferred | Low assessment / high implementation | Curated authoritative sources, user stories, evaluation examples | Use-case decision record and grounded response requirements | A concrete task has measurable value beyond deterministic lookup; every factual claim can cite data/source; abstention is tested | Unsupported answers, unnecessary infrastructure, maintenance burden |
| WP6 | Flutter integration | Must-have after API contract approval | Medium | WP3/WP4 contract; explicit choice of which region/data product the app represents | Incremental API client and screen-specific loading/error/empty states | Existing routes, visual system and demo remain intact; Chennai station content is clearly separated; no unvalidated PINN numbers are presented as live results | Confusing demo with observations, UI regression, endpoint unavailability |
| WP7 | Testing and release gates | Must-have | Medium-high | WP1–WP6 artifacts | Unit, contract, integration, scientific validation and release checklist | Each endpoint and screen has acceptance evidence; model claims link to held-out evaluation; release blocked on failed scientific gates | Tests can validate software behavior but not scientific truth without domain review |

Priority definitions: **Must-have** means required before the capability can be represented as reliable; **Should-have** means useful after the core capability; **Future** means deferred unless requirements change.

## Recommended sequence and gates

1. **Gate A — provenance and scope:** identify data owner, intended geography, source/version/license, CRS, time/head units, station identity, recommendation authority, and whether Chennai content is in scope for the existing Egypt-context demo. No source merging before approval.
2. **WP1 — data engineering:** inspect repeated rows and physical ranges with domain input; do not auto-delete or average duplicates. Choose a validation split based on intended deployment (new station, future time, or both).
3. **WP2 — scientific PINN review:** derive/confirm the governing equation and all terms in physical units. Keep the existing notebook immutable; proposed corrections belong in a new experiment artifact after review. Do not train/deploy in this planning phase.
4. **WP3/WP4 — station service:** implement deterministic lookup first, independently of TensorFlow/PINN. Freeze its JSON contract and provenance behavior before client work.
5. **WP7 — service verification:** test source-row fidelity, coordinates, abstention, validation, and errors. A passing software test does not approve groundwater advice.
6. **WP6 — staged Flutter integration:** connect only the approved station workflow, with explicit Chennai labeling and existing design conventions. Keep the embedded demo path unchanged.
7. **Inference release gate:** only after WP1/WP2 domain and evaluation criteria pass, register a versioned PINN artifact and expose inference. Otherwise keep endpoint disabled and continue using existing demo behavior.
8. **WP5 — LLM reassessment:** revisit only after deterministic workflow feedback identifies a language task and authoritative knowledge sources are available.

## Cross-package risks and controls

- **Geography/data collision:** tag each response and screen with product/source identity; do not map Chennai stations into Egypt basin UI.
- **False scientific confidence:** separate the demo's displayed historical metrics from new validated model results; label in-sample values as historical demo metrics if retained.
- **Policy provenance:** preserve original recommendation text, risk score, source file checksum/version, row/station identifier, and lookup method.
- **Model drift/versioning:** pin data and model versions; return them in every inference response; define review cadence with the data owner.
- **Scope creep:** no LLM, vector store, agent, or new screen unless the user story and evaluation criteria justify it.

## Execution record

- Implemented read-only validation, duplicate detail reporting, descriptive statistics and correlation, deterministic exact-coordinate group splits, and train-only affine preprocessing metadata. No cleaned dataset is generated.
- Implemented deterministic station lookup and JSON API, including exact-name lookup and coordinate candidate confirmation.
- Implemented source-attributed BM25 retrieval, optional backend-only LLM provider, and Flutter entries in existing Risk & Decision and Data & Export views.
- Implemented derivative scaling helpers and a fail-closed PINN endpoint. Training/inference remains blocked by missing verified physical metadata, absent TensorFlow runtime, no validated artifact and no domain-approved evaluation.
- Python automated tests cover data pipeline, station service, API, retrieval and derivative scaling. Flutter tooling and live LLM credentials were unavailable.

## Deliverable map

- [DATA_ENGINEERING_PLAN.md](DATA_ENGINEERING_PLAN.md)
- [PINN_VALIDATION_PLAN.md](PINN_VALIDATION_PLAN.md)
- [DECISION_SUPPORT_SPEC.md](DECISION_SUPPORT_SPEC.md)
- [BACKEND_ARCHITECTURE.md](BACKEND_ARCHITECTURE.md)
- [FLUTTER_AI_INTEGRATION_PLAN.md](FLUTTER_AI_INTEGRATION_PLAN.md)
- [AI_TESTING_STRATEGY.md](AI_TESTING_STRATEGY.md)
- [AI_READINESS_ASSESSMENT.md](AI_READINESS_ASSESSMENT.md)

## Review decisions required before development

1. Confirm whether the target user workflow includes the Chennai station data or the existing Egypt-context synthetic demo; do not assume they are one system.
2. Confirm source units, CRS, station identity, duplicate semantics, and who owns/approves risk labels and pumping reductions.
3. Confirm decision-service runtime/hosting constraints and the API owner. The current `.NET 8` snippet is a UI contract example, not an implemented backend.
4. Approve a PINN scientific review with a groundwater domain expert before any training or inference work.
