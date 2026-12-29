"""Exploratory nearest-neighbour interpolation baselines for the supplied CSV.

These baselines are not PINNs and are not operational groundwater forecasts.
"""

from __future__ import annotations

import argparse
import csv
import json
import math
import random
from collections import defaultdict
from pathlib import Path
from typing import Any

import numpy as np


# The split helpers below mirror the .NET data tool (backend/src/HydroPinn.Core/Data)
# so this exploratory script has no dependency on the removed Python backend.
def write_json(value: dict[str, Any], output: str | Path) -> None:
    target = Path(output)
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(json.dumps(value, indent=2, ensure_ascii=False), encoding="utf-8")


def _read_numeric_rows(path: str | Path) -> list[tuple[float, float, float, float]]:
    rows: list[tuple[float, float, float, float]] = []
    with Path(path).open("r", encoding="utf-8-sig", newline="") as handle:
        reader = csv.DictReader(handle)
        if not reader.fieldnames or not {"x", "y", "t", "h"}.issubset(reader.fieldnames):
            raise ValueError("Expected columns x,y,t,h")
        for index, row in enumerate(reader):
            try:
                values = tuple(float(row[key]) for key in ("x", "y", "t", "h"))
            except (TypeError, ValueError, KeyError) as exc:
                raise ValueError(f"Invalid record at zero-based index {index}") from exc
            if not all(math.isfinite(value) for value in values):
                raise ValueError(f"Non-finite row at zero-based index {index}")
            rows.append(values)
    return rows


def spatial_group_split(path: str | Path, seed: int = 42, train: float = 0.7, validation: float = 0.15) -> dict[str, Any]:
    groups: dict[tuple[float, float], list[int]] = defaultdict(list)
    for index, (x, y, _t, _h) in enumerate(_read_numeric_rows(path)):
        groups[(x, y)].append(index)
    keys = sorted(groups)
    random.Random(seed).shuffle(keys)
    n_train = max(1, int(len(keys) * train))
    n_validation = max(1, int(len(keys) * validation))
    if n_train + n_validation >= len(keys):
        n_validation = max(1, len(keys) - n_train - 1)
    partitions = {
        "train": keys[:n_train],
        "validation": keys[n_train:n_train + n_validation],
        "test": keys[n_train + n_validation:],
    }
    by_name = {name: [i for key in part for i in groups[key]] for name, part in partitions.items()}
    group_names = {name: set(part) for name, part in partitions.items()}
    overlap = any(
        group_names[a] & group_names[b]
        for a, b in (("train", "validation"), ("train", "test"), ("validation", "test"))
    )
    return {
        "schemaVersion": 1,
        "seed": seed,
        "strategy": "spatial_group_holdout_by_exact_coordinate_pair",
        "claimSupported": "generalization_to_exact_coordinate_groups_held_out; nearby_spatial_leakage_not_excluded; not_future_time_forecasting",
        "groupCounts": {name: len(part) for name, part in partitions.items()},
        "rowCounts": {name: len(indices) for name, indices in by_name.items()},
        "rowIndices": by_name,
        "groupOverlap": overlap,
    }


def temporal_block_split(path: str | Path, train: float = 0.7, validation: float = 0.15) -> dict[str, Any]:
    rows = _read_numeric_rows(path)
    times = sorted({row[2] for row in rows})
    if len(times) < 3:
        raise ValueError("At least three distinct time values are needed")
    n_train = max(1, int(len(times) * train))
    n_validation = max(1, int(len(times) * validation))
    if n_train + n_validation >= len(times):
        n_validation = max(1, len(times) - n_train - 1)
    train_times = set(times[:n_train])
    validation_times = set(times[n_train:n_train + n_validation])
    test_times = set(times[n_train + n_validation:])
    partitions = {
        "train": [i for i, row in enumerate(rows) if row[2] in train_times],
        "validation": [i for i, row in enumerate(rows) if row[2] in validation_times],
        "test": [i for i, row in enumerate(rows) if row[2] in test_times],
    }
    return {
        "schemaVersion": 1,
        "strategy": "chronological_holdout_by_unique_time_value",
        "claimSupported": "future_time_at_observed_spatial_domain_only; not_unseen_station_generalization",
        "timeRanges": {
            "train": [min(train_times), max(train_times)],
            "validation": [min(validation_times), max(validation_times)],
            "test": [min(test_times), max(test_times)],
        },
        "distinctTimeCounts": {
            "train": len(train_times),
            "validation": len(validation_times),
            "test": len(test_times),
        },
        "rowCounts": {name: len(indices) for name, indices in partitions.items()},
        "rowIndices": partitions,
    }


