# Run the HydroPINN demonstration

From the repository root in PowerShell:

```powershell
python -m venv .venv-pinn
.\.venv-pinn\Scripts\python.exe -m pip install torch==2.16.0 --index-url https://download.pytorch.org/whl/cpu
.\.venv-pinn\Scripts\python.exe -m ai.pinn.src.benchmark --steps 2000
$env:HYDROPINN_PINN_DEMO_CHECKPOINT = (Resolve-Path ai/pinn/outputs/benchmark/synthetic_benchmark.pt).Path
.\.venv-pinn\Scripts\python.exe -m ai_backend
```

In another terminal:

```powershell
flutter pub get
flutter run -d chrome --dart-define=HYDROPINN_API_URL=http://127.0.0.1:8080
```

Open Accuracy and run the PINN synthetic test. Inputs and output are
dimensionless. The checkpoint solves a manufactured test problem. It cannot
predict groundwater levels in Egypt. The field endpoint remains disabled.
The assistant retrieves local source summaries without a key. To enable
optional external generation, set `OPENAI_API_KEY` and
`HYDROPINN_LLM_MODEL` to an available model ID in the backend terminal before
starting it. External generation requires credentials and network access.
Do not put keys in Flutter or commit them.
