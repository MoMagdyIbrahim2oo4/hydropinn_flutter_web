"""Audit supplied Siwa profiles and evaluate static depth baselines.

Depth below surface is not hydraulic head. No monthly targets are inferred.
Reads the original zip without extracting or modifying it.
"""
import argparse
import csv
import hashlib
import io
import json
import math
import statistics
import zipfile
from pathlib import Path


def distance(a, b):
    lat1, lon1, lat2, lon2 = map(math.radians, (*a, *b))
    h = math.sin((lat2-lat1)/2)**2 + math.cos(lat1)*math.cos(lat2)*math.sin((lon2-lon1)/2)**2
    return 2 * math.asin(min(1, math.sqrt(h)))


def read_csv(archive, suffix):
    matches = [name for name in archive.namelist() if name.endswith(suffix)]
    if len(matches) != 1:
        raise ValueError(f"Expected exactly one {suffix}")
    return list(csv.DictReader(io.StringIO(archive.read(matches[0]).decode("utf-8-sig"))))


def evaluate(path):
    path = Path(path)
    with zipfile.ZipFile(path) as archive:
        profiles = read_csv(archive, "/profiles_site.csv")
        monthly = read_csv(archive, "/dataset.csv")
    ids = [row["profile"] for row in profiles]
    if len(ids) != len(set(ids)) or len(ids) < 3:
        raise ValueError("Unique profile IDs and at least three profiles required")
    points = [(float(r["latitude"]), float(r["longitude"])) for r in profiles]
    depths = [float(r["water_table_cm"]) for r in profiles]
    if not all(math.isfinite(v) for p in points for v in p) or not all(math.isfinite(v) and v >= 0 for v in depths):
        raise ValueError("Invalid profile coordinates or depths")
    if any(abs(a) > 90 or abs(b) > 180 for a, b in points):
        raise ValueError("Coordinates out of range")
    if len(set(points)) != len(points):
        raise ValueError("Repeated coordinates require grouped evaluation")
    predictions = {"training_mean": [], "nearest_profile": []}
    for i, point in enumerate(points):
        others = [j for j in range(len(points)) if j != i]
        predictions["training_mean"].append(statistics.mean(depths[j] for j in others))
        nearest = min(others, key=lambda j: distance(point, points[j]))
        predictions["nearest_profile"].append(depths[nearest])
    metrics = {}
    for name, values in predictions.items():
        errors = [p-y for p, y in zip(values, depths)]
        metrics[name] = {"mae_cm": statistics.mean(abs(e) for e in errors),
                         "rmse_cm": math.sqrt(statistics.mean(e*e for e in errors))}
    return {"status": "exploratory_static_depth_baselines_not_pinn",
            "archiveSha256": hashlib.sha256(path.read_bytes()).hexdigest(),
            "profileCount": len(profiles), "depthRangeCm": [min(depths), max(depths)],
            "monthlyRows": len(monthly),
            "monthlyHeadNonempty": sum(bool(r.get("h_m", "").strip()) for r in monthly),
            "evaluation": "leave_one_profile_out; spatial dependence may make scores optimistic",
            "metrics": metrics, "limitations": [
                "Profiles represent one sampling campaign, November 2025, per bundled README.",
                "Depth to water table is not hydraulic head relative to a common datum.",
                "No temporal forecasting or groundwater-flow validation is established."]}


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("archive")
    parser.add_argument("--output")
    args = parser.parse_args()
    report = json.dumps(evaluate(args.archive), indent=2)
    if args.output:
        Path(args.output).write_text(report + "\n", encoding="utf-8")
    print(report)
