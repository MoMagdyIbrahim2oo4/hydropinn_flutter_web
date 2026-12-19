"""Traceable station lookup over the supplied decision-support matrix."""

from __future__ import annotations

import csv
import hashlib
import math
from pathlib import Path
from typing import Any


class StationDataError(RuntimeError):
    pass


class StationNotFound(LookupError):
    pass


class InvalidLookup(ValueError):
    pass


def _number(row: dict[str, str], key: str) -> float:
    value = float(row[key])
    if not math.isfinite(value):
        raise StationDataError(f"Non-finite value in field {key}")
    return value


class StationService:
    REQUIRED = {
        "Station_name", "Latitude", "Longitude", "Risk_Level", "Risk_Score",
        "Urban_Influence", "Pumping_Stress", "Recommended_Pumping_Reduction",
        "Recommended_Interventions", "Annual_Rainfall", "Land_Use_Intensity",
        "Population_Density", "Distance_to_Urban_Centers", "Alpha_Trend",
        "CV_Variability", "Water_Level_Mean",
    }

    def __init__(self, csv_path: str | Path, coordinate_crs: str):
        if coordinate_crs != "EPSG:4326":
            raise StationDataError("Only explicitly configured EPSG:4326 coordinates are supported")
        self.path = Path(csv_path)
        try:
            raw = self.path.read_bytes()
            rows = list(csv.DictReader(raw.decode("utf-8-sig").splitlines()))
        except (OSError, UnicodeError, csv.Error) as exc:
            raise StationDataError(f"Cannot load station matrix: {exc}") from exc
        if not rows or not self.REQUIRED.issubset(rows[0]):
            raise StationDataError("Station matrix is empty or missing required columns")
        names: set[str] = set()
        for row in rows:
            name = row["Station_name"].strip()
            if not name or name.casefold() in names:
                raise StationDataError("Station names must be present and unique")
            names.add(name.casefold())
            lat, lon = _number(row, "Latitude"), _number(row, "Longitude")
            if not -90 <= lat <= 90 or not -180 <= lon <= 180:
                raise StationDataError(f"Invalid EPSG:4326 coordinates for {name}")
            for key in self.REQUIRED - {"Station_name", "Risk_Level", "Recommended_Pumping_Reduction", "Recommended_Interventions"}:
                _number(row, key)
        self.rows = rows
        self.version = hashlib.sha256(raw).hexdigest()

    @staticmethod
    def _response(row: dict[str, str], version: str, method: str, distance_m: float | None) -> dict[str, Any]:
        evidence_keys = (
            "Urban_Influence", "Annual_Rainfall", "Land_Use_Intensity",
            "Population_Density", "Distance_to_Urban_Centers", "Alpha_Trend",
            "CV_Variability", "Water_Level_Mean",
        )
        evidence = {key: float(row[key]) for key in evidence_keys}
        decision = {
            "riskLevel": row["Risk_Level"],
            "riskScore": float(row["Risk_Score"]),
            "pumpingStress": float(row["Pumping_Stress"]),
            "recommendedPumpingReduction": row["Recommended_Pumping_Reduction"],
            "recommendedInterventions": [part.strip() for part in row["Recommended_Interventions"].split(";")],
        }
        explanation = (
            f"The source matrix assigns {decision['riskLevel']} risk (score {decision['riskScore']:.3f}) "
            f"and lists {decision['recommendedPumpingReduction']} with the recorded interventions. "
            "This is reference guidance copied from the source matrix, not a new model prediction."
        )
        return {
            "status": "matched",
            "station": {"id": row["Station_name"], "latitude": float(row["Latitude"]), "longitude": float(row["Longitude"])},
            "match": {"method": method, "distanceMeters": distance_m, "requiresConfirmation": method == "nearest_coordinate"},
            "decision": decision,
            "evidence": evidence,
            "explanation": {"text": explanation, "basis": "source_matrix_fields", "notIndependentlyValidated": True},
            "provenance": {"datasetId": "standard_pinn_decision_support_matrix", "datasetVersion": version, "sourceRow": row["Station_name"]},
        }

    def by_name(self, name: str) -> dict[str, Any]:
        if not isinstance(name, str) or not name.strip():
            raise InvalidLookup("stationName must be a non-empty string")
        matches = [r for r in self.rows if r["Station_name"].strip().casefold() == name.strip().casefold()]
        if not matches:
            raise StationNotFound(name)
        return self._response(matches[0], self.version, "exact_name", None)

    def by_coordinates(self, latitude: float, longitude: float, confirm_nearest: bool = False, tie_tolerance_m: float = 0.01) -> dict[str, Any]:
        if not math.isfinite(latitude) or not math.isfinite(longitude) or not -90 <= latitude <= 90 or not -180 <= longitude <= 180:
            raise InvalidLookup("latitude/longitude must be finite EPSG:4326 coordinates")
        def distance(row: dict[str, str]) -> float:
            lat2, lon2 = math.radians(float(row["Latitude"])), math.radians(float(row["Longitude"]))
            lat1, lon1 = math.radians(latitude), math.radians(longitude)
            dlat, dlon = lat2 - lat1, lon2 - lon1
            a = math.sin(dlat / 2) ** 2 + math.cos(lat1) * math.cos(lat2) * math.sin(dlon / 2) ** 2
            return 6371008.8 * 2 * math.asin(min(1.0, math.sqrt(a)))
        ranked = sorted(((distance(row), row) for row in self.rows), key=lambda item: item[0])
        if len(ranked) > 1 and abs(ranked[1][0] - ranked[0][0]) <= tie_tolerance_m:
            raise InvalidLookup("Coordinate lookup is ambiguous; use exact stationName")
        raw_distance = ranked[0][0]
        distance = round(raw_distance, 1)
        if raw_distance > 0 and distance == 0:
            distance = 0.1
        if raw_distance > 0 and not confirm_nearest:
            return {
                "status": "confirmation_required",
                "candidate": {
                    "station": {"id": ranked[0][1]["Station_name"], "latitude": float(ranked[0][1]["Latitude"]), "longitude": float(ranked[0][1]["Longitude"])},
                    "distanceMeters": distance,
                    "method": "nearest_coordinate",
                },
                "provenance": {"datasetId": "standard_pinn_decision_support_matrix", "datasetVersion": self.version},
            }
        return self._response(ranked[0][1], self.version,
                              "exact_coordinates" if raw_distance == 0 else "nearest_coordinate", distance)

    def lookup(self, body: dict[str, Any]) -> dict[str, Any]:
        lookup = body.get("lookup") if isinstance(body, dict) else None
        if not isinstance(lookup, dict):
            raise InvalidLookup("lookup object is required")
        if "stationName" in lookup:
            return self.by_name(lookup["stationName"])
        if "latitude" in lookup and "longitude" in lookup:
            confirm = body.get("confirmNearest", False)
            if not isinstance(confirm, bool):
                raise InvalidLookup("confirmNearest must be a boolean")
            return self.by_coordinates(float(lookup["latitude"]), float(lookup["longitude"]), confirm)
        raise InvalidLookup("Provide stationName or latitude and longitude")
