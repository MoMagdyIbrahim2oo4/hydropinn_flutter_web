"""Dependency-free JSON HTTP API for HydroPINN support services."""

from __future__ import annotations

import json
import os
import secrets
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from typing import Any
from urllib.parse import urlparse

from .llm_provider import GeminiProvider, GrokResponsesProvider, LLMUnavailable, LocalLlamaProvider, OpenAIResponsesProvider, PollinationsClassicProvider
from .pinn_service import InferenceUnavailable, PinnInferenceService
from .pinn_demo import DemoUnavailable, PinnDemo
from .extractive_assistant import extract_answer
from .rag_service import KnowledgeBase
from .station_service import InvalidLookup, StationDataError, StationNotFound, StationService

ROOT = Path(__file__).resolve().parents[1]


def services() -> tuple[StationService | None, KnowledgeBase, PinnInferenceService, OpenAIResponsesProvider]:
    station_path = os.getenv("HYDROPINN_STATION_MATRIX")
    station = None
    if station_path:
        station = StationService(station_path, os.getenv("HYDROPINN_COORDINATE_CRS", ""))
    corpus = KnowledgeBase([ROOT / "knowledge" / "cgwb_groundwater.jsonl",
                            ROOT / "knowledge" / "egypt_groundwater.jsonl"])
    if os.getenv("GEMINI_API_KEY"):
        llm = GeminiProvider()
    elif os.getenv("HYDROPINN_FREE_LLM") == "pollinations":
        llm = PollinationsClassicProvider()
    elif os.getenv("XAI_API_KEY"):
        llm = GrokResponsesProvider()
    elif os.getenv("HYDROPINN_LOCAL_LLM_URL"):
        llm = LocalLlamaProvider()
    else:
        llm = OpenAIResponsesProvider()
    return station, corpus, PinnInferenceService(), llm


def make_handler(station: StationService | None, corpus: KnowledgeBase, pinn: PinnInferenceService,
                 llm: OpenAIResponsesProvider) -> type[BaseHTTPRequestHandler]:
    demo = PinnDemo()
    class Handler(BaseHTTPRequestHandler):
        server_version = "HydroPINN-AI/0.1"

        def _json(self, status: int, value: dict[str, Any]) -> None:
            raw = json.dumps(value, ensure_ascii=False).encode("utf-8")
            self.send_response(status)
            self.send_header("Content-Type", "application/json; charset=utf-8")
            if status != 204:
                self.send_header("Content-Length", str(len(raw)))
            else:
                self.send_header("Content-Length", "0")
            self.send_header("Access-Control-Allow-Origin", os.getenv("HYDROPINN_CORS_ORIGIN", "*"))
            self.send_header("Access-Control-Allow-Headers", "Content-Type")
            self.send_header("Access-Control-Allow-Methods", "GET, POST, OPTIONS")
            self.end_headers()
            if status != 204:
                self.wfile.write(raw)

        def _error(self, status: int, code: str, message: str) -> None:
            self._json(status, {"error": {"code": code, "message": message, "requestId": secrets.token_hex(8)}})

        def do_OPTIONS(self) -> None:  # noqa: N802
            self._json(204, {})

        def do_GET(self) -> None:  # noqa: N802
            path = urlparse(self.path).path
            if path == "/api/v1/health/live":
                return self._json(200, {"status": "live"})
            if path == "/api/v1/health/ready":
                return self._json(200, {"status": "ready", "stationLookup": station is not None,
                                        "rag": bool(corpus.documents), "llm": llm.enabled, "pinnInference": False,
                                        "pinnSyntheticDemo": demo.model is not None})
            return self._error(404, "NOT_FOUND", "Endpoint not found")

        def do_POST(self) -> None:  # noqa: N802
            path = urlparse(self.path).path
            try:
                length = int(self.headers.get("Content-Length", "0"))
                if length <= 0 or length > 64_000:
                    return self._error(400, "INVALID_BODY_SIZE", "Request body must be between 1 and 64000 bytes")
                body = json.loads(self.rfile.read(length))
                if not isinstance(body, dict):
                    return self._error(400, "INVALID_REQUEST", "JSON object required")
            except (ValueError, json.JSONDecodeError):
                return self._error(400, "INVALID_JSON", "Request body must be a valid JSON object")

            if path == "/api/v1/stations/decision-support:lookup":
                if station is None:
                    return self._error(503, "DATASET_UNAVAILABLE", "Set HYDROPINN_STATION_MATRIX to enable station lookup")
                try:
                    return self._json(200, station.lookup(body))
                except StationNotFound:
                    return self._error(404, "STATION_NOT_FOUND", "No matching station was found")
                except (InvalidLookup, TypeError, ValueError):
                    return self._error(400, "INVALID_REQUEST", "Provide a valid station name or EPSG:4326 coordinates")
                except StationDataError:
                    return self._error(503, "DATASET_UNAVAILABLE", "Station matrix validation failed")

            if path == "/api/v1/pinn/demo:predict":
                try:
                    return self._json(200, demo.predict(body))
                except DemoUnavailable as exc:
                    return self._error(503, "DEMO_UNAVAILABLE", str(exc))
                except ValueError as exc:
                    return self._error(400, "INVALID_REQUEST", str(exc))

            if path == "/api/v1/pinn/predict":
                try:
                    return self._json(200, pinn.predict(body))
                except InferenceUnavailable as exc:
                    return self._error(503, exc.code, str(exc))

            if path == "/api/v1/assistant/ask":
                question = body.get("question")
                if not isinstance(question, str) or not question.strip() or len(question) > 2000:
                    return self._error(400, "INVALID_REQUEST", "question must contain 1 to 2000 characters")
                try:
                    top_k = int(body.get("topK", 4))
                except (TypeError, ValueError):
                    return self._error(400, "INVALID_REQUEST", "topK must be an integer")
                evidence = corpus.retrieve(question, top_k)
                if not evidence:
                    return self._json(200, {"status": "insufficient_evidence", "answer": None, "sources": []})
                if not llm.enabled:
                    answer = extract_answer(question, evidence)
                    return self._json(200, {"status": "extractive" if answer else "insufficient_evidence",
                                            "answer": answer, "sources": evidence})
                try:
                    answer = llm.answer(question, evidence)
                    return self._json(200, {"status": "answered", "answer": answer, "sources": evidence})
                except LLMUnavailable:
                    return self._error(502, "LLM_PROVIDER_UNAVAILABLE", "Grounded answer generation failed")
            return self._error(404, "NOT_FOUND", "Endpoint not found")

        def log_message(self, _format: str, *_args: Any) -> None:
            return

    return Handler


def main() -> None:
    station, corpus, pinn, llm = services()
    host, port = os.getenv("HYDROPINN_HOST", "127.0.0.1"), int(os.getenv("HYDROPINN_PORT", "8080"))
    server = ThreadingHTTPServer((host, port), make_handler(station, corpus, pinn, llm))
    print(f"HydroPINN API listening on http://{host}:{port}")
    server.serve_forever()


if __name__ == "__main__":
    main()
