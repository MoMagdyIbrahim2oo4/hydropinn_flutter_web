# Egypt data and PINN validation

## Status

The supplied archive was inspected without modification. No Egypt hydraulic-head
PINN has been trained or released. The monthly table contains 3,276 rows across
13 stations from 2005 to 2025, with no populated `h_m` values. Weather and
root-zone wetness cannot be substituted for hydraulic head.

The bundled Siwa README describes 30 soil profiles with water-table depth in
centimetres, sampled in November 2025. These are a separate spatial campaign.
The 35 well records describe water quality, and the OSM well locations do not
provide head time series. Depth below ground is not head relative to a common
vertical datum. Do not join these observations to unrelated stations by proximity.

The Siwa source identifies data and documentation as CC BY 4.0 and cites
El-Naggar, Abdel-Hamed and Alnaimy. Check the bundled citation and original
record before redistributing. The archive contains other source references,
which do not establish access to measurements.

## Reproducible checks

```powershell
python -m venv .venv-pinn
.\.venv-pinn\Scripts\python.exe -m pip install torch==2.16.0 --index-url https://download.pytorch.org/whl/cpu
.\.venv-pinn\Scripts\python.exe -m ai.pinn.src.siwa_depth_audit C:\Users\omarm\Downloads\egypt_data.zip
.\.venv-pinn\Scripts\python.exe -m ai.pinn.src.benchmark --steps 2000
.\.venv-pinn\Scripts\python.exe -m unittest discover -s tests -p test_pinn_physics.py -v
```

The audit uses leave-one-profile-out mean and nearest-profile baselines.
The actual results and archive SHA-256 are in `SIWA_DEPTH_AUDIT.json`.
Nearby profiles may be correlated, so these scores can be optimistic.
They do not measure forecasting accuracy.

## PINN implementation

`ai/pinn/src/confined_pinn.py` implements a constant-coefficient, saturated,
confined two-dimensional flow residual. The convention is
`Ss h_t - div(K grad(h)) - q = 0`, with q positive into the aquifer.
Physical coordinates enter the model directly and normalization occurs inside
the differentiable network. Autograd therefore includes the coordinate and
head scaling in the derivatives. The implementation includes cross derivatives
for anisotropic conductivity. It currently supports supplied Dirichlet initial
and boundary observations. It does not implement spatially varying conductivity,
unconfined flow, flux boundaries, or a well model.

The benchmark uses a dimensionless manufactured solution with explicitly
synthetic coefficients, source and conditions. Its checkpoint is for software
testing only and must never be served as an Egypt prediction. The benchmark
report in `ai/pinn/outputs/benchmark/benchmark_report.json` records the run
and evaluation on independently sampled points within the same synthetic
domain. This verifies implementation behavior, not field validity.

## Required for a field model

Obtain dated, georeferenced hydraulic heads or measured depths with surveyed
ground elevations and a common vertical datum. Document well screen intervals,
aquifer identity, coordinate reference system, measurement uncertainty, and
sampling dates. Obtain independently supported aquifer parameters, pumping and
recharge or other source terms, domain geometry, and initial and boundary
conditions. Determine whether confined flow is appropriate with a hydrogeologist.
For future validation, hold out entire wells and later dates, compare against
persistence and spatial baselines, and report head errors in documented units
alongside residuals and boundary errors. Register an artifact for inference only
after independent scientific review. The existing API remains unavailable for
field PINN predictions until a validated adapter and artifact exist.
