"""Generate read-only data-quality and spatial split reports from supplied CSV."""

from __future__ import annotations

import argparse
from pathlib import Path

from .data_pipeline import fit_affine_preprocessing, spatial_group_split, temporal_block_split, validate_observations, write_json


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--dataset", required=True, help="Path to groundwater_pinn_dataset.csv")
    parser.add_argument("--out", default="artifacts")
    args = parser.parse_args()
    report = validate_observations(args.dataset)
    split = spatial_group_split(args.dataset)
    time_split = temporal_block_split(args.dataset)
    preprocessing = {
        "spatialCoordinateHoldout": fit_affine_preprocessing(args.dataset, split["rowIndices"]["train"]),
        "chronologicalHoldout": fit_affine_preprocessing(args.dataset, time_split["rowIndices"]["train"]),
    }
    if split["groupOverlap"]:
        raise RuntimeError("Spatial groups overlap across partitions")
    output = Path(args.out)
    write_json(report, output / "data_quality_report.json")
    write_json(split, output / "spatial_split_manifest.json")
    write_json(time_split, output / "temporal_split_manifest.json")
    write_json(preprocessing, output / "preprocessing_parameters.json")
    print(f"Validated {report['validRowCount']} rows; {report['duplicateTupleGroupCount']} duplicate groups need review.")
    print("No rows were removed or aggregated.")
    print(f"Wrote {output / 'data_quality_report.json'}")
    print(f"Wrote {output / 'spatial_split_manifest.json'}")
    print(f"Wrote {output / 'temporal_split_manifest.json'}")
    print(f"Wrote {output / 'preprocessing_parameters.json'}")


if __name__ == "__main__":
    main()
