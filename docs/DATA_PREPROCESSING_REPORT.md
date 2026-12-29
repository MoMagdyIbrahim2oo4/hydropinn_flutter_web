# PINN Data Preprocessing Report

## Dataset profile

The audit covered all 5,991 records in groundwater_pinn_dataset.csv. There are no parse errors or non-finite rows, 429 exact coordinate pairs, 53 distinct time values, 383 distinct x values and 390 distinct y values. Coordinate coverage spans x=77.960833–80.290278 and y=12.291667–14.433611; time spans 15–3422.25 in unknown units; h spans 0–100.4 in an unknown unit/datum.

There are 5,943 unique coordinate-time tuples across a rectangular coordinate/time combination count of 22,737 (26.1% occupied). Distinct observation times per coordinate range from 1 to 33 (median 9); distinct coordinates per time range from 1 to 284 (median 129). Global time gaps range 29–212 (median 61.125) in unknown time units. These are coverage diagnostics; nonuniform coverage is not itself an outlier.

## Duplicates and outlier screen

Forty exact (x,y,t) groups contain 48 additional rows beyond one per tuple. All 40 groups have conflicting h values; the maximum within-group range is 12.516125. No duplicates were deleted or averaged. The source owner must explain whether they are repeated measurements, revisions or conflicts.

A Tukey 1.5-IQR screen flags 365 h values as statistical candidates. The source unit, datum, instrument precision and QC rules are unknown, so these are review flags only and no values were removed.

## Splits and preprocessing

Two deterministic evaluation designs are generated:

- Spatial coordinate-group holdout: 300/64/65 unique coordinate pairs and 4,193/873/925 rows in train/validation/test. Exact coordinate pairs never cross partitions; nearby coordinates may, so this is not a strict spatial-block test.
- Chronological block holdout: 37/7/9 complete distinct time values and 4,443/793/755 rows in train/validation/test. All rows sharing a time remain together; this represents a future-time-at-known-domain experiment only.

Affine feature/target ranges are fitted on training rows separately for each split. No cleaned dataset is created because duplicate dispositions and physical semantics are unresolved. The split designs do not establish operational validity or resolve missing metadata.

Reproduce reports using `dotnet run --project backend/src/HydroPinn.DataTool -- --dataset PATH_TO_groundwater_pinn_dataset.csv --out ai/pinn/evaluation`.
