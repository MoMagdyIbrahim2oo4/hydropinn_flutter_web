using System.Text;

namespace HydroPinn.Tests;

internal static class TestPaths
{
    public static string RepoRoot
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "knowledge", "cgwb_groundwater.jsonl")) &&
                    File.Exists(Path.Combine(directory.FullName, "pubspec.yaml")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            throw new InvalidOperationException("Could not locate repository root from test output directory");
        }
    }

    public static string KnowledgeDirectory => Path.Combine(RepoRoot, "knowledge");
}

internal sealed class TempDirectory : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hydropinn-tests-" + Guid.NewGuid().ToString("N"));

    public TempDirectory()
    {
        Directory.CreateDirectory(Path);
    }

    public string CreateFile(string name, string content)
    {
        var target = System.IO.Path.Combine(Path, name);
        System.IO.File.WriteAllText(target, content, new UTF8Encoding(false));
        return target;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}

internal static class TestData
{
    public static string StationMatrixCsv()
    {
        const string header = "Station_name,Latitude,Longitude,Risk_Level,Risk_Score,Urban_Influence,Pumping_Stress,Recommended_Pumping_Reduction,Recommended_Interventions,Annual_Rainfall,Land_Use_Intensity,Population_Density,Distance_to_Urban_Centers,Alpha_Trend,CV_Variability,Water_Level_Mean";
        const string rowAlwarpet = "Alwarpet,13.025,80.258333,Moderate,0.458,0.02,1,30% reduction,Urban demand management; Seasonal management,826.57,0.403,499.5,39.1,-0.1969,0.323,4.65";
        const string rowStationB = "Station B,13.1,80.3,Moderate,0.458,0.02,1,30% reduction,Urban demand management; Seasonal management,826.57,0.403,499.5,39.1,-0.1969,0.323,4.65";
        return header + "\n" + rowAlwarpet + "\n" + rowStationB + "\n";
    }

    public static string CreateStationMatrix(TempDirectory directory) =>
        directory.CreateFile("stations.csv", StationMatrixCsv());

    public static string ObservationsCsv() => "x,y,t,h\n1,2,3,4\n1,2,3,6\n2,3,4,5\n";
}
