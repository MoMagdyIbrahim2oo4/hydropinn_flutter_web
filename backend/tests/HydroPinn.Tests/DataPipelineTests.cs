using System.Text.Json;
using HydroPinn.Core.Data;

namespace HydroPinn.Tests;

public class DataPipelineTests
{
    [Fact]
    public void DuplicateAuditKeepsRowsAndReportsConflicts()
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile("data.csv", "x,y,t,h\n1,2,3,4\n1,2,3,6\n2,3,4,5\n");

        var report = DataPipeline.ValidateObservations(path);

        Assert.Equal(3, report["validRowCount"]);
        Assert.Equal(3, report["rowCount"]);
        Assert.Equal(1, report["duplicateTupleGroupCount"]);
        var groups = Assert.IsType<List<Dictionary<string, object?>>>(report["duplicateGroups"]);
        Assert.Equal(2.0, Assert.IsType<double>(groups[0]["headRange"]));
        Assert.Equal("review_required_no_automatic_drop_or_aggregation", groups[0]["disposition"]);
        Assert.Equal(false, report["cleanDatasetCreated"]);
        Assert.Equal("review_candidates_only_no_rows_removed", ((Dictionary<string, object?>)report["headStatisticalOutlierScreen"]!)["disposition"]);
    }

    [Fact]
    public void InvalidRowsAreReportedButNotDroppedSilently()
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile("data.csv", "x,y,t,h\n1,2,3,4\nbad,2,3,4\n1,2,nan,4\n");

        var report = DataPipeline.ValidateObservations(path);

        Assert.Equal(3, report["rowCount"]);
        Assert.Equal(1, report["validRowCount"]);
        var invalid = Assert.IsType<List<Dictionary<string, object?>>>(report["invalidRows"]);
        Assert.Equal(2, invalid.Count);
        Assert.Equal(3, invalid[0]["line"]);
        Assert.Equal(4, invalid[1]["line"]);
    }

    [Fact]
    public void SpatialSplitIsReproducibleAndGrouped()
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile("data.csv", "x,y,t,h\n1,2,3,4\n1,2,4,5\n2,3,3,4\n3,4,3,5\n4,5,3,6\n");

        var first = DataPipeline.SpatialGroupSplit(path, seed: 5);
        var second = DataPipeline.SpatialGroupSplit(path, seed: 5);

        Assert.Equal(JsonSerializer.Serialize(first), JsonSerializer.Serialize(second));
        Assert.Equal(false, first["groupOverlap"]);
        var rowCounts = Assert.IsType<Dictionary<string, int>>(first["rowCounts"]);
        Assert.Equal(5, rowCounts.Values.Sum());
        Assert.Equal("spatial_group_holdout_by_exact_coordinate_pair", first["strategy"]);
        Assert.Equal(5, first["seed"]);
    }

    [Fact]
    public void PreprocessingRangesFitTrainingRowsOnly()
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile("data.csv", "x,y,t,h\n1,2,3,4\n2,3,4,5\n100,200,300,400\n");

        var fitted = DataPipeline.FitAffinePreprocessing(path, new[] { 0, 1 });

        var parameters = Assert.IsType<Dictionary<string, object?>>(fitted["parameters"]);
        var x = Assert.IsType<Dictionary<string, object?>>(parameters["x"]);
        var h = Assert.IsType<Dictionary<string, object?>>(parameters["h"]);
        Assert.Equal(2.0, x["maximum"]);
        Assert.Equal(1.0, x["minimum"]);
        Assert.Equal(5.0, h["maximum"]);
        Assert.Equal(2, x["fitRows"]);
        Assert.Equal(false, fitted["scientificUnitsApplied"]);
        Assert.Equal("training_partition_only", fitted["fitScope"]);
    }

    [Fact]
    public void TemporalSplitKeepsWholeTimeValuesTogether()
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile("data.csv", "x,y,t,h\n1,2,1,4\n2,3,1,5\n1,2,2,5\n2,3,3,6\n1,2,4,7\n2,3,5,8\n");

        var split = DataPipeline.TemporalBlockSplit(path, train: 0.6, validation: 0.2);

        var indices = Assert.IsType<Dictionary<string, List<int>>>(split["rowIndices"]);
        var train = indices["train"].ToHashSet();
        var validation = indices["validation"].ToHashSet();
        var test = indices["test"].ToHashSet();
        Assert.Empty(train.Intersect(validation));
        Assert.Empty(train.Intersect(test));
        Assert.Empty(validation.Intersect(test));
        var rowCounts = Assert.IsType<Dictionary<string, int>>(split["rowCounts"]);
        Assert.Equal(6, rowCounts.Values.Sum());
        Assert.Equal("chronological_holdout_by_unique_time_value", split["strategy"]);
    }

    [Fact]
    public void WriteJsonCreatesDirectoryAndKeepsUnicodeReadable()
    {
        using var temp = new TempDirectory();
        var output = Path.Combine(temp.Path, "nested", "report.json");

        DataPipeline.WriteJson(new Dictionary<string, object?> { ["note"] = "المياه الجوفية" }, output);

        var text = File.ReadAllText(output);
        Assert.Contains("المياه الجوفية", text);
        Assert.Contains("\n", text);
    }
}
