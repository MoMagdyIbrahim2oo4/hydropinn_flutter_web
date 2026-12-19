# PINN Training Experiments

## Executed experiments

No PINN optimization was run. A GPU is present (GeForce GTX 1650, 4 GB) but the Python environment has no PyTorch/TensorFlow. More importantly, the source files do not establish a defensible governing equation, units, boundary/initial conditions or pumping/recharge forcing. Training the current residual with invented constants would violate scientific requirements.

Two CPU nearest-neighbor inverse-distance interpolation baselines were run using NumPy on training-only min-max-scaled x/y/t. Duplicate groups remain intact in one split partition.

| Holdout design | k | MAE (h unit unknown) | RMSE (h unit unknown) | R² | Mean bias |
|---|---:|---:|---:|---:|---:|
| Exact coordinate groups held out | 1 | 5.5827 | 10.1679 | -0.5973 | -0.8914 |
| Exact coordinate groups held out | 5 | 4.5789 | 8.2149 | -0.0426 | -1.0576 |
| Exact coordinate groups held out | 10 | 4.3903 | 7.7822 | 0.0643 | -0.8393 |
| Later time values held out | 1 | 5.7979 | 11.0700 | -0.2585 | -4.4107 |
| Later time values held out | 5 | 5.5278 | 10.8672 | -0.2128 | -4.4742 |
| Later time values held out | 10 | 5.5534 | 10.8259 | -0.2036 | -4.6623 |

These are actual held-out baseline metrics, but h units/datum are unknown. Spatial split is random by exact coordinates, not spatially blocked; temporal test contains future times but may reuse locations. The low/negative R² indicates these simple baselines do not explain much variance under these split designs. The notebook's in-sample metrics are not comparable. No PINN, Random Forest, GP or other ML result is claimed.

Full reproduction metadata and metrics: ai/pinn/evaluation/baseline_evaluation.json. Visualization: ai/pinn/visualizations/baseline_rmse.svg.

## Deferred runs

- Existing PINN reproduction on a leakage-safe split: blocked by absent TensorFlow/runtime and scientific setup; original notebook uses full data for fit and scoring.
- Corrected PINN ablations, Adam/L-BFGS, collocation sampling, uncertainty and physical residual maps: blocked by missing approved equation/parameters/conditions.
- Out-of-domain and geospatial raster tests: blocked by unconfirmed CRS/domain geometry.

Do not interpret the baseline or notebook outputs as deployed forecasts.
