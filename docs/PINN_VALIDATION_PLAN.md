# PINN Validation and Improvement Plan

Status: validation plan only. The supplied notebook and historical outputs are preserved; no training, edits, or deployment are performed.

## Existing experiment

The notebook uses `x,y,t` inputs and `h` output; min-max input scaling; standardized head; a six-layer, 256-unit SIREN network with Fourier features; adaptive data/physics loss weights; Adam for 3,000 epochs; residual-based collocation enrichment; and L-BFGS fine-tuning. Its residual is written as `Ss*h_t - K*(h_xx+h_yy)` with constants `Ss=2e-5` and `K=2e-4`.

It reports R²=0.9979, RMSE=0.3754 and MAE=0.0702 on predictions for the same full observation tensor used in training. These are in-sample results and are not independent validation. They must not be presented as generalization performance.

## Scientific review questions

| Topic | Finding to resolve | Required evidence / deliverable | Priority / complexity / dependencies |
|---|---|---|---|
| Governing equation | The residual is a homogeneous diffusion form; suitability for this aquifer is not established | Domain expert derivation, assumptions, sign convention, dimensional analysis and parameter definitions | Must-have / High / WP1 metadata + hydrogeologist |
| Physical units | Units of `x,y,t,h,K,Ss` are not given; values alone cannot identify them | Approved units and datum; parameters with source and uncertainty | Must-have / Medium / data owner |
| Normalization | Differentiation occurs through normalized `x,y,t` and standardized `h`, while the residual is written as if derivatives were physical | Explicit chain-rule factors for each derivative; unit-consistent residual and loss scaling | Must-have / High / units and equation |
| Boundary/initial conditions | No boundary/initial losses or conditions are visible in the notebook | Domain geometry, initial head field, boundary types/values and evidence | Must-have / High / domain owner |
| Forcing | No explicit pumping-well source/sink, recharge, leakage or time-varying forcing is included | Forcing inventory and time/space series, or documented justified omission | Must-have / High / field/model records |
| Heterogeneity | Constant coefficients are assumed; aquifer heterogeneity is not addressed | Evidence for homogeneous approximation or spatial parameter strategy | Should-have / High / hydrogeologist |
| Collocation | Uniform samples over bounding box may include unsupported domain areas and ignore observation gaps | Valid-domain mask and coverage diagnostics; collocation strategy | Should-have / Medium / geometry and QC |
| Geospatial export | EPSG:4326 plus fixed 100-unit pixel size is not a defensible transform for degree coordinates | CRS-aware transform/resolution test and known control points | Must-have before raster use / Medium / CRS confirmation |

## Evaluation design

1. State the prediction claim: interpolation at observed stations, future prediction at known stations, or spatial transfer to unseen locations. These claims require different holdouts.
2. Use WP1's grouped spatial/temporal split. Exclude duplicate/replicate groups from crossing partitions. Fit all scalers using training data only and carry scaler parameters with the model artifact.
3. Establish baselines: persistence/last observation where appropriate, a simple spatial-temporal interpolation baseline, and a non-PINN supervised baseline only if the target and sample design justify it.
4. Report held-out MAE, RMSE, R² and bias by station and time block, plus coverage and uncertainty. Define acceptance thresholds with the domain owner before seeing final test results; do not invent thresholds now.
5. Evaluate physics separately: residual distribution in physical units over valid collocation locations; boundary and initial condition violations; mass balance where the governing formulation supports it; sensitivity to `K`, `Ss`, forcing and collocation seeds.
6. Test out-of-domain requests and sparse-support regions. The service must reject or mark unsupported predictions rather than silently extrapolate.
7. Reproduce the final result from a clean environment and immutable data/model version; retain logs/configuration, package versions, random seeds, and checkpoints.

## Required experiments (after review approval)

| Experiment | Purpose | Comparison | Acceptance evidence |
|---|---|---|---|
| E1: data-only baseline | Establish signal and leakage-safe reference | Training-only scaling; blocked holdout | Holdout metrics and per-group errors |
| E2: corrected physical residual | Verify units and chain rule | Analytic/synthetic solution with known derivatives | Residual and gradient match expected physical solution within predeclared numerical tolerance |
| E3: boundary/initial/forcing ablation | Measure contribution of each supported physical term | With/without each justified term | Held-out and physical diagnostics; no selection on test set |
| E4: collocation sensitivity | Check stability to sampling strategy/seed | Uniform valid-domain vs adaptive residual sampling | Variance across seeds and spatial residual maps |
| E5: parameter sensitivity | Establish dependence on uncertain aquifer parameters | Plausible domain-approved ranges | Sensitivity/uncertainty summary, not a single false-precision score |
| E6: geospatial output check | Verify prediction grid georeferencing | Known CRS/control points | Bounds, orientation, resolution and sample locations agree |

## Completion and deployment gate

The PINN remains an experiment until equation/units/forcing are approved, duplicate and split policy is frozen, independent holdout results meet predeclared domain-approved criteria, physical consistency is demonstrated, uncertainty/support limits are described, and model artifact provenance is complete. A successful optimization run or high training R² is insufficient. Any future corrected implementation must be a new versioned experiment and must not overwrite the original notebook.
