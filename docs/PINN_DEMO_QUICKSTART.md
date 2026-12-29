# Run the HydroPINN demonstration

From the repository root in PowerShell:

```powershell
# Optional: train the synthetic PyTorch benchmark checkpoint (Python research script).
python -m venv .venv-pinn
.\.venv-pinn\Scripts\python.exe -m pip install torch==2.16.0 --index-url https://download.pytorch.org/whl/cpu
.\.venv-pinn\Scripts\python.exe -m ai.pinn.src.benchmark --steps 2000

# Start the .NET backend.
dotnet run --project backend/src/HydroPinn.Api
```

> Note: the .NET backend does not host a PyTorch runtime. `POST /api/v1/pinn/demo:predict` returns `503 DEMO_UNAVAILABLE` and `pinnSyntheticDemo` stays `false` in `/api/v1/health/ready`; the synthetic benchmark cannot be served by the .NET backend without a ported model runtime.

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
