# PINN Model Card

## Model status

No deployable model artifact is registered. The Colab notebook is a preserved experiment, not a production model. The PINN endpoint intentionally responds with 503 MODEL_NOT_REGISTERED.

## Intended use

No operational use is approved. A future candidate use would be groundwater-head estimation only within a domain and scenario range confirmed by a domain owner and explicitly validated.

## Inputs and output in the notebook

Inputs are x, y and t; output is h. Their physical units, coordinate reference system, time origin, head datum and acquisition meaning are not established by the supplied CSV.

## Training and evaluation

The notebook uses SIREN layers, Fourier features, adaptive data/physics losses, Adam, residual collocation enrichment and L-BFGS. It reports R² 0.9979, RMSE 0.3754 and MAE 0.0702 evaluated against the training observations. These are in-sample fit metrics; no independent validation result is established. They are not represented as model performance in the API.

Separate inverse-distance KNN interpolation baselines were evaluated on 925 held-out exact coordinate-group records and 755 later-time records. Best k=10 results were spatial MAE 4.3903, RMSE 7.7822, R² 0.0643 and temporal MAE 5.5534, RMSE 10.8259, R² -0.2036. The h unit is unknown; the spatial split may include nearby-location leakage; these are not PINN or operational forecast metrics. Full results are in docs/TRAINING_EXPERIMENTS.md.

## Known limitations and risks

- Physics coefficients/units are undocumented and the residual omits confirmed boundary, initial and forcing terms.
- Normalization derivatives are not converted to physical units in the notebook residual.
- 40 repeated tuple groups (48 extra rows) contain conflicting head values and await investigation.
- No model uncertainty, calibrated out-of-domain detector, independent evaluation, approval or artifact checksum exists.
- Geospatial export needs CRS-aware transform verification.

## Release criteria

Require source metadata, corrected physical formulation, leakage-safe validation matched to use, baselines, uncertainty/support limits, physical checks, immutable artifact manifest and domain review. Until then, do not provide water-management decisions from this notebook.
