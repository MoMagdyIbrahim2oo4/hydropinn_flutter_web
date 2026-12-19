# Machine Learning Evaluation Report

## Decision

No additional traditional ML model was trained or saved. The observation table has potential for a carefully split spatiotemporal forecasting study, but scientific target semantics, units, station IDs, duplicate meanings and forcing variables are unresolved. The decision matrix has only 20 rows, constant pumping stress and policy-output fields. A classifier would not be supportable; training on risk/recommendation fields would risk target leakage and would merely reproduce an unvalidated source policy.

## Available evaluation preparation

The implemented pipeline creates a deterministic exact-coordinate-group train/validation/test split and train-only affine preprocessing bounds. It is automated-tested. Because groups are randomly allocated rather than spatially blocked, nearby-coordinate leakage is not ruled out. No model metrics are reported from this split.

## Candidate future study

After data-owner review, define future-time prediction at known stations or prediction at held-out spatial areas. Compare a persistence/last-observation baseline and simple interpolation before selecting a supervised model or PINN. Freeze the spatial-temporal test design and acceptance thresholds before fitting. Report MAE, RMSE, R², bias and uncertainty by station, time and support; do not treat the 20-row decision matrix as a general training set.
