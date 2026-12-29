using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using HydroPinn.Core.Common;

namespace HydroPinn.Core.Data;

/// <summary>
/// Read-only data quality validation and leakage-safe split utilities.
/// Port of ai_backend/data_pipeline.py. No rows are removed, aggregated or rewritten.
/// </summary>
public static class DataPipeline
{
    private static readonly string[] RequiredColumns = { "x", "y", "t", "h" };

    private static readonly JsonSerializerOptions OutputJsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static (List<string> Header, Dictionary<string, int> Index, List<List<string>> Rows) ReadCsv(string path)
    {
        string text;
        using (var reader = new StreamReader(path, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true), detectEncodingFromByteOrderMarks: true))
        {
            text = reader.ReadToEnd();
        }

        var parsed = CsvParser.Parse(text);
        if (parsed.Count == 0)
        {
            throw new ArgumentException("Expected columns x,y,t,h");
        }

        var header = parsed[0];
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < header.Count; i++)
        {
            index.TryAdd(header[i], i);
        }

        if (!RequiredColumns.All(index.ContainsKey))
        {
            throw new ArgumentException("Expected columns x,y,t,h");
        }

        return (header, index, parsed.Skip(1).ToList());
    }

    private static string? Field(List<string> row, Dictionary<string, int> index, string column) =>
        index.TryGetValue(column, out var position) && position < row.Count ? row[position] : null;

    private static bool TryParseFinite(string? raw, out double value)
    {
        if (raw is not null &&
            double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
            double.IsFinite(value))
        {
            return true;
        }

        value = 0;
        return false;
    }

    private static double ParseFiniteOrThrow(string? raw, int index)
    {
        if (!TryParseFinite(raw, out var value))
        {
            if (raw is not null && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && !double.IsFinite(parsed))
            {
                throw new ArgumentException($"Non-finite row at zero-based index {index}");
            }

            throw new ArgumentException($"could not convert string to float at zero-based index {index}");
        }

        return value;
    }

    private static double? Quantile(List<double> ordered, double fraction)
    {
        if (ordered.Count == 0)
        {
            return null;
        }

        var position = fraction * (ordered.Count - 1);
        var lower = (int)position;
        var upper = Math.Min(lower + 1, ordered.Count - 1);
        return ordered[lower] + (ordered[upper] - ordered[lower]) * (position - lower);
    }

    private static double Mean(IReadOnlyList<double> values) => values.Average();

    private static double? SampleStdDev(IReadOnlyList<double> values)
    {
        if (values.Count <= 1)
        {
            return null;
        }

        var mean = Mean(values);
        var sumSquares = 0.0;
        foreach (var value in values)
        {
            var delta = value - mean;
            sumSquares += delta * delta;
        }

        return Math.Sqrt(sumSquares / (values.Count - 1));
    }

    private static double Median(IReadOnlyList<double> values)
    {
        var ordered = values.OrderBy(v => v).ToList();
        var mid = ordered.Count / 2;
        return ordered.Count % 2 == 1 ? ordered[mid] : (ordered[mid - 1] + ordered[mid]) / 2.0;
    }

    public static Dictionary<string, object?> ValidateObservations(string path)
    {
        var (_, index, rawRows) = ReadCsv(path);
        var rows = new List<Dictionary<string, double>>();
        var errors = new List<Dictionary<string, object?>>();
        for (var i = 0; i < rawRows.Count; i++)
        {
            var line = i + 2;
            var rawRow = rawRows[i];
            var item = new Dictionary<string, double>(StringComparer.Ordinal);
            var failed = false;
            foreach (var column in RequiredColumns)
            {
                var raw = Field(rawRow, index, column);
                if (!TryParseFinite(raw, out var value))
                {
                    string message;
                    if (raw is not null && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && !double.IsFinite(parsed))
                    {
                        message = "non-finite numeric value";
                    }
                    else
                    {
                        message = raw is null
                            ? $"missing value for column {column}"
                            : $"could not convert string to float: '{raw}'";
                    }

                    errors.Add(new Dictionary<string, object?> { ["line"] = line, ["error"] = message });
                    failed = true;
                    break;
                }

                item[column] = value;
            }

            if (!failed)
            {
                rows.Add(item);
            }
        }

        var grouped = new Dictionary<(double X, double Y, double T), List<double>>();
        var groupOrder = new List<(double X, double Y, double T)>();
        var byCoordinate = new Dictionary<(double X, double Y), List<double>>();
        var byTime = new Dictionary<double, HashSet<(double X, double Y)>>();
        foreach (var row in rows)
        {
            var tuple = (row["x"], row["y"], row["t"]);
            if (!grouped.TryGetValue(tuple, out var heads))
            {
                heads = new List<double>();
                grouped[tuple] = heads;
                groupOrder.Add(tuple);
            }

            heads.Add(row["h"]);

            var coordinate = (row["x"], row["y"]);
            if (!byCoordinate.TryGetValue(coordinate, out var coordinateTimes))
            {
                coordinateTimes = new List<double>();
                byCoordinate[coordinate] = coordinateTimes;
            }

            coordinateTimes.Add(row["t"]);

            if (!byTime.TryGetValue(row["t"], out var timeCoordinates))
            {
                timeCoordinates = new HashSet<(double, double)>();
                byTime[row["t"]] = timeCoordinates;
            }

            timeCoordinates.Add(coordinate);
        }

        var duplicates = new List<Dictionary<string, object?>>();
        foreach (var key in groupOrder)
        {
            var values = grouped[key];
            if (values.Count > 1)
            {
                duplicates.Add(new Dictionary<string, object?>
                {
                    ["x"] = key.X,
                    ["y"] = key.Y,
                    ["t"] = key.T,
                    ["count"] = values.Count,
                    ["headValues"] = values,
                    ["headRange"] = values.Max() - values.Min(),
                    ["disposition"] = "review_required_no_automatic_drop_or_aggregation",
                });
            }
        }

        var columns = RequiredColumns.ToDictionary(
            key => key,
            key => rows.Select(row => row[key]).ToList(),
            StringComparer.Ordinal);

        var ranges = new Dictionary<string, object?>(StringComparer.Ordinal);
        var descriptive = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var key in RequiredColumns)
        {
            var values = columns[key];
            if (values.Count > 0)
            {
                ranges[key] = new Dictionary<string, object?>
                {
                    ["min"] = values.Min(),
                    ["max"] = values.Max(),
                };
            }

            var ordered = values.OrderBy(v => v).ToList();
            descriptive[key] = new Dictionary<string, object?>
            {
                ["mean"] = values.Count > 0 ? Mean(values) : null,
                ["sampleStdDev"] = values.Count > 1 ? SampleStdDev(values) : null,
                ["p25"] = Quantile(ordered, 0.25),
                ["median"] = Quantile(ordered, 0.5),
                ["p75"] = Quantile(ordered, 0.75),
            };
        }

        var correlations = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (rows.Count > 1)
        {
            var names = RequiredColumns.OrderBy(name => name, StringComparer.Ordinal).ToList();
            var means = names.ToDictionary(name => name, name => Mean(columns[name]), StringComparer.Ordinal);
            var stds = names.ToDictionary(name => name, name => SampleStdDev(columns[name]) ?? 0.0, StringComparer.Ordinal);
            foreach (var left in names)
            {
                var row = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (var right in names)
                {
                    if (stds[left] == 0 || stds[right] == 0)
                    {
                        row[right] = null;
                    }
                    else
                    {
                        var sum = 0.0;
                        for (var i = 0; i < rows.Count; i++)
                        {
                            sum += (columns[left][i] - means[left]) * (columns[right][i] - means[right]);
                        }

                        row[right] = sum / ((rows.Count - 1) * stds[left] * stds[right]);
                    }
                }

                correlations[left] = row;
            }
        }

        var uniqueTimes = byTime.Keys.OrderBy(t => t).ToList();
        var timeGaps = new List<double>();
        for (var i = 0; i + 1 < uniqueTimes.Count; i++)
        {
            timeGaps.Add(uniqueTimes[i + 1] - uniqueTimes[i]);
        }

        var coordinateCounts = byCoordinate.Values.Select(times => times.Distinct().Count()).ToList();
        var timeCounts = byTime.Values.Select(coords => coords.Count).ToList();
        var observedTuples = grouped.Count;
        var fullRectangleSize = byCoordinate.Count * uniqueTimes.Count;

        var hValues = columns["h"];
        var hSorted = hValues.OrderBy(v => v).ToList();
        double? q1 = null, q3 = null, iqr = null, tukeyLow = null, tukeyHigh = null;
        var statisticalOutlierRows = new List<int>();
        if (hSorted.Count > 0)
        {
            var q1Pos = 0.25 * (hSorted.Count - 1);
            var q3Pos = 0.75 * (hSorted.Count - 1);
            var q1Lower = (int)q1Pos;
            var q3Lower = (int)q3Pos;
            q1 = hSorted[q1Lower] + (hSorted[Math.Min(q1Lower + 1, hSorted.Count - 1)] - hSorted[q1Lower]) * (q1Pos - q1Lower);
            q3 = hSorted[q3Lower] + (hSorted[Math.Min(q3Lower + 1, hSorted.Count - 1)] - hSorted[q3Lower]) * (q3Pos - q3Lower);
            iqr = q3 - q1;
            tukeyLow = q1 - 1.5 * iqr;
            tukeyHigh = q3 + 1.5 * iqr;
            for (var i = 0; i < rows.Count; i++)
            {
                if (rows[i]["h"] < tukeyLow || rows[i]["h"] > tukeyHigh)
                {
                    statisticalOutlierRows.Add(i);
                }
            }
        }

        var columnsList = RequiredColumns.OrderBy(name => name, StringComparer.Ordinal).ToList();

        return new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["source"] = Path.GetFileName(path),
            ["rowCount"] = rows.Count + errors.Count,
            ["validRowCount"] = rows.Count,
            ["invalidRows"] = errors,
            ["columns"] = columnsList,
            ["ranges"] = ranges,
            ["descriptiveStatistics"] = descriptive,
            ["pearsonCorrelation"] = correlations,
            ["uniqueCoordinatePairs"] = byCoordinate.Count,
            ["uniqueTimes"] = uniqueTimes.Count,
            ["uniqueXValues"] = rows.Select(r => r["x"]).Distinct().Count(),
            ["uniqueYValues"] = rows.Select(r => r["y"]).Distinct().Count(),
            ["spatiotemporalCoverage"] = new Dictionary<string, object?>
            {
                ["observedUniqueCoordinateTimeTuples"] = observedTuples,
                ["coordinateTimesRectangleSize"] = fullRectangleSize,
                ["fractionOfCoordinateTimeRectangleObserved"] = fullRectangleSize != 0 ? (double)observedTuples / fullRectangleSize : null,
                ["distinctTimesPerCoordinate"] = coordinateCounts.Count > 0
                    ? new Dictionary<string, object?>
                    {
                        ["min"] = coordinateCounts.Min(),
                        ["median"] = Median(coordinateCounts.Select(c => (double)c).ToList()),
                        ["max"] = coordinateCounts.Max(),
                    }
                    : new Dictionary<string, object?>(),
                ["distinctCoordinatesPerTime"] = timeCounts.Count > 0
                    ? new Dictionary<string, object?>
                    {
                        ["min"] = timeCounts.Min(),
                        ["median"] = Median(timeCounts.Select(c => (double)c).ToList()),
                        ["max"] = timeCounts.Max(),
                    }
                    : new Dictionary<string, object?>(),
                ["globalTimeGapQuantiles"] = timeGaps.Count > 0
                    ? new Dictionary<string, object?>
                    {
                        ["min"] = timeGaps.Min(),
                        ["median"] = Median(timeGaps),
                        ["max"] = timeGaps.Max(),
                    }
                    : new Dictionary<string, object?>(),
            },
            ["headStatisticalOutlierScreen"] = new Dictionary<string, object?>
            {
                ["method"] = "Tukey_1.5_IQR_on_raw_h_values",
                ["candidateCount"] = statisticalOutlierRows.Count,
                ["candidateRowIndicesZeroBased"] = statisticalOutlierRows,
                ["iqrBoundsInUnspecifiedSourceUnit"] = new object?[] { tukeyLow, tukeyHigh },
                ["disposition"] = "review_candidates_only_no_rows_removed",
            },
            ["duplicateTupleGroupCount"] = duplicates.Count,
            ["rowsInDuplicateGroups"] = duplicates.Sum(d => (int)d["count"]!),
            ["extraRowsBeyondFirstPerTuple"] = duplicates.Sum(d => (int)d["count"]! - 1),
            ["duplicateGroups"] = duplicates,
            ["scientificMetadataStatus"] = "not_provided_units_crs_datum_and_measurement_provenance_unknown",
            ["cleanDatasetCreated"] = false,
        };
    }

    private static List<(double X, double Y, double T, double H)> ReadNumericRows(string path)
    {
        var (_, index, rawRows) = ReadCsv(path);
        var rows = new List<(double X, double Y, double T, double H)>();
        for (var i = 0; i < rawRows.Count; i++)
        {
            var rawRow = rawRows[i];
            var x = ParseFiniteOrThrow(Field(rawRow, index, "x"), i);
            var y = ParseFiniteOrThrow(Field(rawRow, index, "y"), i);
            var t = ParseFiniteOrThrow(Field(rawRow, index, "t"), i);
            var h = ParseFiniteOrThrow(Field(rawRow, index, "h"), i);
            rows.Add((x, y, t, h));
        }

        return rows;
    }

    private static void ValidateProportions(double train, double validation)
    {
        if (!(train > 0 && train < 1) || !(validation > 0 && validation < 1) || train + validation >= 1)
        {
            throw new ArgumentException("train and validation proportions must be positive and sum to less than one");
        }
    }

    public static Dictionary<string, object?> SpatialGroupSplit(string path, int seed = 42, double train = 0.7, double validation = 0.15)
    {
        ValidateProportions(train, validation);
        var rows = ReadNumericRows(path);
        var groups = new Dictionary<(double X, double Y), List<int>>();
        for (var i = 0; i < rows.Count; i++)
        {
            var key = (rows[i].X, rows[i].Y);
            if (!groups.TryGetValue(key, out var indices))
            {
                indices = new List<int>();
                groups[key] = indices;
            }

            indices.Add(i);
        }

        var keys = groups.Keys.ToList();
        keys.Sort((left, right) =>
        {
            var byX = left.X.CompareTo(right.X);
            return byX != 0 ? byX : left.Y.CompareTo(right.Y);
        });

        // Deterministic Fisher-Yates shuffle, seeded for reproducible splits.
        var random = new Random(seed);
        for (var i = keys.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (keys[i], keys[j]) = (keys[j], keys[i]);
        }

        var nTrain = Math.Max(1, (int)(keys.Count * train));
        var nValidation = Math.Max(1, (int)(keys.Count * validation));
        if (nTrain + nValidation >= keys.Count)
        {
            nValidation = Math.Max(1, keys.Count - nTrain - 1);
        }

        var partitioned = new Dictionary<string, List<(double X, double Y)>>
        {
            ["train"] = keys.Take(nTrain).ToList(),
            ["validation"] = keys.Skip(nTrain).Take(nValidation).ToList(),
            ["test"] = keys.Skip(nTrain + nValidation).ToList(),
        };

        var byName = new Dictionary<string, List<int>>();
        var groupCounts = new Dictionary<string, int>();
        foreach (var name in new[] { "train", "validation", "test" })
        {
            var part = partitioned[name];
            groupCounts[name] = part.Count;
            byName[name] = part.SelectMany(key => groups[key]).ToList();
        }

        var groupNames = partitioned.ToDictionary(pair => pair.Key, pair => pair.Value.ToHashSet());
        var overlap = (groupNames["train"].Overlaps(groupNames["validation"])) ||
                      (groupNames["train"].Overlaps(groupNames["test"])) ||
                      (groupNames["validation"].Overlaps(groupNames["test"]));

        return new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["seed"] = seed,
            ["strategy"] = "spatial_group_holdout_by_exact_coordinate_pair",
            ["claimSupported"] = "generalization_to_exact_coordinate_groups_held_out; nearby_spatial_leakage_not_excluded; not_future_time_forecasting",
            ["groupCounts"] = groupCounts,
            ["rowCounts"] = byName.ToDictionary(pair => pair.Key, pair => pair.Value.Count),
            ["rowIndices"] = byName,
            ["groupOverlap"] = overlap,
        };
    }

    public static Dictionary<string, object?> TemporalBlockSplit(string path, double train = 0.7, double validation = 0.15)
    {
        ValidateProportions(train, validation);
        var rows = ReadNumericRows(path);
        var times = rows.Select(row => row.T).Distinct().OrderBy(t => t).ToList();
        if (times.Count < 3)
        {
            throw new ArgumentException("At least three distinct time values are needed");
        }

        var nTrain = Math.Max(1, (int)(times.Count * train));
        var nValidation = Math.Max(1, (int)(times.Count * validation));
        if (nTrain + nValidation >= times.Count)
        {
            nValidation = Math.Max(1, times.Count - nTrain - 1);
        }

        var trainTimes = times.Take(nTrain).ToHashSet();
        var validationTimes = times.Skip(nTrain).Take(nValidation).ToHashSet();
        var testTimes = times.Skip(nTrain + nValidation).ToHashSet();
        var partitions = new Dictionary<string, List<int>>
        {
            ["train"] = new(),
            ["validation"] = new(),
            ["test"] = new(),
        };
        for (var i = 0; i < rows.Count; i++)
        {
            var t = rows[i].T;
            if (trainTimes.Contains(t))
            {
                partitions["train"].Add(i);
            }
            else if (validationTimes.Contains(t))
            {
                partitions["validation"].Add(i);
            }
            else
            {
                partitions["test"].Add(i);
            }
        }

        return new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["strategy"] = "chronological_holdout_by_unique_time_value",
            ["claimSupported"] = "future_time_at_observed_spatial_domain_only; not_unseen_station_generalization",
            ["timeRanges"] = new Dictionary<string, object?>
            {
                ["train"] = new[] { trainTimes.Min(), trainTimes.Max() },
                ["validation"] = new[] { validationTimes.Min(), validationTimes.Max() },
                ["test"] = new[] { testTimes.Min(), testTimes.Max() },
            },
            ["distinctTimeCounts"] = new Dictionary<string, int>
            {
                ["train"] = trainTimes.Count,
                ["validation"] = validationTimes.Count,
                ["test"] = testTimes.Count,
            },
            ["rowCounts"] = partitions.ToDictionary(pair => pair.Key, pair => pair.Value.Count),
            ["rowIndices"] = partitions,
        };
    }

    public static Dictionary<string, object?> FitAffinePreprocessing(string path, IReadOnlyList<int> trainRowIndices)
    {
        if (trainRowIndices is null || trainRowIndices.Count == 0)
        {
            throw new ArgumentException("Training row indices are required");
        }

        var trainIndices = trainRowIndices.ToHashSet();
        var values = new Dictionary<string, List<double>>
        {
            ["x"] = new(),
            ["y"] = new(),
            ["t"] = new(),
            ["h"] = new(),
        };

        var (_, index, rawRows) = ReadCsv(path);
        for (var i = 0; i < rawRows.Count; i++)
        {
            if (!trainIndices.Contains(i))
            {
                continue;
            }

            foreach (var key in values.Keys.ToList())
            {
                values[key].Add(ParseFiniteOrThrow(Field(rawRows[i], index, key), i));
            }
        }

        if (values.Values.Any(items => items.Count == 0))
        {
            throw new ArgumentException("At least one requested training row index is absent");
        }

        var parameters = new Dictionary<string, object?>();
        foreach (var (key, items) in values)
        {
            var minimum = items.Min();
            var maximum = items.Max();
            if (maximum <= minimum)
            {
                throw new ArgumentException($"Cannot fit non-constant affine scaler for {key}");
            }

            parameters[key] = new Dictionary<string, object?>
            {
                ["minimum"] = minimum,
                ["maximum"] = maximum,
                ["targetMinimum"] = -1.0,
                ["targetMaximum"] = 1.0,
                ["fitRows"] = items.Count,
            };
        }

        return new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["fitScope"] = "training_partition_only",
            ["transform"] = "per-column affine map to [-1,1]",
            ["parameters"] = parameters,
            ["scientificUnitsApplied"] = false,
            ["note"] = "Numerical conditioning only; does not establish physical units or make coordinates suitable for PDE derivatives.",
        };
    }

    public static void WriteJson(object? value, string outputPath)
    {
        var fullPath = Path.GetFullPath(outputPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(fullPath, JsonSerializer.Serialize(value, OutputJsonOptions), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
