# Physical Model Documentation

## What groundwater physics supports

For a saturated confined aquifer under the usual continuum assumptions, a common head-form equation is:

    Ss * ∂h/∂t = ∇·(K ∇h) + q

where h is potentiometric head, Ss is specific storage, K is the hydraulic-conductivity tensor, and q is a distributed source/sink term per bulk volume. The USGS PHAST documentation gives this form and defines example SI dimensions (Ss: inverse length, h: length, t: time, K: length/time, q: inverse time). The MODFLOW process documentation also represents storage and source/sink terms explicitly. See [USGS PHAST technical manual, Appendix D](https://pubs.usgs.gov/tm/06A35/pdf/TM6-A35.pdf) and [USGS MODFLOW Ground-Water Flow Process guide](https://water.usgs.gov/software/code/ground_water/modflow/doc/ofr00-92.pdf).

The notebook residual Ss*h_t - K*(h_xx+h_yy) = 0 is a special reduction only when K is constant, isotropic and horizontal, q is absent, and the selected confined/saturated assumptions apply. With variable/tensor K, use the divergence operator. Pumping and recharge require source/sink terms and sign conventions. A well point sink may require a documented finite-radius or other regularization; it cannot be inferred from these CSV columns. Unconfined flow may require a different storage and transmissivity/free-surface formulation; the project files do not establish the aquifer type.

The governing equation requires initial and boundary conditions, a valid spatial domain, parameter values and consistent units. Research PINN formulations for groundwater similarly make equation, domain, source/sink and boundary data explicit; for example, [Schiano et al., 2023](https://doi.org/10.1016/j.camwa.2023.05.036) discusses regularization of point source terms.

## What the supplied project supports

The observation CSV has only x, y, t and h. The decision matrix adds station context and categorical risk/recommendation outputs, but no aquifer conductivity, storage, pumping time series, recharge field, boundary geometry/heads/fluxes, well construction, initial head field, head datum or unit metadata. The first observed time is 15, not a documented t=0 state. The regional coordinate values look longitude/latitude-like, but the CSV does not identify a CRS; a PDE in spatial derivatives requires metric coordinates or a rigorously transformed equation.

The repository's hydro_data.json is a separate synthetic single-well demo in a local coordinate domain. It is not physical evidence for the supplied Chennai observations and must not be merged into model training.

## Scaling and derivatives

Define a_x = d(x_norm)/d(x_physical), a_t = d(t_norm)/d(t_physical), and a_h = d(h_norm)/d(h_physical). For affine inputs and standardized target h_norm = (h - μ_h)/σ_h, the chain rule is:

    ∂h/∂x = (a_x/a_h) * ∂h_norm/∂x_norm
    ∂²h/∂x² = (a_x²/a_h) * ∂²h_norm/∂x_norm²
    ∂h/∂t = (a_t/a_h) * ∂h_norm/∂t_norm

Thus a_h=1/σ_h. For x_norm = a_x*x_physical + b_x, a_x is the input scaler's forward scale (not its inverse). Mixed derivatives use the product of the corresponding input scales divided by a_h.

The same applies to y. The original notebook computes derivatives of normalized output with respect to normalized x/y/t and inserts them directly into the physical residual, without these factors. backend/src/HydroPinn.Core/Pinn/PinnScalers.cs implements affine/standardized derivative conversions with tests (ported from the former `ai_backend/pinn_service.py`). Correct scaling is necessary but not sufficient: the physical units and equation must first be known.

## Configurable gate

ai/pinn/configs/physics_config.template.json intentionally contains null fields. The validator supports completeness checks for one confined, saturated 2D conservative equation template and rejects missing/unknown parameters, unit mismatch, non-positive storage and non-positive-definite conductivity. A valid configuration would still require hydrogeologist approval. It does not silently assume zero forcing, no-flow boundaries or constant initial head. Other aquifer formulations need a separately reviewed implementation.

## Open scientific questions

1. Confined, leaky, unconfined or multi-layer system?
2. Projected CRS, coordinate units/axis order, vertical datum and head reference?
3. Time unit, origin/calendar, observation frequency and station identity?
4. Are conductivity and storage spatially variable or anisotropic; what are their sources and uncertainty?
5. Are pumping wells, pumping schedules, recharge, rivers/coast or other sources/sinks in scope?
6. What are the domain geometry and defensible boundary/initial conditions?
7. Are the 40 repeated coordinate/time groups conflicting measurements, revisions or aggregation artifacts?

Until those questions are answered, no site-specific PINN residual is selected.
