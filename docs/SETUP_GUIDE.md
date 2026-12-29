# Setup Guide

## Requirements

- .NET SDK 10.0 (the backend targets `net10.0`, ASP.NET Core minimal API, no external runtime dependencies).
- Flutter SDK for the existing client.
- The decision matrix and observation CSV remain outside the repository unless separately approved.
- Optional provider key for generated assistant answers (`GEMINI_API_KEY`, `XAI_API_KEY`, `OPENAI_API_KEY`, or a local OpenAI-compatible URL); retrieval works without any key.

## Start backend (PowerShell)

From the repository root:

    $env:HYDROPINN_STATION_MATRIX = 'C:\Users\omarm\Downloads\PINN-Based Spatio-Temporal Workflow for Groundwate\standard_pinn_decision_support_matrix.csv'
    $env:HYDROPINN_COORDINATE_CRS = 'EPSG:4326'
    $env:HYDROPINN_HOST = '127.0.0.1'
    $env:HYDROPINN_PORT = '8080'
    # Optional, set only in the backend shell; never pass a secret to Flutter.
    # $env:GEMINI_API_KEY = '<your key>'          # or XAI_API_KEY / OPENAI_API_KEY
    # $env:HYDROPINN_LLM_MODEL = '<model available to your API project>'
    dotnet run --project backend/src/HydroPinn.Api

The knowledge corpus (`knowledge/*.jsonl`) is copied next to the built API and also discovered from the repository root; override with `HYDROPINN_KNOWLEDGE_DIR` if needed.

PINN inference remains unavailable until a validated artifact is registered: `POST /api/v1/pinn/predict` returns `503 MODEL_NOT_REGISTERED`. The synthetic demo endpoint (`/api/v1/pinn/demo:predict`) returns `503 DEMO_UNAVAILABLE` because it required a PyTorch runtime/checkpoint that the .NET backend does not host.

## Build and test the backend

    dotnet build backend/HydroPinn.slnx
    dotnet test backend/HydroPinn.slnx

The test suite ports the former Python unit tests (station lookup, RAG/BM25, extractive answers, derivative scaling, provider request formats, data pipeline) and adds HTTP integration tests through `WebApplicationFactory`.

## Run data quality and split reports

    dotnet run --project backend/src/HydroPinn.DataTool -- --dataset 'C:\Users\omarm\Downloads\PINN-Based Spatio-Temporal Workflow for Groundwate\groundwater_pinn_dataset.csv' --out artifacts

This writes `data_quality_report.json`, `spatial_split_manifest.json`, `temporal_split_manifest.json` and `preprocessing_parameters.json`; it does not remove conflicting observations or create a cleaned CSV.

## Reproduce exploratory interpolation baselines

The optional baseline experiment is a Python research script under `ai/pinn/` and uses NumPy (install with `python -m pip install -r ai/pinn/requirements.txt` if needed). It is a nearest-neighbor interpolation comparison, not a trained PINN:

    python -m ai.pinn.src.baseline_experiments --dataset 'C:\Users\omarm\Downloads\PINN-Based Spatio-Temporal Workflow for Groundwate\groundwater_pinn_dataset.csv' --out ai/pinn/evaluation/baseline_evaluation.json
    python -m ai.pinn.src.make_baseline_plot --report ai/pinn/evaluation/baseline_evaluation.json --out ai/pinn/visualizations/baseline_rmse.svg

The scientific PINN training command is intentionally absent until a domain-reviewed physics configuration and compatible deep-learning runtime are available.

## Run Flutter client

Install Flutter and dependencies, then:

    flutter pub get
    flutter run -d chrome --dart-define=HYDROPINN_API_URL=http://127.0.0.1:8080

The station lookup is in Risk & Decision and expects an exact station name. The assistant is in Data & Export. Keep the backend running in a separate terminal. On deployment, configure a trusted API URL, restrictive CORS, HTTPS and authentication.

## Run remaining Python research tests

    .\.venv-pinn\Scripts\python.exe -m unittest discover -s tests -p test_pinn_physics.py -v

Flutter analysis/widget tests should be run when the Flutter SDK is available. Live LLM generation was not tested without an API credential.