def read_rows(path: str | Path) -> tuple[np.ndarray, np.ndarray]:
    features, targets = [], []
    with Path(path).open("r", encoding="utf-8-sig", newline="") as handle:
        reader = csv.DictReader(handle)
        if not reader.fieldnames or not {"x", "y", "t", "h"}.issubset(reader.fieldnames):
            raise ValueError("Expected columns x,y,t,h")
        for index, row in enumerate(reader):
            try:
                values = [float(row[key]) for key in ("x", "y", "t", "h")]
            except (TypeError, ValueError, KeyError) as exc:
                raise ValueError(f"Invalid record at row {index}") from exc
            if not all(np.isfinite(values)):
                raise ValueError(f"Non-finite record at row {index}")
            features.append(values[:3])
            targets.append(values[3])
    return np.asarray(features, dtype=float), np.asarray(targets, dtype=float)


def evaluate_knn(features: np.ndarray, targets: np.ndarray, train_indices: list[int],
                 test_indices: list[int], neighbor_counts: tuple[int, ...] = (1, 5, 10)) -> dict[str, Any]:
    train_x = features[train_indices]
    train_y = targets[train_indices]
    test_x = features[test_indices]
    test_y = targets[test_indices]
    minimum = train_x.min(axis=0)
    span = train_x.max(axis=0) - minimum
    safe_span = np.where(span == 0, 1.0, span)
    normalized_train = (train_x - minimum) / safe_span
    normalized_test = (test_x - minimum) / safe_span
    squared = ((normalized_test[:, None, :] - normalized_train[None, :, :]) ** 2).sum(axis=2)
    distances = np.sqrt(squared)
    metrics: dict[str, Any] = {}
    for k in neighbor_counts:
        count = max(1, min(int(k), len(train_y)))
        nearest = np.argpartition(distances, count - 1, axis=1)[:, :count]
        d = np.take_along_axis(distances, nearest, axis=1)
        neighbor_values = train_y[nearest]
        exact = d <= 1e-12
        weights = 1.0 / np.maximum(d, 1e-12)
        weights = np.where(exact.any(axis=1, keepdims=True), exact.astype(float), weights)
        pred = (weights * neighbor_values).sum(axis=1) / weights.sum(axis=1)
        error = pred - test_y
        denominator = ((test_y - test_y.mean()) ** 2).sum()
        metrics[str(k)] = {
            "neighbors": count,
            "mae_source_h_unit_unknown": float(np.abs(error).mean()),
            "rmse_source_h_unit_unknown": float(np.sqrt(np.mean(error**2))),
            "r2": None if denominator == 0 else float(1 - (error**2).sum() / denominator),
            "meanBias_source_h_unit_unknown": float(error.mean()),
        }
    return {
        "trainRows": len(train_indices),
        "testRows": len(test_indices),
        "featureScaling": {"fitOn": "training_rows_only", "features": ["x", "y", "t"], "method": "min_max_to_unit_range", "trainingMinimum": minimum.tolist(), "trainingSpan": span.tolist()},
        "target": "h (source unit and datum unknown)",
        "metrics": metrics,
    }


def run(dataset: str | Path) -> dict[str, Any]:
    features, targets = read_rows(dataset)
    spatial = spatial_group_split(dataset)
    temporal = temporal_block_split(dataset)
    results = {
        "schemaVersion": 1,
        "dataset": Path(dataset).name,
        "status": "exploratory_baseline_only_not_a_pinn",
        "unitAndDatumStatus": "unknown",
        "experimentConfig": {
            "algorithm": "inverse_distance_weighted_k_nearest_neighbor",
            "features": ["x", "y", "t"],
            "target": "h",
            "neighborCounts": [1, 5, 10],
            "featureScale": "min_max_fit_on_training_rows_only",
            "seed": 42,
            "metrics": ["MAE", "RMSE", "R2", "mean_bias"],
        },
        "spatialCoordinateHoldout": {
            "split": {key: value for key, value in spatial.items() if key != "rowIndices"},
            "nearestNeighborInverseDistance": evaluate_knn(features, targets, spatial["rowIndices"]["train"], spatial["rowIndices"]["test"]),
            "limitation": "exact coordinates are held out; nearby coordinates may cross partitions",
        },
        "chronologicalHoldout": {
            "split": {key: value for key, value in temporal.items() if key != "rowIndices"},
            "nearestNeighborInverseDistance": evaluate_knn(features, targets, temporal["rowIndices"]["train"], temporal["rowIndices"]["test"]),
            "limitation": "future time values are held out while spatial locations may recur; this does not establish operational forecast validity",
        },
    }
    return results


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--dataset", required=True)
    parser.add_argument("--out", default="artifacts/baseline_evaluation.json")
    args = parser.parse_args()
    report = run(args.dataset)
    write_json(report, args.out)
    print(f"Wrote exploratory baseline metrics to {args.out}")
    print(json.dumps({
        "spatial": report["spatialCoordinateHoldout"]["nearestNeighborInverseDistance"]["metrics"],
        "temporal": report["chronologicalHoldout"]["nearestNeighborInverseDistance"]["metrics"],
    }, indent=2))


if __name__ == "__main__":
    main()
