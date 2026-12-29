using HydroPinn.Core.Data;

// Read-only data-quality and split report generator.
// Port of `python -m ai_backend.analyze_data`.
string? dataset = null;
var output = "artifacts";

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--dataset":
            dataset = i + 1 < args.Length ? args[++i] : null;
            break;
        case "--out":
            output = i + 1 < args.Length ? args[++i] : output;
            break;
        case "--help":
        case "-h":
            PrintUsage();
            return 0;
        default:
            Console.Error.WriteLine($"Unknown argument: {args[i]}");
            PrintUsage();
            return 2;
    }
}

if (string.IsNullOrEmpty(dataset))
{
    Console.Error.WriteLine("--dataset is required");
    PrintUsage();
    return 2;
}

if (!File.Exists(dataset))
{
    Console.Error.WriteLine($"Dataset not found: {dataset}");
    return 2;
}

try
{
    var report = DataPipeline.ValidateObservations(dataset);
    var split = DataPipeline.SpatialGroupSplit(dataset);
    var timeSplit = DataPipeline.TemporalBlockSplit(dataset);
    if (split["groupOverlap"] is true)
    {
        throw new InvalidOperationException("Spatial groups overlap across partitions");
    }

    var splitRowIndices = (Dictionary<string, List<int>>)split["rowIndices"]!;
    var timeRowIndices = (Dictionary<string, List<int>>)timeSplit["rowIndices"]!;
    var preprocessing = new Dictionary<string, object?>
    {
        ["spatialCoordinateHoldout"] = DataPipeline.FitAffinePreprocessing(dataset, splitRowIndices["train"]),
        ["chronologicalHoldout"] = DataPipeline.FitAffinePreprocessing(dataset, timeRowIndices["train"]),
    };

    DataPipeline.WriteJson(report, Path.Combine(output, "data_quality_report.json"));
    DataPipeline.WriteJson(split, Path.Combine(output, "spatial_split_manifest.json"));
    DataPipeline.WriteJson(timeSplit, Path.Combine(output, "temporal_split_manifest.json"));
    DataPipeline.WriteJson(preprocessing, Path.Combine(output, "preprocessing_parameters.json"));

    Console.WriteLine($"Validated {report["validRowCount"]} rows; {report["duplicateTupleGroupCount"]} duplicate groups need review.");
    Console.WriteLine("No rows were removed or aggregated.");
    foreach (var name in new[]
             {
                 "data_quality_report.json", "spatial_split_manifest.json",
                 "temporal_split_manifest.json", "preprocessing_parameters.json",
             })
    {
        Console.WriteLine($"Wrote {Path.Combine(output, name)}");
    }

    return 0;
}
catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static void PrintUsage()
{
    Console.WriteLine("Usage: HydroPinn.DataTool --dataset <path-to-groundwater_pinn_dataset.csv> [--out artifacts]");
}
