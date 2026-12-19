# PINN Evaluation Report

## PINN result

Not evaluated as a new or held-out PINN: no new PINN was trained. The existing notebook reports R² 0.9979, RMSE 0.3754 and MAE 0.0702 on its training rows; these are in-sample only. No independent prediction, physics residual, initial/boundary satisfaction, mass balance, uncertainty or OOD performance can be reported.

## Exploratory baseline evaluation

KNN inverse-distance baselines were evaluated on a 65-coordinate-group spatial test and a 9-time-block chronological test. Full actual metrics are in docs/TRAINING_EXPERIMENTS.md and ai/pinn/evaluation/baseline_evaluation.json. Their h unit is unknown; the spatial split may have nearby-coordinate leakage; the time split is not spatially independent. They are comparators for future experiments only.

## Required PINN metrics when unblocked

Report train/validation/test MAE, RMSE, R² and bias separately and by station/time/support; compare with simple baselines on the same frozen partitions. Report PDE residual in physical units, boundary and initial condition error, source/sink and mass-balance diagnostics where defined, seed/parameter sensitivity, uncertainty calibration and OOD abstention. Define acceptance limits with the domain owner before final test evaluation. No thresholds are invented here.
