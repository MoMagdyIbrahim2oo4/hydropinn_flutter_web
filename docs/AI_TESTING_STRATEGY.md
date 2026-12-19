# AI Testing and Validation Strategy

Status: proposed release strategy. These checks are not run by this planning change, and software tests alone cannot establish scientific validity or approve water-management recommendations.

## Test layers and gates

| Layer | Priority | What to verify | Evidence / release gate |
|---|---|---|---|
| Data contract and quality | Must-have | Schema, types, finite values, CRS/units metadata, duplicate grouping, station linkage, source checksum/version | Reproducible validation report; unresolved fields remain explicit; no silent row removal |
| Decision service unit tests | Must-have | Exact lookup for all 20 stations; field fidelity; explanation uses only source fields; deterministic behavior | Golden source-row fixtures and exact field comparisons |
| Coordinate lookup tests | Must-have | Axis order, CRS, distance units, boundaries, ties, ambiguous and outside-area behavior | Approved geodesic/projected method and explicit abstention tests |
| API contract tests | Must-have | Request validation, response schema, error codes, provenance fields, unknown station | Versioned schema fixtures; no arbitrary success-shaped defaults |
| Backend integration tests | Must-have | Dataset loading/version mismatch, unavailable files, timeouts and request IDs | Typed errors and readiness behavior; station service independent of model runtime |
| PINN numerical/scientific tests | Must-have before inference | Analytic derivatives, normalized derivative chain rule, residual units, boundary/initial/forcing satisfaction | Domain-reviewed equation tests and physical consistency evidence |
| PINN evaluation | Must-have before performance claims | Grouped spatial/temporal held-out split, training-only preprocessing, baseline comparisons, metrics by station/time | Predeclared thresholds; untouched test report; reproduce from immutable run config |
| Robustness/uncertainty | Must-have before decisions use predictions | Domain-boundary, sparse-data, parameter sensitivity, seeds, uncertain inputs, OOD abstention | Support/uncertainty behavior documented and tested |
| Flutter integration regression | Must-have | All six routes, localization/RTL, themes, keyboard controls, saved scenarios, demo data, network loading/errors | Existing behavior retained; new station data visibly attributed |
| Security/operations | Must-have before public deployment | Input limits, CORS, auth as appropriate, no secrets in web client, logging/privacy, rate limits | Deployment review and monitored health/readiness |
| LLM/RAG quality | Deferred unless approved | Grounding, citations, abstention, adversarial/unanswerable queries, language parity | Curated corpus and task evaluation prove value beyond deterministic service |

## Decision service test cases

1. Each matrix station queried by exact name returns its original `Risk_Level`, `Risk_Score`, reduction, interventions and evidence values unchanged.
2. Normalization cases (case, surrounding whitespace) follow a documented rule; unknown and fuzzy-only names never silently map to a result.
3. Coordinate tests verify CRS/axis order and returned distance with independently computed reference points; ambiguous/tied results require confirmation or abstain.
4. Missing/corrupt/stale source manifest prevents a successful response. Every success includes actual source version/checksum and row identity.
5. Explanation tests assert that no factual number/text is introduced beyond fields in the structured response and the fixed template.

## PINN test cases

- Synthetic known-function test: autograd derivatives and the scaled physical residual agree with analytic results to a tolerance specified for the numeric precision.
- Unit tests for each normalization/denormalization and derivative scale factor; test variable axis order.
- Boundary/initial/forcing fixtures meet the domain-approved conditions; absent metadata causes a blocked validation state rather than an assumed condition.
- Duplicate/replicate groups never cross splits. All preprocessing statistics come from train partition only.
- Compare against persistence/interpolation baselines on the same untouched split; report per-station/time metrics and bias.
- Test out-of-domain coordinates, time, pumping rates and unsupported units; model service abstains or returns an explicitly approved unsupported result.
- Raster georeferencing tests use known coordinates and verify CRS, bounds, pixel centers, orientation and resolution.
- Do not use the existing in-sample notebook outputs as golden truth.

## Flutter acceptance scenarios

- Existing user can still visit Overview, Explore, Compare, Risk, Accuracy and Data views with demo operation intact when API is unavailable.
- Station lookup shows matched station, source label, dataset version, exact matrix recommendation and evidence; error/ambiguous states do not display stale output as current.
- Arabic and English text, RTL/LTR, light/dark palettes, keyboard navigation, saved scenarios and CSV export continue working.
- Any inference result shows model version, supported domain and validation context; the endpoint remains unavailable until model gate passes.

## Release blocking conditions

Block station guidance release if source provenance, field meaning, recommendation ownership, coordinate rules, or row-level fidelity is unresolved. Block PINN inference if physics, units, forcing/boundary/initial conditions, leakage-safe test results, uncertainty/support limits, or artifact provenance are unresolved. Block UI release if demo and Chennai data can be confused or existing navigation/functionality regresses. Treat LLM/RAG tests as out of scope until that capability is separately justified and approved.
