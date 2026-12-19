# HydroPINN AI API

Base URL defaults to http://127.0.0.1:8080. JSON is UTF-8. Error shape: {"error":{"code":"...","message":"...","requestId":"..."}}.

## GET /api/v1/health/live

Returns process liveness.

## GET /api/v1/health/ready

Returns station/RAG/LLM readiness and pinnInference:false while no validated model is registered.

## POST /api/v1/stations/decision-support:lookup

Exact name request: {"lookup":{"stationName":"Alwarpet"}}. Coordinate candidate request: {"lookup":{"latitude":13.025,"longitude":80.258333}}. Coordinate lookup requires HYDROPINN_COORDINATE_CRS=EPSG:4326 and uses haversine distance with a spherical Earth approximation. A non-exact coordinate first returns status confirmation_required and candidate only; repeat the request with confirmNearest:true to retrieve the recommendation. No distance acceptance radius is assumed; the user must inspect the returned distance. The candidate is not an administrative or hydraulic influence zone.

Success contains station, match, matrix risk/recommendation, supporting evidence, deterministic explanation and dataset SHA-256. Errors: 400 invalid input, 404 station not found, 503 matrix unavailable/invalid. Set HYDROPINN_STATION_MATRIX to the CSV path.

## POST /api/v1/assistant/ask

Request: {"question":"What does the Chennai aquifer report cover?","topK":4}. Returns retrieval_only with attributed source summaries if no API key is configured, answered with sourced text when configured, or insufficient_evidence when retrieval has no match. The corpus is narrow and summary-based.

## POST /api/v1/pinn/predict

Returns 503 MODEL_NOT_REGISTERED until a versioned scientifically validated model and runtime adapter are provided. No predictions are fabricated.

## CORS and deployment

CORS is configurable with HYDROPINN_CORS_ORIGIN; default * is intended only for local preview. Restrict it before deployment. The server binds to loopback. It has no authentication/TLS and must not be exposed publicly without deployment hardening.
