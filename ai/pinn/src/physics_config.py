"""Fail-closed validator for an explicitly documented confined-flow setup.

This validates completeness and basic tensor properties only. It does not select
an equation for a site or establish whether this equation fits the aquifer.
"""

from __future__ import annotations

import math
from typing import Any


class PhysicsConfigError(ValueError):
    pass


REQUIRED_TEXT = (
    "equationId", "coordinateUnits", "timeUnits", "headUnits", "headDatum",
    "parameterSource", "initialConditionSource", "boundaryConditionSource",
    "sourceTermSource",
)


def validate_confined_flow_config(config: dict[str, Any]) -> dict[str, Any]:
    if not isinstance(config, dict):
        raise PhysicsConfigError("Configuration must be a JSON object")
    missing = [key for key in REQUIRED_TEXT if not isinstance(config.get(key), str) or not config[key].strip()]
    if missing:
        raise PhysicsConfigError("Missing documented metadata: " + ", ".join(missing))
    if config["equationId"] != "confined_saturated_2d_conservative":
        raise PhysicsConfigError("This validator only supports the explicitly named confined-flow equation")
    length_unit, time_unit = config.get("lengthUnit"), config.get("timeUnits")
    if length_unit not in {"m", "ft"} or time_unit not in {"s", "day"}:
        raise PhysicsConfigError("Use an explicitly supported coherent length/time unit system")
    if config.get("coordinateUnits") != length_unit or config.get("headUnits") != length_unit:
        raise PhysicsConfigError("Coordinates and head must use the configured length unit")
    domain = config.get("domain")
    if not isinstance(domain, dict) or domain.get("geometry") != "polygon" or not isinstance(domain.get("vertices"), list) or len(domain["vertices"]) < 3:
        raise PhysicsConfigError("A documented polygon domain with at least three vertices is required")
    for vertex in domain["vertices"]:
        if not isinstance(vertex, list) or len(vertex) != 2 or not all(isinstance(x, (int, float)) and math.isfinite(x) for x in vertex):
            raise PhysicsConfigError("Domain vertices must be finite numeric [x,y] pairs")
    storage = config.get("specificStorage")
    if not isinstance(storage, dict) or not isinstance(storage.get("value"), (int, float)) or not math.isfinite(storage["value"]) or storage["value"] <= 0:
        raise PhysicsConfigError("A positive, documented specific storage value is required")
    conductivity = config.get("conductivityTensor")
    if not isinstance(conductivity, dict):
        raise PhysicsConfigError("A conductivity tensor and provenance are required")
    tensor = conductivity.get("values")
    if not isinstance(tensor, list) or len(tensor) != 2 or any(not isinstance(row, list) or len(row) != 2 for row in tensor):
        raise PhysicsConfigError("Conductivity tensor must be a 2x2 matrix")
    try:
        kxx, kxy = map(float, tensor[0])
        kyx, kyy = map(float, tensor[1])
    except (TypeError, ValueError) as exc:
        raise PhysicsConfigError("Conductivity tensor must contain numeric values") from exc
    if not all(math.isfinite(x) for x in (kxx, kxy, kyx, kyy)) or kxx <= 0 or kyy <= 0 or not math.isclose(kxy, kyx, rel_tol=1e-8, abs_tol=1e-12) or kxx * kyy - kxy * kyx <= 0:
        raise PhysicsConfigError("Conductivity tensor must be finite, symmetric and positive definite")
    if not conductivity.get("source"):
        raise PhysicsConfigError("Conductivity source/reference is required")
    if conductivity.get("units") != length_unit + "/" + time_unit:
        raise PhysicsConfigError("Conductivity units must be length/time in the configured system")
    if storage.get("units") != "1/" + length_unit:
        raise PhysicsConfigError("Specific storage units must be inverse length")
    for key in ("initialCondition", "boundaryConditions", "sourceTerm"):
        value = config.get(key)
        if not value or (isinstance(value, dict) and value.get("status") in {"unknown", "not_supplied"}):
            raise PhysicsConfigError(key + " must be documented; do not assume a zero or default value")
    source_term = config["sourceTerm"]
    if not isinstance(source_term, dict) or source_term.get("units") != "1/" + time_unit:
        raise PhysicsConfigError("Distributed source/sink term units must be inverse time")
    return {
        "valid": True,
        "equationId": config["equationId"],
        "residualConvention": "Ss * dh/dt - div(K grad(h)) - q = 0; q positive into aquifer",
        "scope": "configuration completeness only; site suitability still requires domain expert approval",
    }
