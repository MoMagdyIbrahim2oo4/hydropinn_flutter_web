"""Read-only validation and leakage-safe spatial group split utilities."""

from __future__ import annotations

import csv
import json
import math
import random
import statistics
from collections import defaultdict
from pathlib import Path
from typing import Any


def validate_observations(path: str | Path) -> dict[str, Any]:
    required = {"x", "y", "t", "h"}
    rows = []
    errors = []
    with Path(path).open("r", encoding="utf-8-sig", newline="") as handle:
        reader = csv.DictReader(handle)
        if not reader.fieldnames or not required.issubset(reader.fieldnames):
            raise ValueError("Expected columns x,y,t,h")
        for line, row in enumerate(reader, start=2):
            try:
                item = {key: float(row[key]) for key in required}
                if not all(math.isfinite(value) for value in item.values()):
                    raise ValueError("non-finite numeric value")
                rows.append(item)
            except (TypeError, ValueError, KeyError) as exc:
                errors.append({"line": line, "error": str(exc)})
    grouped: dict[tuple[float, float, float], list[float]] = defaultdict(list)
    by_coordinate: dict[tuple[float, float], list[float]] = defaultdict(list)
    by_time: dict[float, set[tuple[float, float]]] = defaultdict(set)
    for row in rows:
        grouped[(row["x"], row["y"], row["t"])].append(row["h"])
        by_coordinate[(row["x"], row["y"])].append(row["t"])
        by_time[row["t"]].add((row["x"], row["y"]))
    duplicates = []
    for key, values in grouped.items():
        if len(values) > 1:
            duplicates.append({
                "x": key[0], "y": key[1], "t": key[2], "count": len(values),
                "headValues": values, "headRange": max(values) - min(values),
                "disposition": "review_required_no_automatic_drop_or_aggregation",
            })
    columns = {key: [row[key] for row in rows] for key in required}
    ranges = {key: {"min": min(vals), "max": max(vals)} for key, vals in columns.items()} if rows else {}
    descriptive = {}
    for key, values in columns.items():
        ordered = sorted(values)
        def quantile(fraction: float) -> float | None:
            if not ordered:
                return None
            position = fraction * (len(ordered) - 1)
            lower = int(position)
            upper = min(lower + 1, len(ordered) - 1)
            return ordered[lower] + (ordered[upper] - ordered[lower]) * (position - lower)
        descriptive[key] = {
            "mean": statistics.fmean(values) if values else None,
            "sampleStdDev": statistics.stdev(values) if len(values) > 1 else None,
            "p25": quantile(0.25), "median": quantile(0.5), "p75": quantile(0.75),
        }
    correlations = {}
    if len(rows) > 1:
        names = sorted(required)
        means = {key: statistics.fmean(columns[key]) for key in names}
        stds = {key: statistics.stdev(columns[key]) for key in names}
        for left in names:
            correlations[left] = {}
            for right in names:
                if stds[left] == 0 or stds[right] == 0:
                    correlations[left][right] = None
                else:
                    correlations[left][right] = sum(
                        (a - means[left]) * (b - means[right])
                        for a, b in zip(columns[left], columns[right])
                    ) / ((len(rows) - 1) * stds[left] * stds[right])
    unique_times = sorted(by_time)
    time_gaps = [right - left for left, right in zip(unique_times, unique_times[1:])]
    coordinate_counts = [len(set(times)) for times in by_coordinate.values()]
    time_counts = [len(coords) for coords in by_time.values()]
    observed_tuples = len(grouped)
    full_rectangular_size = len(by_coordinate) * len(unique_times)
    h_values = columns.get("h", [])
    h_sorted = sorted(h_values)
    if h_sorted:
        q1_pos, q3_pos = .25 * (len(h_sorted) - 1), .75 * (len(h_sorted) - 1)
        q1 = h_sorted[int(q1_pos)] + (h_sorted[min(int(q1_pos) + 1, len(h_sorted)-1)] - h_sorted[int(q1_pos)]) * (q1_pos-int(q1_pos))
        q3 = h_sorted[int(q3_pos)] + (h_sorted[min(int(q3_pos) + 1, len(h_sorted)-1)] - h_sorted[int(q3_pos)]) * (q3_pos-int(q3_pos))
        iqr = q3 - q1
        tukey_low, tukey_high = q1 - 1.5 * iqr, q3 + 1.5 * iqr
        statistical_outlier_rows = [i for i, row in enumerate(rows) if row["h"] < tukey_low or row["h"] > tukey_high]
    else:
        q1 = q3 = iqr = tukey_low = tukey_high = None
        statistical_outlier_rows = []
    return {
        "schemaVersion": 1,
        "source": Path(path).name,
        "rowCount": len(rows) + len(errors),
        "validRowCount": len(rows),
        "invalidRows": errors,
        "columns": sorted(required),
        "ranges": ranges,
        "descriptiveStatistics": descriptive,
        "pearsonCorrelation": correlations,
        "uniqueCoordinatePairs": len({(r["x"], r["y"]) for r in rows}),
        "uniqueTimes": len({r["t"] for r in rows}),
        "uniqueXValues": len({r["x"] for r in rows}),
        "uniqueYValues": len({r["y"] for r in rows}),
        "spatiotemporalCoverage": {
            "observedUniqueCoordinateTimeTuples": observed_tuples,
            "coordinateTimesRectangleSize": full_rectangular_size,
            "fractionOfCoordinateTimeRectangleObserved": observed_tuples / full_rectangular_size if full_rectangular_size else None,
            "distinctTimesPerCoordinate": {
                "min": min(coordinate_counts), "median": statistics.median(coordinate_counts), "max": max(coordinate_counts),
            } if coordinate_counts else {},
            "distinctCoordinatesPerTime": {
                "min": min(time_counts), "median": statistics.median(time_counts), "max": max(time_counts),
            } if time_counts else {},
            "globalTimeGapQuantiles": {
                "min": min(time_gaps), "median": statistics.median(time_gaps), "max": max(time_gaps),
            } if time_gaps else {},
        },
        "headStatisticalOutlierScreen": {
            "method": "Tukey_1.5_IQR_on_raw_h_values",
            "candidateCount": len(statistical_outlier_rows),
            "candidateRowIndicesZeroBased": statistical_outlier_rows,
            "iqrBoundsInUnspecifiedSourceUnit": [tukey_low, tukey_high],
            "disposition": "review_candidates_only_no_rows_removed",
        },
        "duplicateTupleGroupCount": len(duplicates),
        "rowsInDuplicateGroups": sum(d["count"] for d in duplicates),
        "extraRowsBeyondFirstPerTuple": sum(d["count"] - 1 for d in duplicates),
        "duplicateGroups": duplicates,
        "scientificMetadataStatus": "not_provided_units_crs_datum_and_measurement_provenance_unknown",
        "cleanDatasetCreated": False,
    }


