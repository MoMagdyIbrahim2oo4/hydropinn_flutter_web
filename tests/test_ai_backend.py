from __future__ import annotations

import csv
import json
import tempfile
import threading
import unittest
import urllib.error
import urllib.request
from pathlib import Path
from http.server import ThreadingHTTPServer

from ai_backend.data_pipeline import fit_affine_preprocessing, spatial_group_split, temporal_block_split, validate_observations
from ai_backend.llm_provider import LLMUnavailable, OpenAIResponsesProvider
from ai_backend.pinn_service import (
    AffineScaler, StandardScaler, InferenceUnavailable, PinnInferenceService,
    first_derivative_to_physical, second_derivative_to_physical,
)
from ai_backend.rag_service import KnowledgeBase
from ai_backend.server import make_handler
from ai_backend.station_service import InvalidLookup, StationNotFound, StationService
from ai.pinn.src.baseline_experiments import evaluate_knn
from ai.pinn.src.physics_config import PhysicsConfigError, validate_confined_flow_config

ROOT = Path(__file__).resolve().parents[1]


def fixture_matrix(directory: str) -> Path:
    path = Path(directory) / "stations.csv"
    fields = [
        "Station_name", "Latitude", "Longitude", "Risk_Level", "Risk_Score",
        "Urban_Influence", "Pumping_Stress", "Recommended_Pumping_Reduction",
        "Recommended_Interventions", "Annual_Rainfall", "Land_Use_Intensity",
        "Population_Density", "Distance_to_Urban_Centers", "Alpha_Trend",
        "CV_Variability", "Water_Level_Mean",
    ]
    base = {
        "Risk_Level": "Moderate", "Risk_Score": 0.458, "Urban_Influence": 0.02,
        "Pumping_Stress": 1, "Recommended_Pumping_Reduction": "30% reduction",
        "Recommended_Interventions": "Urban demand management; Seasonal management",
        "Annual_Rainfall": 826.57, "Land_Use_Intensity": 0.403,
        "Population_Density": 499.5, "Distance_to_Urban_Centers": 39.1,
        "Alpha_Trend": -0.1969, "CV_Variability": 0.323, "Water_Level_Mean": 4.65,
    }
    rows = [
        dict(base, Station_name="Alwarpet", Latitude=13.025, Longitude=80.258333),
        dict(base, Station_name="Station B", Latitude=13.1, Longitude=80.3),
    ]
    with path.open("w", encoding="utf-8", newline="") as handle:
        writer = csv.DictWriter(handle, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)
    return path


class StationServiceTests(unittest.TestCase):
    def test_exact_lookup_is_traceable(self):
        with tempfile.TemporaryDirectory() as temp:
            service = StationService(fixture_matrix(temp), "EPSG:4326")
            result = service.by_name(" alwarpet ")
        self.assertEqual(result["decision"]["riskScore"], 0.458)
        self.assertEqual(result["decision"]["recommendedPumpingReduction"], "30% reduction")
        self.assertEqual(result["match"]["method"], "exact_name")
        self.assertTrue(result["explanation"]["notIndependentlyValidated"])
        self.assertEqual(len(result["provenance"]["datasetVersion"]), 64)

    def test_coordinate_lookup_and_abstention(self):
        with tempfile.TemporaryDirectory() as temp:
            service = StationService(fixture_matrix(temp), "EPSG:4326")
            found = service.by_coordinates(13.025, 80.258333)
            self.assertEqual(found["station"]["id"], "Alwarpet")
            self.assertEqual(found["match"]["distanceMeters"], 0)
            candidate = service.by_coordinates(13.02501, 80.258333)
            self.assertEqual(candidate["status"], "confirmation_required")
            self.assertNotIn("decision", candidate)
            confirmed = service.by_coordinates(13.02501, 80.258333, confirm_nearest=True)
            self.assertIn("decision", confirmed)
            self.assertTrue(confirmed["match"]["requiresConfirmation"])
            distant_candidate = service.by_coordinates(0, 0)
            self.assertEqual(distant_candidate["status"], "confirmation_required")
            self.assertGreater(distant_candidate["candidate"]["distanceMeters"], 100_000)

    def test_unknown_and_invalid_crs_rejected(self):
        with tempfile.TemporaryDirectory() as temp:
            path = fixture_matrix(temp)
            service = StationService(path, "EPSG:4326")
            with self.assertRaises(StationNotFound):
                service.by_name("unknown")
            with self.assertRaises(InvalidLookup):
                service.by_coordinates(float("nan"), 80)
            with self.assertRaises(Exception):
                StationService(path, "")


