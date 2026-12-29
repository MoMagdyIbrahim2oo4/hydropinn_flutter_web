$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

# The .NET backend does not host a PyTorch runtime, so the synthetic PINN demo
# endpoint stays disabled (503 DEMO_UNAVAILABLE). This script launches the API
# and optionally points it at a trained checkpoint for future adapter support.
$checkpoint = Join-Path $root "ai\pinn\outputs\benchmark\synthetic_benchmark.pt"
if (Test-Path $checkpoint) {
    $env:HYDROPINN_PINN_DEMO_CHECKPOINT = $checkpoint
}

Write-Host "Starting HydroPINN .NET backend on http://127.0.0.1:8080 ..."
dotnet run --project backend/src/HydroPinn.Api