def spatial_group_split(path: str | Path, seed: int = 42, train: float = 0.7, validation: float = 0.15) -> dict[str, Any]:
    if not 0 < train < 1 or not 0 < validation < 1 or train + validation >= 1:
        raise ValueError("train and validation proportions must be positive and sum to less than one")
    groups: dict[tuple[float, float], list[int]] = defaultdict(list)
    with Path(path).open("r", encoding="utf-8-sig", newline="") as handle:
        reader = csv.DictReader(handle)
        if not reader.fieldnames or not {"x", "y", "t", "h"}.issubset(reader.fieldnames):
            raise ValueError("Expected columns x,y,t,h")
        for index, row in enumerate(reader):
            x, y, t, h = (float(row[k]) for k in ("x", "y", "t", "h"))
            if not all(math.isfinite(v) for v in (x, y, t, h)):
                raise ValueError(f"Non-finite row at zero-based index {index}")
            groups[(x, y)].append(index)
    keys = sorted(groups)
    random.Random(seed).shuffle(keys)
    n_train = max(1, int(len(keys) * train))
    n_val = max(1, int(len(keys) * validation))
    if n_train + n_val >= len(keys):
        n_val = max(1, len(keys) - n_train - 1)
    partitions = {"train": keys[:n_train], "validation": keys[n_train:n_train+n_val], "test": keys[n_train+n_val:]}
    by_name = {name: [i for key in part for i in groups[key]] for name, part in partitions.items()}
    group_names = {name: set(part) for name, part in partitions.items()}
    overlap = any(group_names[a] & group_names[b] for a, b in (("train", "validation"), ("train", "test"), ("validation", "test")))
    return {
        "schemaVersion": 1, "seed": seed, "strategy": "spatial_group_holdout_by_exact_coordinate_pair",
        "claimSupported": "generalization_to_exact_coordinate_groups_held_out; nearby_spatial_leakage_not_excluded; not_future_time_forecasting",
        "groupCounts": {name: len(part) for name, part in partitions.items()},
        "rowCounts": {name: len(indices) for name, indices in by_name.items()},
        "rowIndices": by_name,
        "groupOverlap": overlap,
    }


