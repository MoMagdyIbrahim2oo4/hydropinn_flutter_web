# PINN Inference Guide

## Current behavior

The API endpoint POST /api/v1/pinn/predict intentionally returns 503 MODEL_NOT_REGISTERED. No checkpoint exists. This remains the correct behavior until the model card release criteria are met.

## Registration contract for future model

A release must provide an immutable manifest with model ID/version, artifact checksum, code/runtime version, data version/checksum, feature order, scaler parameters, coordinate/time/head units and datum, supported domain/scenario ranges, equation and parameter sources, evaluation report, uncertainty behavior and domain-owner approval. The inference adapter must validate inputs and outputs and reject out-of-domain requests.

## Required inference flow

1. Validate physical coordinates/CRS, time, units and scenario inputs.
2. Check request against approved domain and parameter limits; abstain if unsupported.
3. Apply exactly the train-fitted transformations and evaluate a versioned artifact.
4. Convert output to documented head units/datum and validate finite values.
5. Return prediction, uncertainty/validity, source/model/data versions and request provenance.

Do not use the Flutter dashboard's synthetic demo values as external model observations. Until release, keep the 503 response and do not display a PINN forecast.
