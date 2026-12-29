using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HydroPinn.Core.Common;

namespace HydroPinn.Core.Stations;

/// <summary>
/// Traceable station lookup over the supplied read-only decision-support matrix.
/// Port of the original Python ai_backend/station_service.py with identical responses.
/// </summary>
public sealed class StationService
{
    private const string DatasetId = "standard_pinn_decision_support_matrix";

    private static readonly string[] RequiredColumns =
    {
        "Station_name", "Latitude", "Longitude", "Risk_Level", "Risk_Score",
        "Urban_Influence", "Pumping_Stress", "Recommended_Pumping_Reduction",
        "Recommended_Interventions", "Annual_Rainfall", "Land_Use_Intensity",
        "Population_Density", "Distance_to_Urban_Centers", "Alpha_Trend",
        "CV_Variability", "Water_Level_Mean",
    };

    private static readonly HashSet<string> TextColumns = new(StringComparer.Ordinal)
    {
        "Station_name", "Risk_Level", "Recommended_Pumping_Reduction", "Recommended_Interventions",
    };

    private static readonly string[] NumericColumns = RequiredColumns.Where(c => !TextColumns.Contains(c)).ToArray();

    private static readonly string[] EvidenceColumns =
    {
        "Urban_Influence", "Annual_Rainfall", "Land_Use_Intensity", "Population_Density",
        "Distance_to_Urban_Centers", "Alpha_Trend", "CV_Variability", "Water_Level_Mean",
    };

    private sealed record StationRow(
        string StationName,
        double Latitude,
        double Longitude,
        string RiskLevel,
        double RiskScore,
        double PumpingStress,
        string RecommendedPumpingReduction,
        string RecommendedInterventions,
        IReadOnlyDictionary<string, double> Numeric);

    private readonly List<StationRow> _rows;
    private readonly string _version;
    private readonly string _path;

    public string DatasetVersion => _version;
    public int StationCount => _rows.Count;

    public StationService(string csvPath, string coordinateCrs)
    {
        if (coordinateCrs != "EPSG:4326")
        {
            throw new StationDataException("Only explicitly configured EPSG:4326 coordinates are supported");
        }

        _path = csvPath;
        byte[] raw;
        string text;
        try
        {
            raw = File.ReadAllBytes(csvPath);
            var bytes = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF ? raw[3..] : raw;
            text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException or ArgumentException)
        {
            throw new StationDataException($"Cannot load station matrix: {ex.Message}");
        }

        List<List<string>> parsed;
        try
        {
            parsed = CsvParser.Parse(text);
        }
        catch (FormatException ex)
        {
            throw new StationDataException($"Cannot load station matrix: {ex.Message}");
        }

        if (parsed.Count == 0)
        {
            throw new StationDataException("Station matrix is empty or missing required columns");
        }

        var header = parsed[0];
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < header.Count; i++)
        {
            index.TryAdd(header[i], i);
        }

        if (!RequiredColumns.All(index.ContainsKey))
        {
            throw new StationDataException("Station matrix is empty or missing required columns");
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<StationRow>();
        foreach (var rawRow in parsed.Skip(1))
        {
            string? Field(string column) =>
                index[column] < rawRow.Count ? rawRow[index[column]] : null;

            var name = (Field("Station_name") ?? string.Empty).Trim();
            if (name.Length == 0 || !names.Add(name))
            {
                throw new StationDataException("Station names must be present and unique");
            }

            var numeric = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var column in NumericColumns)
            {
                numeric[column] = ParseRequiredNumber(Field(column), column);
            }

            var lat = numeric["Latitude"];
            var lon = numeric["Longitude"];
            if (lat < -90 || lat > 90 || lon < -180 || lon > 180)
            {
                throw new StationDataException($"Invalid EPSG:4326 coordinates for {name}");
            }

            rows.Add(new StationRow(
                name,
                lat,
                lon,
                Field("Risk_Level") ?? string.Empty,
                numeric["Risk_Score"],
                numeric["Pumping_Stress"],
                Field("Recommended_Pumping_Reduction") ?? string.Empty,
                Field("Recommended_Interventions") ?? string.Empty,
                numeric));
        }

        if (rows.Count == 0)
        {
            throw new StationDataException("Station matrix is empty or missing required columns");
        }

