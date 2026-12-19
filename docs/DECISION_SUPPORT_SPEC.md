# Deterministic Station Decision Support Specification

Status: proposed service contract; it is not implemented. Recommendations remain verbatim and traceable to `standard_pinn_decision_support_matrix.csv`.

## Scope and behavior

Provide deterministic lookup and explanation for the 20 station records. Do not train a classifier, infer missing recommendations, calculate new risk thresholds, or claim this matrix represents the existing synthetic Egypt demo. Label returned material as source-matrix guidance, not an independently validated operational prescription.

### Lookup operations

- **Station identifier:** exact normalized `Station_name` lookup. Return not found for an unknown name; optionally support case-insensitive exact matching. Fuzzy suggestions may be offered as candidate names but must never silently select a station.
- **Coordinates:** accept a point only after CRS and axis order are agreed. Return the nearest station, computed distance and lookup method. Return candidates and an explicit ambiguous status for ties within a domain-approved tolerance. Until a tolerance is approved, expose nearest distance and require explicit client confirmation for non-exact matches; do not claim administrative boundaries or station influence zones.
- Validate latitude/longitude ranges only after the CRS is confirmed. Reject non-finite/out-of-range values and unsupported CRS identifiers with typed errors.

### Evidence and explanation

Return source `Risk_Level`, `Risk_Score`, `Pumping_Stress`, `Recommended_Pumping_Reduction`, `Recommended_Interventions`, and relevant context (`Urban_Influence`, `Annual_Rainfall`, `Land_Use_Intensity`, `Population_Density`, `Distance_to_Urban_Centers`, `Alpha_Trend`, `CV_Variability`, `Water_Level_Mean`). Preserve source values and labels exactly; do not convert score thresholds or recommendations into newly inferred policy.

An explanation is a deterministic template: “The source matrix assigns {risk level} (score {score}) and records {supporting fields}; it lists {reduction} and {interventions}.” Include all displayed evidence and explicitly say the service reports source-matrix guidance. Do not imply that correlation proves causation.

## JSON contract proposal

Request by station:

```json
{
  "lookup": { "stationName": "Alwarpet" },
  "includeEvidence": true
}
```

Request by coordinate (CRS/axis order fixed by API version/configuration):

```json
{
  "lookup": { "latitude": 13.025, "longitude": 80.258333 },
  "includeEvidence": true
}
```

Response:

```json
{
  "status": "matched",
  "station": {
    "id": "Alwarpet",
    "latitude": 13.025,
    "longitude": 80.258333
  },
  "match": {
    "method": "exact_name",
    "distanceMeters": null,
    "requiresConfirmation": false
  },
  "decision": {
    "riskLevel": "Moderate",
    "riskScore": 0.458,
    "pumpingStress": 1.0,
    "recommendedPumpingReduction": "30% reduction",
    "recommendedInterventions": [
      "Urban demand management",
      "Seasonal management"
    ]
  },
  "evidence": {
    "urbanInfluence": 0.02,
    "annualRainfall": 826.571825,
    "landUseIntensity": 0.403,
    "populationDensity": 499.5,
    "distanceToUrbanCenters": 39.1,
    "alphaTrend": -0.1969,
    "cvVariability": 0.323,
    "waterLevelMean": 4.65
  },
  "explanation": {
    "text": "The source matrix assigns Moderate risk (score 0.458) and records the listed evidence; it lists 30% reduction and the listed interventions.",
    "basis": "source_matrix_fields",
    "notIndependentlyValidated": true
  },
  "provenance": {
    "datasetId": "standard_pinn_decision_support_matrix",
    "datasetVersion": "REQUIRED_AT_INGESTION",
    "sourceRow": "REQUIRED_STABLE_ROW_ID",
    "lookupTimestamp": "2026-11-17T00:00:00Z"
  }
}
```

The placeholders above intentionally indicate metadata that must be assigned at ingestion; they are not claimed source values. Production responses must include an actual immutable dataset version/checksum and stable source-row identity. Timestamp format is UTC ISO 8601.

## Endpoint and errors

- `POST /api/v1/stations/decision-support:lookup`
- `400 INVALID_REQUEST`: malformed body, non-finite coordinate, unsupported CRS.
- `404 STATION_NOT_FOUND`: exact station identifier missing.
- `409 AMBIGUOUS_MATCH`: multiple candidates under approved tie/tolerance policy.
- `422 OUTSIDE_SUPPORTED_AREA`: coordinate outside supported dataset region.
- `503 DATASET_UNAVAILABLE`: configured matrix/version cannot be loaded.

Error body: `{ "error": { "code": "...", "message": "...", "requestId": "..." } }`. Messages must not contain stack traces or fabricated nearest matches.

## Acceptance criteria

1. For each of 20 source rows, exact lookup returns the original risk/recommendation/context fields with row-level lineage.
2. Coordinate distance is calculated using the approved CRS/geodesic method and returned with units; tests cover axis order, edge cases and tie behavior.
3. Unknown/out-of-area/ambiguous requests abstain with the defined status and error; no recommendation is synthesized.
4. Explanation text uses only returned source fields and labels the source as decision guidance.
5. Dataset version/checksum and row identity are mandatory in production; missing provenance prevents service startup or returns unavailable.
