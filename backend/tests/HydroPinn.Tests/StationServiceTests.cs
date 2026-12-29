using HydroPinn.Core.Stations;

namespace HydroPinn.Tests;

public class StationServiceTests
{
    [Fact]
    public void ExactLookupIsTraceable()
    {
        using var temp = new TempDirectory();
        var path = TestData.CreateStationMatrix(temp);
        var service = new StationService(path, "EPSG:4326");

        var result = service.ByName(" alwarpet ");

        Assert.Equal("matched", result.Status);
        Assert.Equal("Alwarpet", result.Station.Id);
        Assert.Equal(0.458, result.Decision.RiskScore);
        Assert.Equal("30% reduction", result.Decision.RecommendedPumpingReduction);
        Assert.Equal(new[] { "Urban demand management", "Seasonal management" }, result.Decision.RecommendedInterventions);
        Assert.Equal("exact_name", result.Match.Method);
        Assert.Null(result.Match.DistanceMeters);
        Assert.False(result.Match.RequiresConfirmation);
        Assert.True(result.Explanation.NotIndependentlyValidated);
        Assert.Equal("source_matrix_fields", result.Explanation.Basis);
        Assert.Equal(64, result.Provenance.DatasetVersion.Length);
        Assert.Equal("standard_pinn_decision_support_matrix", result.Provenance.DatasetId);
        Assert.Equal(13.025, result.Station.Latitude);
        Assert.Equal(0.02, result.Evidence["Urban_Influence"]);
        Assert.Equal(4.65, result.Evidence["Water_Level_Mean"]);
        Assert.Contains("0.458", result.Explanation.Text);
    }

    [Fact]
    public void CoordinateLookupAndAbstention()
    {
        using var temp = new TempDirectory();
        var service = new StationService(TestData.CreateStationMatrix(temp), "EPSG:4326");

        var exact = Assert.IsType<StationLookupResponse>(service.ByCoordinates(13.025, 80.258333));
        Assert.Equal("Alwarpet", exact.Station.Id);
        Assert.Equal(0, exact.Match.DistanceMeters);
        Assert.Equal("exact_coordinates", exact.Match.Method);
        Assert.False(exact.Match.RequiresConfirmation);

        var candidate = Assert.IsType<ConfirmationRequiredResponse>(service.ByCoordinates(13.02501, 80.258333));
        Assert.Equal("confirmation_required", candidate.Status);
        Assert.Equal("Alwarpet", candidate.Candidate.Station.Id);
        Assert.Equal("nearest_coordinate", candidate.Candidate.Method);
        Assert.True(candidate.Candidate.DistanceMeters > 0);
        Assert.Equal(64, candidate.Provenance.DatasetVersion.Length);

        var confirmed = Assert.IsType<StationLookupResponse>(service.ByCoordinates(13.02501, 80.258333, confirmNearest: true));
        Assert.Equal("Alwarpet", confirmed.Station.Id);
        Assert.Equal("nearest_coordinate", confirmed.Match.Method);
        Assert.True(confirmed.Match.RequiresConfirmation);
        Assert.NotNull(confirmed.Decision);

        var distant = Assert.IsType<ConfirmationRequiredResponse>(service.ByCoordinates(0, 0));
        Assert.Equal("confirmation_required", distant.Status);
        Assert.True(distant.Candidate.DistanceMeters > 100_000);
    }

    [Fact]
    public void UnknownAndInvalidCrsRejected()
    {
        using var temp = new TempDirectory();
        var path = TestData.CreateStationMatrix(temp);
        var service = new StationService(path, "EPSG:4326");

        Assert.Throws<StationNotFoundException>(() => service.ByName("unknown"));
        Assert.Throws<InvalidLookupException>(() => service.ByName("   "));
        Assert.Throws<InvalidLookupException>(() => service.ByCoordinates(double.NaN, 80));
        Assert.Throws<StationDataException>(() => { _ = new StationService(path, ""); });
        Assert.Throws<StationDataException>(() => { _ = new StationService(Path.Combine(temp.Path, "missing.csv"), "EPSG:4326"); });
    }

    [Fact]
    public void InvalidStationMatrixRejected()
    {
        using var temp = new TempDirectory();
        var missingColumn = temp.CreateFile("missing.csv", "Station_name,Latitude\nA,1\n");
        Assert.Throws<StationDataException>(() => { _ = new StationService(missingColumn, "EPSG:4326"); });

        var duplicateNames = temp.CreateFile("duplicate.csv", TestData.StationMatrixCsv().Replace("Station B", "alwarpet"));
        Assert.Throws<StationDataException>(() => { _ = new StationService(duplicateNames, "EPSG:4326"); });

        var badCoordinates = temp.CreateFile("badcoords.csv", TestData.StationMatrixCsv().Replace("13.025", "95"));
        Assert.Throws<StationDataException>(() => { _ = new StationService(badCoordinates, "EPSG:4326"); });
    }
}