        _rows = rows;
        _version = Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();
    }

    private static double ParseRequiredNumber(string? raw, string column)
    {
        if (raw is null ||
            !double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            throw new StationDataException($"Invalid numeric value in field {column}");
        }

        if (!double.IsFinite(value))
        {
            throw new StationDataException($"Non-finite value in field {column}");
        }

        return value;
    }

    private static StationLookupResponse BuildResponse(StationRow row, string version, string method, double? distanceMeters)
    {
        var evidence = EvidenceColumns.ToDictionary(column => column, column => row.Numeric[column], StringComparer.Ordinal);
        var interventions = row.RecommendedInterventions
            .Split(';')
            .Select(part => part.Trim())
            .ToList();
        var decision = new StationDecision(
            row.RiskLevel,
            row.RiskScore,
            row.PumpingStress,
            row.RecommendedPumpingReduction,
            interventions);
        var scoreText = row.RiskScore.ToString("F3", CultureInfo.InvariantCulture);
        var explanation =
            $"The source matrix assigns {decision.RiskLevel} risk (score {scoreText}) " +
            $"and lists {decision.RecommendedPumpingReduction} with the recorded interventions. " +
            "This is reference guidance copied from the source matrix, not a new model prediction.";

        return new StationLookupResponse(
            "matched",
            new StationInfo(row.StationName, row.Latitude, row.Longitude),
            new StationMatch(method, distanceMeters, method == "nearest_coordinate"),
            decision,
            evidence,
            new StationExplanation(explanation, "source_matrix_fields", true),
            new StationProvenance(DatasetId, version, row.StationName));
    }

    public StationLookupResponse ByName(string? name)
    {
        if (name is null || name.Trim().Length == 0)
        {
            throw new InvalidLookupException("stationName must be a non-empty string");
        }

        var wanted = name.Trim();
        var match = _rows.FirstOrDefault(r => string.Equals(r.StationName.Trim(), wanted, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            throw new StationNotFoundException(name);
        }

        return BuildResponse(match, _version, "exact_name", null);
    }

    public object ByCoordinates(double latitude, double longitude, bool confirmNearest = false, double tieToleranceM = 0.01)
    {
        if (!double.IsFinite(latitude) || !double.IsFinite(longitude) ||
            latitude < -90 || latitude > 90 || longitude < -180 || longitude > 180)
        {
            throw new InvalidLookupException("latitude/longitude must be finite EPSG:4326 coordinates");
        }

        var ranked = _rows
            .Select(row => (Distance: HaversineMeters(latitude, longitude, row.Latitude, row.Longitude), Row: row))
            .OrderBy(item => item.Distance)
            .ToList();

        if (ranked.Count > 1 && Math.Abs(ranked[1].Distance - ranked[0].Distance) <= tieToleranceM)
        {
            throw new InvalidLookupException("Coordinate lookup is ambiguous; use exact stationName");
        }

        var rawDistance = ranked[0].Distance;
        var distance = Math.Round(rawDistance, 1, MidpointRounding.ToEven);
        if (rawDistance > 0 && distance == 0)
        {
            distance = 0.1;
        }

        if (rawDistance > 0 && !confirmNearest)
        {
            var row = ranked[0].Row;
            return new ConfirmationRequiredResponse(
                "confirmation_required",
                new ConfirmationCandidate(new StationInfo(row.StationName, row.Latitude, row.Longitude), distance, "nearest_coordinate"),
                new CandidateProvenance(DatasetId, _version));
        }

        var method = rawDistance == 0 ? "exact_coordinates" : "nearest_coordinate";
        return BuildResponse(ranked[0].Row, _version, method, distance);
    }

    public object Lookup(JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object ||
            !body.TryGetProperty("lookup", out var lookup) ||
            lookup.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidLookupException("lookup object is required");
        }

        if (lookup.TryGetProperty("stationName", out var stationName))
        {
            if (stationName.ValueKind != JsonValueKind.String)
            {
                throw new InvalidLookupException("stationName must be a non-empty string");
            }

            return ByName(stationName.GetString());
        }

        if (lookup.TryGetProperty("latitude", out var latitudeElement) &&
            lookup.TryGetProperty("longitude", out var longitudeElement))
        {
            var confirm = false;
            if (body.TryGetProperty("confirmNearest", out var confirmElement))
            {
                confirm = confirmElement.ValueKind switch
                {
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    _ => throw new InvalidLookupException("confirmNearest must be a boolean"),
                };
            }

            var latitude = ParseCoordinate(latitudeElement);
            var longitude = ParseCoordinate(longitudeElement);
            return ByCoordinates(latitude, longitude, confirm);
        }

        throw new InvalidLookupException("Provide stationName or latitude and longitude");
    }

    private static double ParseCoordinate(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var number))
        {
            return number;
        }

        if (element.ValueKind == JsonValueKind.String &&
            double.TryParse(element.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        throw new InvalidLookupException("latitude/longitude must be finite EPSG:4326 coordinates");
    }

    private static double HaversineMeters(double lat1Deg, double lon1Deg, double lat2Deg, double lon2Deg)
    {
        const double earthRadiusMeters = 6371008.8;
        var lat1 = lat1Deg * Math.PI / 180.0;
        var lat2 = lat2Deg * Math.PI / 180.0;
        var dLat = lat2 - lat1;
        var dLon = (lon2Deg - lon1Deg) * Math.PI / 180.0;
        var a = Math.Pow(Math.Sin(dLat / 2), 2) +
                Math.Cos(lat1) * Math.Cos(lat2) * Math.Pow(Math.Sin(dLon / 2), 2);
        return earthRadiusMeters * 2 * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
    }
}