class DataPipelineTests(unittest.TestCase):
    def test_duplicate_audit_keeps_rows_and_reports_conflicts(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "data.csv"
            path.write_text("x,y,t,h\n1,2,3,4\n1,2,3,6\n2,3,4,5\n", encoding="utf-8")
            report = validate_observations(path)
            self.assertEqual(report["validRowCount"], 3)
            self.assertEqual(report["duplicateTupleGroupCount"], 1)
            self.assertEqual(report["duplicateGroups"][0]["headRange"], 2)
            self.assertFalse(report["cleanDatasetCreated"])

    def test_spatial_split_is_reproducible_and_grouped(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "data.csv"
            path.write_text("x,y,t,h\n1,2,3,4\n1,2,4,5\n2,3,3,4\n3,4,3,5\n4,5,3,6\n", encoding="utf-8")
            first = spatial_group_split(path, seed=5)
            second = spatial_group_split(path, seed=5)
            self.assertEqual(first, second)
            self.assertFalse(first["groupOverlap"])
            self.assertEqual(sum(first["rowCounts"].values()), 5)

    def test_preprocessing_ranges_fit_training_rows_only(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "data.csv"
            path.write_text("x,y,t,h\n1,2,3,4\n2,3,4,5\n100,200,300,400\n", encoding="utf-8")
            fitted = fit_affine_preprocessing(path, [0, 1])
            self.assertEqual(fitted["parameters"]["x"]["maximum"], 2)
            self.assertEqual(fitted["parameters"]["h"]["maximum"], 5)
            self.assertFalse(fitted["scientificUnitsApplied"])

    def test_temporal_split_keeps_whole_time_values_together(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "data.csv"
            path.write_text(
                "x,y,t,h\n1,2,1,4\n2,3,1,5\n1,2,2,5\n2,3,3,6\n1,2,4,7\n2,3,5,8\n",
                encoding="utf-8",
            )
            split = temporal_block_split(path, train=0.6, validation=0.2)
            sets = {name: set(split["rowIndices"][name]) for name in ("train", "validation", "test")}
            self.assertFalse(sets["train"] & sets["validation"])
            self.assertFalse(sets["train"] & sets["test"])
            self.assertEqual(sum(split["rowCounts"].values()), 6)

    def test_nearest_neighbor_baseline_metrics_are_finite(self):
        import numpy as np
        features = np.asarray([[0, 0, 0], [1, 0, 0], [0, 1, 0], [1, 1, 0], [0.5, 0.5, 0]], dtype=float)
        targets = np.asarray([0, 1, 1, 2, 1], dtype=float)
        report = evaluate_knn(features, targets, [0, 1, 2], [3, 4], neighbor_counts=(1, 2))
        self.assertEqual(report["trainRows"], 3)
        self.assertEqual(report["testRows"], 2)
        self.assertTrue(all(np.isfinite(row["mae_source_h_unit_unknown"]) for row in report["metrics"].values()))


class PhysicsConfigTests(unittest.TestCase):
    def test_missing_physics_is_rejected_without_defaults(self):
        with self.assertRaises(PhysicsConfigError):
            validate_confined_flow_config({})

    def test_config_validator_checks_units_and_conditions(self):
        config = {
            "equationId": "confined_saturated_2d_conservative",
            "coordinateUnits": "m", "lengthUnit": "m", "timeUnits": "day",
            "headUnits": "m", "headDatum": "synthetic fixture datum",
            "parameterSource": "synthetic unit-test fixture",
            "domain": {"geometry": "polygon", "vertices": [[0, 0], [1, 0], [0, 1]]},
            "conductivityTensor": {"values": [[1, 0], [0, 1]], "units": "m/day", "source": "synthetic fixture"},
            "specificStorage": {"value": 1, "units": "1/m"},
            "initialCondition": {"kind": "synthetic fixture"},
            "initialConditionSource": "synthetic fixture",
            "boundaryConditions": [{"kind": "synthetic fixture"}],
            "boundaryConditionSource": "synthetic fixture",
            "sourceTerm": {"kind": "synthetic fixture", "units": "1/day"},
            "sourceTermSource": "synthetic fixture",
        }
        self.assertTrue(validate_confined_flow_config(config)["valid"])
        config["coordinateUnits"] = "degrees"
        with self.assertRaises(PhysicsConfigError):
            validate_confined_flow_config(config)


class RetrievalAndPinnTests(unittest.TestCase):
    def test_retrieval_returns_attributed_official_source(self):
        kb = KnowledgeBase(ROOT / "knowledge" / "cgwb_groundwater.jsonl")
        results = kb.retrieve("Chennai aquifer management", 2)
        self.assertEqual(results[0]["id"], "CGWB-CHENNAI-2017")
        self.assertTrue(results[0]["source_url"].startswith("https://"))
        arabic_results = kb.retrieve("إدارة الخزانات الجوفية تشيناي", 2)
        self.assertEqual(arabic_results[0]["id"], "CGWB-CHENNAI-2017")

    def test_small_retrieval_eval_set_and_abstention(self):
        kb = KnowledgeBase(ROOT / "knowledge" / "cgwb_groundwater.jsonl")
        cases = [
            ("Chennai aquifer management", "CGWB-CHENNAI-2017"),
            ("annual extractable groundwater resources India", "CGWB-GWR-2024"),
            ("piezometer datum tapped zone coordinates", "CGWB-PIEZOMETER-GUIDELINES"),
            ("high frequency groundwater data validation integration", "CGWB-HIGH-FREQUENCY-GUIDANCE"),
        ]
        hits = sum(bool((docs := kb.retrieve(query, 1)) and docs[0]["id"] == expected) for query, expected in cases)
        self.assertEqual(hits, len(cases))
        self.assertEqual(kb.retrieve("moon phases and lunar craters", 4), [])

    def test_pinn_derivative_scaling_and_fail_closed_inference(self):
        input_scaler = AffineScaler(0, 10, -1, 1)
        output_scaler = AffineScaler(0, 100, -1, 1)
        self.assertAlmostEqual(input_scaler.derivative_to_physical(3), 0.6)
        self.assertAlmostEqual(first_derivative_to_physical(3, input_scaler, output_scaler), 30)
        self.assertAlmostEqual(second_derivative_to_physical(3, input_scaler, output_scaler), 6)
        standardized_head = StandardScaler(mean=5, standard_deviation=2)
        self.assertAlmostEqual(first_derivative_to_physical(3, input_scaler, standardized_head), 1.2)
        self.assertAlmostEqual(second_derivative_to_physical(3, input_scaler, standardized_head), 0.24)
        with self.assertRaises(InferenceUnavailable):
            PinnInferenceService().predict({"x": 1})

    def test_llm_without_secret_is_disabled(self):
        provider = OpenAIResponsesProvider(api_key="")
        self.assertFalse(provider.enabled)
        with self.assertRaises(LLMUnavailable):
            provider.answer("Question", [{"id": "source"}])


class ApiIntegrationTests(unittest.TestCase):
    def test_station_rag_and_gated_pinn_endpoints(self):
        with tempfile.TemporaryDirectory() as temp:
            station = StationService(fixture_matrix(temp), "EPSG:4326")
            corpus = KnowledgeBase(ROOT / "knowledge" / "cgwb_groundwater.jsonl")
            llm = OpenAIResponsesProvider(api_key="")
            server = ThreadingHTTPServer(("127.0.0.1", 0), make_handler(station, corpus, PinnInferenceService(), llm))
            thread = threading.Thread(target=server.serve_forever, daemon=True)
            thread.start()
            base = "http://127.0.0.1:" + str(server.server_port)
            try:
                body = json.dumps({"lookup": {"stationName": "Alwarpet"}}).encode()
                req = urllib.request.Request(base + "/api/v1/stations/decision-support:lookup", data=body,
                                             headers={"Content-Type": "application/json"}, method="POST")
                with urllib.request.urlopen(req) as response:
                    result = json.loads(response.read())
                self.assertEqual(result["station"]["id"], "Alwarpet")

                body = json.dumps({"question": "Chennai aquifer management"}).encode()
                req = urllib.request.Request(base + "/api/v1/assistant/ask", data=body,
                                             headers={"Content-Type": "application/json"}, method="POST")
                with urllib.request.urlopen(req) as response:
                    result = json.loads(response.read())
                self.assertEqual(result["status"], "extractive")
                self.assertTrue(result["answer"])
                self.assertTrue(result["sources"])

                body = b'{"x":1}'
                req = urllib.request.Request(base + "/api/v1/pinn/predict", data=body,
                                             headers={"Content-Type": "application/json"}, method="POST")
                try:
                    urllib.request.urlopen(req)
                    self.fail("PINN inference should remain gated")
                except urllib.error.HTTPError as error:
                    self.assertEqual(error.code, 503)
                    self.assertEqual(json.loads(error.read())["error"]["code"], "MODEL_NOT_REGISTERED")
                    error.close()
            finally:
                server.shutdown()
                server.server_close()


if __name__ == "__main__":
    unittest.main()
