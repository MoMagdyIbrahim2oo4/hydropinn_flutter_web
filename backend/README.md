# HydroPINN .NET backend

ASP.NET Core minimal API on .NET 10. This replaces the former Python `ai_backend/` package while keeping the same JSON contract, error envelope, environment variables and retrieval/lookup behavior.

## Projects

| Project | Purpose |
|---|---|
| `src/HydroPinn.Api` | HTTP endpoints, CORS, body-size/JSON validation, error envelope |
| `src/HydroPinn.Core` | Station lookup, BM25 RAG, extractive assistant, LLM providers, PINN gates, data pipeline |
| `src/HydroPinn.DataTool` | CLI equivalent of the former `python -m ai_backend.analyze_data` |
| `tests/HydroPinn.Tests` | xUnit unit tests + `WebApplicationFactory` API integration tests |

## Commands

```powershell
dotnet build backend/HydroPinn.slnx
dotnet test backend/HydroPinn.slnx

$env:HYDROPINN_STATION_MATRIX = 'C:\path\to\standard_pinn_decision_support_matrix.csv'
$env:HYDROPINN_COORDINATE_CRS = 'EPSG:4326'
dotnet run --project backend/src/HydroPinn.Api

dotnet run --project backend/src/HydroPinn.DataTool -- --dataset C:\path\to\groundwater_pinn_dataset.csv --out artifacts
```

## Endpoints

- `GET /api/v1/health/live` → `{"status":"live"}`
- `GET /api/v1/health/ready` → `{"status":"ready","stationLookup":bool,"rag":bool,"llm":bool,"pinnInference":false,"pinnSyntheticDemo":false}`
- `POST /api/v1/stations/decision-support:lookup`
- `POST /api/v1/assistant/ask`
- `POST /api/v1/pinn/predict` → `503 MODEL_NOT_REGISTERED` (fail-closed; no validated artifact is registered)
- `POST /api/v1/pinn/demo:predict` → `503 DEMO_UNAVAILABLE` (the PyTorch synthetic demo runtime is not hosted by the .NET backend)
- Unknown routes → `404` with the standard error envelope

See `docs/API_DOCUMENTATION.md` for the full contract.

## Environment variables

| Variable | Default | Notes |
|---|---|---|
| `HYDROPINN_HOST` | `127.0.0.1` | Bind address |
| `HYDROPINN_PORT` | `8080` | Bind port (overridden by `ASPNETCORE_URLS` / `--urls`) |
| `HYDROPINN_CORS_ORIGIN` | `*` | Restrict before deployment |
| `HYDROPINN_STATION_MATRIX` | unset | Path to the decision-support CSV; lookup returns `503 DATASET_UNAVAILABLE` when unset |
| `HYDROPINN_COORDINATE_CRS` | unset | Must be `EPSG:4326` when using coordinate lookup |
| `HYDROPINN_KNOWLEDGE_DIR` | auto-discovered `knowledge/` | Directory with `*.jsonl` source summaries |
| `GEMINI_API_KEY` / `HYDROPINN_GEMINI_MODEL` | unset / `gemini-2.5-flash` | Highest-priority LLM provider |
| `HYDROPINN_FREE_LLM` | unset | Set to `pollinations` for the experimental free provider |
| `XAI_API_KEY` / `HYDROPINN_XAI_MODEL` | unset / `grok-4.7` | xAI Responses API |
| `HYDROPINN_LOCAL_LLM_URL` | unset | OpenAI-compatible local endpoint (e.g. `http://127.0.0.1:11434`) |
| `OPENAI_API_KEY` / `HYDROPINN_LLM_MODEL` | unset / `gpt-6-astra` | Lowest-priority LLM provider; disabled without a key |
| `HYDROPINN_PINN_DEMO_CHECKPOINT` | unset | Only recorded for readiness/diagnostics; the synthetic demo stays unavailable in .NET |

Provider precedence matches the original backend: Gemini → explicit Pollinations opt-in → xAI → local LLM → OpenAI (disabled without a key). Keys stay in the backend process; Flutter never receives them.

## Notes on the port

- The station matrix is read-only and versioned with SHA-256. Coordinate lookups use the same haversine math, 1 m confirmation tolerance logic and tie handling as the Python implementation.
- BM25 (`k1=1.2`, `b=0.75`), tokenization, stopwords, sentence splitting and extractive answer formatting follow the original code.
- The data pipeline preserves the read-only behavior: reports never drop, aggregate or rewrite observation rows.
- The original Python `ai_backend/` directory and its Python tests were removed. Optional research scripts under `ai/pinn/` remain Python (PyTorch/NumPy) and `tests/test_pinn_physics.py` still tests those physics helpers.
