# PINN Validation Report

## Status: inference blocked

No PINN was trained or registered. TensorFlow and PyTorch are not installed in the available environment, and the dataset lacks confirmed units, CRS, head datum, aquifer parameters, boundary/initial conditions, pumping/recharge forcing and station/time semantics. A GTX 1650 is present, but hardware does not resolve the missing model specification. The /api/v1/pinn/predict endpoint therefore returns HTTP 503 MODEL_NOT_REGISTERED. This prevents invented outputs.

## Existing notebook findings

The preserved Colab notebook defines a SIREN/Fourier-feature network and residual Ss*h_t - K*(h_xx+h_yy), trains on the full observation tensor, and reports R² 0.9979, RMSE 0.3754 and MAE 0.0702 evaluated on that same training tensor. Those values are in-sample only and were not reproduced in this implementation. The notebook differentiates normalized coordinates and standardized head without restoring physical chain-rule factors in the residual. Boundary, initial and forcing terms are not established. Its raster transform also needs correction before geospatial use.

## Implemented safe portion

backend/src/HydroPinn.Core/Pinn/PinnScalers.cs contains affine input and affine/standardized output scaling plus first/second derivative conversion helpers (ported from the former `ai_backend/pinn_service.py`). Unit tests check chain-rule factors and verify that inference fails closed without a validated artifact. These helpers do not make the current PINN scientifically valid.

## Required evidence to unblock

- Domain-approved equation, sign convention, units and aquifer parameter sources.
- Initial/boundary conditions, pumping/recharge and aquifer-domain geometry.
- Duplicate disposition and a split appropriate to the deployment claim.
- Train-only scaling plus physical derivative transformations in residual evaluation.
- Analytic/synthetic derivative tests; held-out metrics against simple baselines; physical consistency and out-of-domain checks.
- Versioned artifact manifest, independent evaluation report and domain-owner approval.

The original notebook and historical outputs are untouched. A future corrected model must be a separate versioned experiment.
