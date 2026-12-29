# HydroPINN AI API

Implemented by the ASP.NET Core minimal API in `backend/src/HydroPinn.Api` (.NET 10). Base URL defaults to http://127.0.0.1:8080 (override with `HYDROPINN_HOST` / `HYDROPINN_PORT`). JSON is UTF-8. Error shape: `{"error":{"code":"...","message":"...","requestId":"..."}}` where `requestId` is 16 lowercase hex characters. Request bodies must be JSON objects between 1 and 64,000 bytes (`INVALID_BODY_SIZE`, `INVALID_JSON`, `INVALID_REQUEST`).

## GET /api/v1/health/live

Returns process liveness: `{"status":"live"}`.

## GET /api/v1/health/ready

Returns `{"status":"ready","stationLookup":bool,"rag":bool,"llm":bool,"pinnInference":false,"pinnSyntheticDemo":false}`. `pinnInference` stays `false` while no validated model is registered. `pinnSyntheticDemo` stays `false` because the .NET backend does not host the PyTorch synthetic demo.

## POST /api/v1/stations/decision-support:lookup

Exact name request: `{"lookup":{"stationName":"Alwarpet"}}`. Coordinate candidate request: `{"lookup":{"latitude":13.025,"longitude":80.258333}}`. Coordinate lookup requires `HYDROPINN_COORDINATE_CRS=EPSG:4326` and uses haversine distance with a spherical Earth approximation. A non-exact coordinate first returns status `confirmation_required` and `candidate` only; repeat the request with `confirmNearest:true` to retrieve the recommendation. No distance acceptance radius is assumed; the user must inspect the returned distance. The candidate is not an administrative or hydraulic influence zone.

Success contains `station`, `match`, `decision` (matrix risk/recommendation), `evidence`, deterministic `explanation` and SHA-256 `provenance`. Errors: 400 `INVALID_REQUEST`, 404 `STATION_NOT_FOUND`, 503 `DATASET_UNAVAILABLE` (matrix unavailable/invalid). Set `HYDROPINN_STATION_MATRIX` to the CSV path.

## POST /api/v1/assistant/ask

Request: `{"question":"What does the Chennai aquifer report cover?","topK":4}`. `question` must contain 1–2000 characters; `topK` defaults to 4 and is clamped to 1–8 by retrieval. Returns `insufficient_evidence` when retrieval has no match. Without a configured provider key it returns `status:"extractive"` with an attributed extract (or `insufficient_evidence` if no sentence matches). With a configured provider it returns `status:"answered"` with sourced text, or `502 LLM_PROVIDER_UNAVAILABLE` on provider failure. Provider precedence: `GEMINI_API_KEY` → `HYDROPINN_FREE_LLM=pollinations` → `XAI_API_KEY` → `HYDROPINN_LOCAL_LLM_URL` → `OPENAI_API_KEY` (disabled when no key is set). The corpus is narrow and summary-based.

## POST /api/v1/pinn/predict

Returns `503 MODEL_NOT_REGISTERED` until a versioned scientifically validated model and runtime adapter are provided. No predictions are fabricated.

## POST /api/v1/pinn/demo:predict

Returns `503 DEMO_UNAVAILABLE` explaining that the synthetic demo checkpoint/runtime is not configured or not served by the .NET backend. No predictions are fabricated.

## CORS and deployment

CORS is configurable with `HYDROPINN_CORS_ORIGIN`; default `*` is intended only for local preview. Preflight `OPTIONS` requests return `204` with `Access-Control-Allow-Origin`, `Access-Control-Allow-Headers: Content-Type`, and `Access-Control-Allow-Methods: GET, POST, OPTIONS`. Restrict the origin before deployment. The server binds to loopback by default. It has no authentication/TLS and must not be exposed publicly without deployment hardening.
