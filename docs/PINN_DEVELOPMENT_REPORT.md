# PINN Development Report

## Outcome

The original Colab notebook was preserved. A separate research area was added under ai/pinn. No PINN was trained or registered because the project data does not identify the physical model or its units/conditions. The API continues to reject inference safely. Work completed includes duplicate/coverage analysis, spatial and chronological holdout tooling, train-only scalers, exploratory KNN interpolation baselines, affine derivative scaling tests, and a fail-closed physical configuration validator.

## Existing notebook audit

- Architecture: six 256-unit SIREN layers with random Fourier features, adaptive data/physics loss weights, Adam (3,000 epochs), residual-based collocation enrichment and L-BFGS.
- Inputs/target: x, y, t → h. The notebook scales all inputs with MinMaxScaler and h with StandardScaler before any train/test split; it uses the whole dataset for optimization and final metrics.
- Physics: Ss*h_t - K*(h_xx+h_yy), with constants written as 2e-5 and 2e-4 but no documented units, source or site calibration.
- Evaluation: R²=0.9979, RMSE=0.3754, MAE=0.0702 are evaluated on the training observations. They are in-sample and cannot support generalization claims.
- Missing terms: no documented initial condition, boundary conditions, pumping/recharge forcing, aquifer classification, geometry or parameter provenance.
- Spatial export: EPSG:4326 is asserted without CRS evidence and a fixed 100-unit pixel size is used for degree-like coordinates. This is not verified georeferencing.

## Engineering conclusion

SIREN/Fourier features may approximate smooth fields but architecture choice cannot repair a mis-specified PDE, leakage or absent conditions. A held-out-coordinate KNN interpolation baseline and a chronological KNN baseline were run. Their metrics are recorded in ai/pinn/evaluation/baseline_evaluation.json. They are weak exploratory comparators, not a PINN comparison and not approved forecasts.

No existing PINN score was reproduced or compared because the notebook uses in-sample evaluation and the current runtime does not contain TensorFlow/PyTorch. A GTX 1650 is present, but a GPU does not supply missing aquifer properties or boundary/forcing data.

## Required to continue

See PHYSICAL_MODEL_DOCUMENTATION.md and MODEL_CARD.md. Once the data owner supplies metadata and a hydrogeologist approves the equation and conditions, implement that formulation as a new versioned experiment, test it on manufactured solutions, and compare it on the same frozen spatial and temporal holdouts as the baseline.
