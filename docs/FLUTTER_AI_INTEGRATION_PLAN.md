# Flutter AI Integration Plan

Status: proposed only. Preserve the existing six routes, screen layouts, color palette, typography, spacing and navigation. No new screen is currently necessary. Any interaction should be added inside existing panels using their current visual language and bilingual localization.

## Six-view mapping

| Existing view | Proposed capability | Required API | Minimal UI changes | New screen? | Dependency / restriction |
|---|---|---|---|---|---|
| Overview | Optional source-status badge and station summary only after user selects a station/product context | `POST /api/v1/stations/decision-support:lookup` | Add compact data-source/version label and loading/error/empty treatment within existing summary card | No | Do not replace Egypt-context demo KPIs with Chennai values; decide product/geography first |
| Explore | Later station markers/selection and source observation detail; PINN spatial inference only after validation | Station lookup; future `POST /api/v1/pinn/predict` for supported grid | Add selected-station detail to existing inspector; do not overlay unrelated coordinates or replace current synthetic heatmap | No | Requires CRS and map-domain agreement; PINN endpoint stays disabled until validated |
| Compare | Compare source station decisions or validated scenario outputs only when comparison semantics are approved | Station lookup; future validated inference API | Reuse current compare panel/table; show source and version per side | No | Do not compare matrix risk labels to synthetic pumping scenarios as if same model |
| Risk & Decision | Primary entry point for station lookup and matrix recommendation evidence; current `goalSeek` remains clearly demo-local | `POST /api/v1/stations/decision-support:lookup` | Add station search/coordinate input and a compact evidence/provenance panel; distinguish source guidance from demo risk/goal-seek | No | Recommendation policy owner and coordinate lookup rules required |
| Model Accuracy | Show validation report for a released model version, replacing no current metrics until approved | Future model metadata/evaluation endpoint or static versioned report asset | Add model/version/split/source label and held-out metric context; retain existing demo view as demo | No | Current PINN notebook metrics are in-sample; must not appear as validated service results |
| Data & Export | Show API contract/version and optionally export selected station response with provenance | Station lookup; future model metadata | Add endpoint status/source manifest and station-response export alongside existing CSV/API sample | No | Current API block is illustrative; clearly label until a real service exists |

## Shared client behavior

- Add a small API client/repository layer outside screen widgets. Keep URL configurable per environment and avoid secrets in Flutter Web.
- Parse typed response/error models. Include request ID, dataset/model version and source labels in state.
- Show loading, empty, timeout/offline, invalid input, ambiguous coordinate match and server error states within the existing component language. Retain last good view only if clearly marked stale.
- Keep deterministic station lookup distinct from model prediction. Use explicit source/product labels and units on every response.
- Keep current local synthetic workflow available; do not silently switch data sources or rename existing views/routes.
- Localize any new text in Arabic and English using the existing `HydroStrings` mechanism and preserve RTL/LTR behavior.

## Integration tasks

| Task | Priority | Complexity | Dependencies | Deliverable / acceptance | Risk |
|---|---|---|---|---|---|
| Confirm product context and source switch/selection model | Must-have | Low-medium | Product owner; geography decision | Approved UX note explicitly separating demo and station dataset | User may mistake one region for another |
| Add API client and typed DTO/error mapping | Must-have for live integration | Medium | Backend contract stable | No network code in widgets; correct typed errors and configurable base URL | CORS/network failures in web |
| Integrate station lookup in Risk & Decision | Must-have | Medium | Decision API and UI acceptance | Exact station result, evidence, recommendation and provenance; errors handled | Incorrect coordinate match can mislead |
| Add source labels in affected views | Must-have | Low-medium | Source identity conventions | All Chennai values visibly attributed; demo data remains identified as demo | Clutter or inconsistent attribution |
| Add spatial and compare integrations | Should-have | Medium-high | CRS/domain; approved semantics; API | Selection/comparison preserves current route behavior and labels | Incompatible coordinate domains |
| Surface validated model report/inference | Future | High | WP1/WP2 release gate and inference API | Versioned predictions and held-out evaluation context | Scientific overclaim or unsupported extrapolation |

## Screen acceptance principles

No navigation changes and no new route are required. New controls must use existing panel, field, button, typography and color tokens. Regression review should confirm all six routes, saved scenarios, keyboard shortcuts, CSV export, localization, and demo heatmaps continue to work. If the product needs a separate regional workflow later, first evaluate whether a clearly separated mode within existing navigation is sufficient; a new screen is not justified by current evidence.
