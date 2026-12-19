# Data Engineering Plan

Status: proposed; external CSVs remain in their original location and are not changed by this plan.

## Source inventory and provenance

| Source | Observed content | Current limitation |
|---|---|---|
| `groundwater_pinn_dataset.csv` | 5,991 rows; `x,y,t,h`; no nulls; 429 distinct coordinate pairs; 53 distinct times; 48 repeated `(x,y,t)` tuples | CRS, coordinate axis meaning, time units, head unit/datum, measurement method, QC flags, station IDs and provenance are not established from the CSV |
| `standard_pinn_decision_support_matrix.csv` | 20 named stations; 16 fields; no nulls; station coordinates fall within observation coordinate bounds | Source date, authority, score derivation, thresholds, policy version and linkage from each matrix row to observations are undocumented |

Record original file names, byte sizes, cryptographic checksums, received date, source/owner, license, and immutable raw location in a manifest when ingestion is authorized. A checksum records identity; it does not establish scientific validity. Preserve a raw layer and write all normalized/derived data to a separate versioned layer.

## WP1 tasks

| Task | Priority | Complexity | Dependencies | Deliverable and acceptance criteria | Risks |
|---|---|---|---|---|---|
| Confirm data dictionary, CRS, units, datum, time origin/calendar, station IDs, acquisition and QC method | Must-have | Medium | Data owner/domain expert | Signed-off metadata record; unknown fields remain explicitly unknown | Invented units or CRS invalidate physics and maps |
| Profile duplicate `(x,y,t)` tuples and compare their `h` values and source provenance | Must-have | Low-medium | Station identity and replicate semantics | Duplicate report with exact groups and proposed disposition; no row silently removed/averaged | Duplicates may be replicates, revisions, or conflicts |
| Define schema/range/finite-value checks and cross-file coordinate linkage | Must-have | Medium | Metadata confirmation | Versioned validation rules; failures quarantined with reasons; station matching rules documented | Range-only checks may accept bad observations |
| Define cleaning and feature derivation | Must-have | Medium | Duplicate and unit decisions | Reproducible transformation specification; raw values preserved; transforms fit only on training split | Imputation/aggregation can invent observations |
| Select split tied to deployment goal | Must-have | Medium | Clarify forecast target | Immutable split manifest; location/time grouping prevents tuple/near-neighbor leakage | Random row split can overstate generalization |
| Build provenance lineage | Should-have | Medium | Source owner/version | Each derived record links to raw source, transformation version and timestamp | Lost traceability after preprocessing |

## Validation and preprocessing rules to approve

- Parse numeric columns as finite values; reject `NaN`, infinities, malformed rows and unexpected columns into a report rather than silently dropping them.
- Confirm that `x` is longitude and `y` latitude before applying geographic bounds. Validate coordinates against an approved CRS and study polygon; use projected units for distance/derivative calculations when required.
- Confirm the units and reference datum for `t` and `h`; do not infer them from magnitude.
- Do not use the station matrix's risk/recommendation output fields as features for a model that predicts those same outputs. Keep inputs, labels, decision outputs, and explanatory evidence explicitly separated.
- `Pumping_Stress` is constant (1.0) in the supplied 20-row table and has no discriminating value as a feature. Do not use it to fit or validate a classifier.
- Determine whether identical tuples are exact duplicate exports, repeated measurements, revisions or conflicting records. Preserve all rows in raw storage; any aggregation must be authorized and documented.
- Inspect distributions, spatial coverage, temporal coverage, outliers and station-level data density with domain-aware rules. Flag questionable points for review; do not auto-remove by generic sigma thresholds.

## Leakage-safe evaluation split

Choose the split only after the target is fixed:

- **Future prediction at known stations:** hold out later time blocks per station; all records at a timestamp/replicate group stay together. Fit scalers on training records only.
- **Generalization to unseen stations:** hold out complete station/location groups; do not let the same coordinates or near-duplicate station records cross partitions.
- **Both claims:** use a spatial-temporal blocked test design, with a final untouched test partition. Report performance by station, time period and distance from training support.

Do not randomly split rows. Duplicate resolution precedes split construction, while preserving a link to each original row. Publish split indices or stable group IDs and seed/version; do not tune on the final test set.

## Outlier and missing-data policy

The supplied files have no missing values, but completeness does not establish correctness. Validate impossible/non-finite values after units are known. Investigate `h` values near 0 and the maximum 100.4 in context; do not classify them as outliers solely by magnitude. If missingness appears in later data, retain a missingness report and use only a domain-approved treatment; do not impute targets for PINN supervision without a justified observation model.

## Completion gate

WP1 is complete when the data owner has confirmed provenance and semantics, duplicate dispositions are traceable, preprocessing is reproducible, and the split matches the intended deployment claim. Until then, the dataset may support exploratory analysis only, not scientific model claims.
