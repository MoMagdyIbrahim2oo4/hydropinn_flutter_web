$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$python = Join-Path $root ".venv-pinn\Scripts\python.exe"
if (-not (Test-Path $python)) {
    throw "Create .venv-pinn first using docs/PINN_DEMO_QUICKSTART.md."
}
$checkpoint = Join-Path $root "ai\pinn\outputs\benchmark\synthetic_benchmark.pt"
if (-not (Test-Path $checkpoint)) {
    & $python -m ai.pinn.src.benchmark --steps 2000
    if ($LASTEXITCODE -ne 0) { throw "PINN benchmark training failed." }
}
$env:HYDROPINN_PINN_DEMO_CHECKPOINT = $checkpoint
& $python -m ai_backend
