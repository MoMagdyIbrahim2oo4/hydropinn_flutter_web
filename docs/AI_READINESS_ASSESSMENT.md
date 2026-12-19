# HydroPINN AI Readiness Assessment

Assessment date: 2026-11-17

## Scope and source boundaries

This review covers the checked-out Flutter repository and three user-provided files located outside the repository:

- `groundwater_pinn_dataset.csv`
- `standard_pinn_decision_support_matrix.csv`
- `PINN_Model_using_T4_GPU_google_colab.ipynb`

Those external files were read in place. They were not copied into or modified in the repository. The referenced ChatGPT conversation was treated as context; its quoted prompt text was not treated as higher-priority instructions.

## Existing application

The repository is a Flutter Web dashboard with six established views: overview, spatial exploration, scenario comparison, risk and decision support, model accuracy, and data export. It already displays precomputed scenario grids, PINN/MODFLOW metrics, risk scores, a goal-seek calculation, and a sample `.NET 8` prediction API contract. The app loads `assets/data/hydro_data.json` locally. There is no implemented inference backend, model artifact loader, live API client, LLM assistant, or RAG pipeline.

The embedded JSON identifies itself as a synthetic single-well aquifer demo with a local domain from -500 to 500 and a baseline pumping rate of -40,000 m³/day. Its described regional UI context is Egypt. It must not be presented as measurements or predictions for the supplied Chennai stations.

## Supplied data audit

### Spatiotemporal observations

`groundwater_pinn_dataset.csv` contains 5,991 rows and four numeric fields: `x`, `y`, `t`, and `h`. There are no missing values. The coordinate ranges are longitude-like `x` 77.960833–80.290278 and latitude-like `y` 12.291667–14.433611. Time ranges from 15 to 3422.25, and head ranges from 0 to 100.4. There are 429 distinct coordinate pairs, 53 distinct time values, 5,943 unique `(x,y,t)` tuples, and 48 repeated tuples. Repeated tuples should be investigated and resolved with domain rules (for example, replicate aggregation only if scientifically justified) before a train/validation/test split.

The values and ranges alone do not establish coordinate reference system, time units, head units/datums, aquifer properties, boundary/initial conditions, or pumping/recharge forcing. Those metadata are prerequisites for defensible physical calibration and operational use.

### Station decision matrix

`standard_pinn_decision_support_matrix.csv` contains 20 station rows and 16 columns, with no missing values. All 20 station coordinates fall within the observation dataset's coordinate bounds. It includes a risk label and score, urban influence, pumping stress, recommended reduction, intervention text, rainfall, land-use intensity, population density, distance to urban centres, trend, variability, and mean water level.

This is a small decision-support table, not a sufficiently large labelled training set for a general-purpose classifier. `Pumping_Stress` is constant at 1.0, and recommendations contain only two reduction levels (16 rows at 30%, 4 at 50%). Recommendation fields and risk labels are policy/decision outputs; using them as features to predict the same decision would leak the answer. Keep the matrix as a traceable reference for station lookup and policy explanation, not as evidence of model accuracy.

## Existing PINN notebook review

The notebook uses a six-layer SIREN network with Fourier features, an adaptive data/physics loss weighting scheme, Adam training, residual-based collocation enrichment, and an L-BFGS fine-tuning stage. Inputs are `(x,y,t)` and output is groundwater head `h`. Its stated residual is `Ss * h_t - K * (h_xx + h_yy)` with `K=2e-4` and `Ss=2e-5`.

Key validity issues to resolve before trusting or deploying its predictions:

1. The reported final R²=0.9979, RMSE=0.3754, and MAE=0.0702 are calculated on `X_tf`, which contains the same observations used for optimization. They are in-sample fit metrics, not held-out validation results. The checked-in notebook output is historical output and was not reproduced in this review.
2. The inputs are min-max transformed and the target is standardized, but the PDE derivatives are taken with respect to normalized coordinates and standardized output. The residual does not apply the chain-rule/unit conversions needed to express the governing equation in physical units.
3. The residual uses a simplified homogeneous diffusion equation. The notebook does not encode or document boundary conditions, initial conditions, pumping terms, recharge, heterogeneity, or a derivation tying the constants to this site's aquifer and units.
4. Randomly sampling the bounding box does not by itself ensure physically valid collocation locations or meaningful coverage of the observation gaps.
5. The raster export declares `EPSG:4326` and creates a transform using a fixed 100-unit pixel size. For longitude/latitude inputs, that is not a valid geographic pixel size/georeferencing transform; exports must derive correct bounds, resolution, orientation, and CRS.
6. Duplicate `(x,y,t)` tuples need investigation. Any split must be grouped by station/location and/or time to avoid near-duplicate leakage, with a clearly stated deployment target.

Conclusion: preserve this notebook as an experiment. Do not serve its outputs as validated forecasts until physical scaling, boundary/forcing terms, data provenance, leakage-safe evaluation, and spatial export are corrected and independently checked.

## Suitable AI scope and architecture

The defensible first increment is deterministic, data-grounded decision support for the 20 supplied stations: retrieve a station by identifier or coordinates, show its observed/context fields and source risk/recommendation, and explain the recommendation using those recorded fields. Return source values and provenance in structured JSON. This is not a new trained ML model and should clearly label recommendations as supplied reference guidance.

For future forecasting, establish a separate backend service boundary (the UI already documents a sample REST contract) that accepts validated coordinates, time, units, and scenario parameters; loads a versioned model; returns prediction, uncertainty/validity range, model version, and provenance; and rejects requests outside its calibrated domain. Keep the Flutter UI and existing demo asset separate until there is an agreed migration from the synthetic Egypt demo to the Chennai data.

An LLM is not currently justified. Natural-language explanations can be generated from structured station/model results later, but a free-form assistant or RAG system would add unsupported-answer risk without a curated knowledge corpus, source attribution, and evaluation set. No LLM, vector database, or additional classifier should be added merely to satisfy an AI label.

## Recommended validation plan

1. Confirm data dictionary, coordinate reference system, time/head units and datum, station identity rules, pumping/recharge history, aquifer parameters, and applicable decision thresholds with the domain owner.
2. Resolve the 48 repeated spatiotemporal records and inspect outliers and station/time coverage with domain-aware plots and checks.
3. Define a leakage-safe evaluation split (for example, held-out stations or future time periods, depending on intended use); fit preprocessing only on training data; report MAE/RMSE/R² against a simple baseline and by station/time range.
4. Re-derive the PDE in physical units and document all forcings and boundary/initial conditions. Check residual units and gradients with analytic/synthetic cases before retraining.
5. Check physical consistency and out-of-domain behavior separately from observational fit. Quantify uncertainty and abstain outside the supported domain.
6. Validate station decision guidance against the responsible groundwater authority's criteria. Keep recommendations traceable to the matrix until a reviewed policy is available.
7. Only then integrate the backend with the existing Flutter screens, retaining current navigation and visual design and adding loading/error handling around the API.

## Change record

This assessment adds no executable AI code and makes no changes to Flutter, the embedded demo data, or the supplied external files. It records the evidence and prerequisites needed to avoid presenting unrelated or unvalidated results as production AI output.
