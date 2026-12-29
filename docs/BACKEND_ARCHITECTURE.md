# Backend Architecture Proposal

Status: design rationale retained; the modular monolith described below is now implemented as an ASP.NET Core minimal API on .NET 10 in `backend/` (Core + Api + DataTool), with station lookup, RAG assistant and fail-closed PINN gates. The `.NET 8` sample PINN payload/metrics in the Data & Export view are still illustrative and must not be read as a deployed or validated service.

## Recommended modular shape

Start with one deployable API process and two isolated modules; avoid microservices/infrastructure until operational scale requires them.

```text
Flutter client
  └─ API client (base URL/config, timeout, typed errors)
       └─ Backend API
            ├─ Station Decision Support module
            │    ├─ request/schema validation
            │    ├─ immutable matrix repository (version + checksum)
            │    └─ deterministic lookup/explanation
            └─ PINN inference module [disabled until scientific release gate]
                 ├─ model registry/manifest
                 ├─ input/domain validation
                 ├─ isolated model runtime/adapter
                 └─ output/provenance validation
```

The decision module must run without ML libraries or model files. PINN errors or missing artifacts must not prevent station lookup. A modular monolith is sufficient for the known scope; the existing UI's `.NET 8` contract makes .NET a low-friction candidate, but the implementation owner should confirm hosting/team requirements before choosing runtime. Do not add a database/vector store unless persistence/search needs emerge.

## API boundaries

| API | State | Purpose |
|---|---|---|
| `POST /api/v1/stations/decision-support:lookup` | Proposed, build first | Exact station or coordinate lookup returning source recommendation, evidence and lineage; details in `DECISION_SUPPORT_SPEC.md` |
| `POST /api/v1/pinn/predict` | Existing UI sample only; proposed for later | Validated inference for supported coordinate/time/scenario inputs after model approval; response must carry model/data version, units, validity/support and uncertainty |
| `GET /api/v1/health/live` and `/ready` | Proposed | Process liveness vs readiness; readiness checks configured data and only checks model when inference is enabled |

Do not retain the sample hard-coded response metrics as production results. Contract examples should be labeled illustrative until backed by a service and evaluated model.

## PINN model loading and versioning

Use a model manifest containing artifact ID/checksum, architecture/code revision, training dataset ID/version/checksum, preprocessing/scaler parameters, units/CRS, supported domain, equation/parameter configuration, evaluation report ID, training environment and approval status. Load only artifacts marked validated; fail readiness if model inference is enabled but artifact/manifest is missing or inconsistent. Never load arbitrary client-provided paths or model identifiers.

Use a stable adapter boundary (`load`, `validate_input`, `predict`, `validate_output`, `metadata`) so model framework/runtime can be chosen after evaluation. Keep artifacts immutable and deploy a new version side-by-side; provide explicit active-version selection and rollback. Responses must report the exact version used.

## Validation, error handling and observability

- Validate schema, numeric finiteness, ranges, units, CRS, scenario bounds, grid-size cap and requested outputs before inference.
- Return typed errors with request ID and safe message: invalid request, unsupported domain, unavailable dataset/model, ambiguous station match, inference failure. Do not turn exceptions into plausible numeric predictions.
- Reject out-of-domain requests or return an explicitly non-predictive status if the approved product contract allows it. Never silently extrapolate.
- Log request ID, endpoint, duration, dataset/model version, validation outcome and error code. Avoid logging unnecessary user-identifying data or full station records.
- Add timeouts, request-size limits, rate controls and deployment authentication appropriate to the host before public exposure. Secrets belong in deployment configuration, never Flutter/web source.
- Track data/model version in every response; monitor error rates and input-domain distribution. Any model change requires revalidation and a new version.

## Deployment stages

1. Local development with immutable fixture matrix and no model.
2. Contract/integration environment; Flutter targets a configurable API base URL.
3. Decision-support release after provenance, policy-owner and API acceptance.
4. PINN inference release only after scientific gate, security review and model card approval.

No hosting provider, database, cloud service, or model framework is selected by this proposal; those choices depend on project ownership and deployment constraints.
