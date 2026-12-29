using System.Text.Json.Serialization;

namespace HydroPinn.Core.Stations;

public sealed class StationDataException : Exception
{
    public StationDataException(string message) : base(message)
    {
    }
}

public sealed class StationNotFoundException : Exception
{
    public StationNotFoundException(string message) : base(message)
    {
    }
}

public sealed class InvalidLookupException : Exception
{
    public InvalidLookupException(string message) : base(message)
    {
    }
}

public sealed record StationInfo(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("latitude")] double Latitude,
    [property: JsonPropertyName("longitude")] double Longitude);

public sealed record StationMatch(
    [property: JsonPropertyName("method")] string Method,
    [property: JsonPropertyName("distanceMeters")] double? DistanceMeters,
    [property: JsonPropertyName("requiresConfirmation")] bool RequiresConfirmation);

public sealed record StationDecision(
    [property: JsonPropertyName("riskLevel")] string RiskLevel,
    [property: JsonPropertyName("riskScore")] double RiskScore,
    [property: JsonPropertyName("pumpingStress")] double PumpingStress,
    [property: JsonPropertyName("recommendedPumpingReduction")] string RecommendedPumpingReduction,
    [property: JsonPropertyName("recommendedInterventions")] IReadOnlyList<string> RecommendedInterventions);

public sealed record StationExplanation(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("basis")] string Basis,
    [property: JsonPropertyName("notIndependentlyValidated")] bool NotIndependentlyValidated);

public sealed record StationProvenance(
    [property: JsonPropertyName("datasetId")] string DatasetId,
    [property: JsonPropertyName("datasetVersion")] string DatasetVersion,
    [property: JsonPropertyName("sourceRow")] string SourceRow);

public sealed record CandidateProvenance(
    [property: JsonPropertyName("datasetId")] string DatasetId,
    [property: JsonPropertyName("datasetVersion")] string DatasetVersion);

public sealed record StationLookupResponse(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("station")] StationInfo Station,
    [property: JsonPropertyName("match")] StationMatch Match,
    [property: JsonPropertyName("decision")] StationDecision Decision,
    [property: JsonPropertyName("evidence")] IReadOnlyDictionary<string, double> Evidence,
    [property: JsonPropertyName("explanation")] StationExplanation Explanation,
    [property: JsonPropertyName("provenance")] StationProvenance Provenance);

public sealed record ConfirmationCandidate(
    [property: JsonPropertyName("station")] StationInfo Station,
    [property: JsonPropertyName("distanceMeters")] double DistanceMeters,
    [property: JsonPropertyName("method")] string Method);

public sealed record ConfirmationRequiredResponse(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("candidate")] ConfirmationCandidate Candidate,
    [property: JsonPropertyName("provenance")] CandidateProvenance Provenance);
