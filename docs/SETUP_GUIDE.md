# Setup Guide

## Requirements

- Python 3.10+ (backend uses only the standard library).
- Flutter SDK for the existing client.
- The decision matrix and observation CSV remain outside the repository unless separately approved.
- Optional OpenAI API key for generated assistant answers; retrieval works without it.

## Start backend (PowerShell)

From the repository root:

    $env:HYDROPINN_STATION_MATRIX = 'C:\Users\omarm\Downloads\PINN-Based Spatio-Temporal Workflow for Groundwate\standard_pinn_decision_support_matrix.csv'
    $env:HYDROPINN_COORDINATE_CRS = 'EPSG:4326'
    $env:HYDROPINN_HOST = '127.0.0.1'
    $env:HYDROPINN_PORT = '8080'
    # Optional, set only in the backend shell; never pass a secret to Flutter.
    # $env:OPENAI_API_KEY = '<your key>'
    # $env:HYDROPINN_LLM_MODEL = '<model available to your API project>'
    python -m ai_backend

PINN inference remains unavailable until a validated artifact is registered.

## Run data quality and split reports

    python -m ai_backend.analyze_data --dataset 'C:\Users\omarm\Downloads\PINN-Based Spatio-Temporal Workflow for Groundwate\groundwater_pinn_dataset.csv' --out artifacts

This writes reports and split/scaler metadata only. It does not remove conflicting observations or create a cleaned CSV.

## Reproduce exploratory interpolation baselines

The optional baseline experiment uses NumPy (install with python -m pip install -r ai/pinn/requirements.txt if needed). It is a nearest-neighbor interpolation comparison, not a trained PINN:

    python -m ai.pinn.src.baseline_experiments --dataset 'C:\Users\omarm\Downloads\PINN-Based Spatio-Temporal Workflow for Groundwate\groundwater_pinn_dataset.csv' --out ai/pinn/evaluation/baseline_evaluation.json
    python -m ai.pinn.src.make_baseline_plot --report ai/pinn/evaluation/baseline_evaluation.json --out ai/pinn/visualizations/baseline_rmse.svg

The scientific PINN training command is intentionally absent until a domain-reviewed physics configuration and compatible deep-learning runtime are available.

## Run Flutter client

Install Flutter and dependencies, then:

    flutter pub get
    flutter run -d chrome --dart-define=HYDROPINN_API_URL=http://127.0.0.1:8080

The station lookup is in Risk & Decision and expects an exact station name. The assistant is in Data & Export. Keep the backend running in a separate terminal. On deployment, configure a trusted API URL, restrictive CORS, HTTPS and authentication.

## Run Python tests

    python -m unittest discover -s tests -v

Flutter analysis/widget tests should be run when the Flutter SDK is available. Live LLM generation was not tested without an API credential.