def temporal_block_split(path: str | Path, train: float = 0.7, validation: float = 0.15) -> dict[str, Any]:
    """Chronologically hold out whole unique time values; not spatial holdout."""
    if not 0 < train < 1 or not 0 < validation < 1 or train + validation >= 1:
        raise ValueError("train and validation proportions must be positive and sum to less than one")
    rows = []
    with Path(path).open("r", encoding="utf-8-sig", newline="") as handle:
        reader = csv.DictReader(handle)
        if not reader.fieldnames or not {"x", "y", "t", "h"}.issubset(reader.fieldnames):
            raise ValueError("Expected columns x,y,t,h")
        for index, row in enumerate(reader):
            values = {key: float(row[key]) for key in ("x", "y", "t", "h")}
            if not all(math.isfinite(v) for v in values.values()):
                raise ValueError(f"Non-finite row at zero-based index {index}")
            rows.append(values)
    times = sorted({row["t"] for row in rows})
    if len(times) < 3:
        raise ValueError("At least three distinct time values are needed")
    n_train = max(1, int(len(times) * train))
    n_validation = max(1, int(len(times) * validation))
    if n_train + n_validation >= len(times):
        n_validation = max(1, len(times) - n_train - 1)
    train_times = set(times[:n_train])
    validation_times = set(times[n_train:n_train+n_validation])
    test_times = set(times[n_train+n_validation:])
    partitions = {
        "train": [i for i, row in enumerate(rows) if row["t"] in train_times],
        "validation": [i for i, row in enumerate(rows) if row["t"] in validation_times],
        "test": [i for i, row in enumerate(rows) if row["t"] in test_times],
    }
    return {
        "schemaVersion": 1, "strategy": "chronological_holdout_by_unique_time_value",
        "claimSupported": "future_time_at_observed_spatial_domain_only; not_unseen_station_generalization",
        "timeRanges": {
            "train": [min(train_times), max(train_times)],
            "validation": [min(validation_times), max(validation_times)],
            "test": [min(test_times), max(test_times)],
        },
        "distinctTimeCounts": {"train": len(train_times), "validation": len(validation_times), "test": len(test_times)},
        "rowCounts": {name: len(indices) for name, indices in partitions.items()},
        "rowIndices": partitions,
    }


def fit_affine_preprocessing(path: str | Path, train_row_indices: list[int]) -> dict[str, Any]:
    """Fit numeric ranges on train rows only; emit parameters, never a cleaned dataset."""
    if not train_row_indices:
        raise ValueError("Training row indices are required")
    train_indices = set(train_row_indices)
    values: dict[str, list[float]] = {key: [] for key in ("x", "y", "t", "h")}
    with Path(path).open("r", encoding="utf-8-sig", newline="") as handle:
        reader = csv.DictReader(handle)
        if not reader.fieldnames or not set(values).issubset(reader.fieldnames):
            raise ValueError("Expected columns x,y,t,h")
        for index, row in enumerate(reader):
            if index not in train_indices:
                continue
            for key in values:
                number = float(row[key])
                if not math.isfinite(number):
                    raise ValueError(f"Non-finite training value at row {index}")
                values[key].append(number)
    if any(not items for items in values.values()):
        raise ValueError("At least one requested training row index is absent")
    parameters = {}
    for key, items in values.items():
        minimum, maximum = min(items), max(items)
        if maximum <= minimum:
            raise ValueError(f"Cannot fit non-constant affine scaler for {key}")
        parameters[key] = {
            "minimum": minimum, "maximum": maximum,
            "targetMinimum": -1.0, "targetMaximum": 1.0,
            "fitRows": len(items),
        }
    return {
        "schemaVersion": 1,
        "fitScope": "training_partition_only",
        "transform": "per-column affine map to [-1,1]",
        "parameters": parameters,
        "scientificUnitsApplied": False,
        "note": "Numerical conditioning only; does not establish physical units or make coordinates suitable for PDE derivatives.",
    }


def write_json(value: dict[str, Any], output: str | Path) -> None:
    target = Path(output)
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(json.dumps(value, indent=2, ensure_ascii=False), encoding="utf-8")
