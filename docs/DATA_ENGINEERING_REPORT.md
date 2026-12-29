# Data Engineering Report

## Executed audit

The read-only validator found 5,991 valid numeric records, no malformed/non-finite rows, 429 exact coordinate pairs and 53 time values. It identified 40 repeated (x,y,t) groups containing 48 extra rows beyond one row per group. Every repeated group has non-identical h values; within-group ranges vary, with a maximum difference of 12.516125. These groups require source-owner review; they are not safely removable duplicate lines.

No scientific units, CRS, head datum, acquisition method, station identifiers for all observation points, or replicate semantics were supplied. No clean dataset was generated and no observation was deleted or aggregated.

The numeric head column has mean 6.61634 and range 0–100.4 in its unspecified source unit. Pearson correlations are modest in magnitude in this raw table (h with x: -0.2243; h with y: -0.0321; h with t: -0.0210). These unadjusted correlations are descriptive only and do not establish spatial/temporal causality or suitability of a feature.

## Generated artifacts

- artifacts/data_quality_report.json: validation, ranges, descriptive statistics, Pearson correlations and repeated tuple values.
- artifacts/spatial_split_manifest.json: deterministic row indices for train/validation/test grouped by exact coordinate pair (seed 42).
- artifacts/preprocessing_parameters.json: affine [-1,1] numerical scaling parameters fit on train rows only. This is conditioning only; it does not establish scientific units.

The split assigns 300/64/65 coordinate groups and 4,193/873/925 rows to train/validation/test. It prevents the same exact coordinate pair from crossing sets, but nearby points may still cross partitions. It supports a limited held-out-coordinate experiment, not future-time forecasting or strict spatial-block generalization.

## Decision matrix profile

The 20-station matrix has no missing fields. Every station coordinate falls inside the observation CSV bounding rectangle. Pumping_Stress is constant at 1.0; 16 records recommend 30% reduction and four recommend 50% cut. Risk scores span 0.308–0.836 and labels are Moderate, Elevated and Critical. These labels/recommendations are source outputs; do not use them as model inputs to predict themselves.

## Reproduction and unresolved items

Run `dotnet run --project backend/src/HydroPinn.DataTool -- --dataset PATH_TO_groundwater_pinn_dataset.csv --out artifacts`. The tool writes reports and split indices without changing the source or creating a cleaned dataset. Before scientific preprocessing, resolve tuple conflicts and confirm units, CRS, datum, time meaning, station joins and measurement quality.

The generated scaling metadata is not authorization to feed values into a physical equation.
