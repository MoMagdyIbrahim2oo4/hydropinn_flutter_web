using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace HydroPinn.Core.Rag;

public sealed record KnowledgeDocument
{
    [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;
    [JsonPropertyName("title")] public string Title { get; init; } = string.Empty;
    [JsonPropertyName("publisher")] public string Publisher { get; init; } = string.Empty;
    [JsonPropertyName("published")] public string Published { get; init; } = string.Empty;
    [JsonPropertyName("source_url")] public string SourceUrl { get; init; } = string.Empty;
    [JsonPropertyName("text")] public string Text { get; init; } = string.Empty;

    internal string[] Tokens { get; set; } = Array.Empty<string>();
}

public sealed record RetrievedSource(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("publisher")] string Publisher,
    [property: JsonPropertyName("source_url")] string SourceUrl,
    [property: JsonPropertyName("published")] string Published,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("score")] double Score);

/// <summary>
/// Small deterministic BM25 retriever over the curated, source-attributed corpus.
/// Port of ai_backend/rag_service.py.
/// </summary>
public sealed class KnowledgeBase
{
    public static readonly Regex TokenRegex = new(@"[\w-]+", RegexOptions.Compiled);

    public static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "a", "an", "and", "are", "as", "at", "be", "by", "for", "from", "how",
        "in", "is", "it", "of", "on", "or", "the", "this", "to", "what", "when",
        "where", "which", "who", "why", "with",
        "إلى", "الى", "على", "عن", "في", "ما", "ماذا", "من", "هذا", "هذه", "هل", "و",
    };

    private readonly List<KnowledgeDocument> _documents;
    private readonly double _avgdl;
    private readonly Dictionary<string, int> _df;

    public IReadOnlyList<KnowledgeDocument> Documents => _documents;
    public bool IsEmpty => _documents.Count == 0;

    public KnowledgeBase(IEnumerable<string> paths)
    {
        var pathList = paths.ToList();
        _documents = new List<KnowledgeDocument>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in pathList)
        {
            foreach (var line in File.ReadAllLines(path))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                KnowledgeDocument? document;
                try
                {
                    document = JsonSerializer.Deserialize<KnowledgeDocument>(line);
                }
                catch (JsonException ex)
                {
                    throw new InvalidOperationException($"Invalid knowledge document in {path}: {ex.Message}", ex);
                }

                if (document is null)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(document.Id) ||
                    string.IsNullOrEmpty(document.Title) ||
                    string.IsNullOrEmpty(document.SourceUrl) ||
                    string.IsNullOrEmpty(document.Publisher) ||
                    string.IsNullOrEmpty(document.Text))
                {
                    throw new InvalidOperationException("Each knowledge document requires source attribution and text");
                }

                if (!ids.Add(document.Id))
                {
                    throw new InvalidOperationException("Knowledge document IDs must be unique");
                }

                document.Tokens = Tokenize(document.Title + " " + document.Text);
                _documents.Add(document);
            }
        }

        if (_documents.Count == 0)
        {
            throw new InvalidOperationException("Knowledge corpus is empty");
        }

        _avgdl = _documents.Sum(d => (double)d.Tokens.Length) / _documents.Count;
        _df = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var document in _documents)
        {
            foreach (var token in document.Tokens.Distinct(StringComparer.Ordinal))
            {
                _df[token] = _df.TryGetValue(token, out var count) ? count + 1 : 1;
            }
        }
    }

    public static KnowledgeBase FromDirectory(string directory)
    {
        var files = new[]
        {
            Path.Combine(directory, "cgwb_groundwater.jsonl"),
            Path.Combine(directory, "egypt_groundwater.jsonl"),
        };
        return new KnowledgeBase(files);
    }

    internal static string[] Tokenize(string text) =>
        TokenRegex.Matches(text.ToLowerInvariant()).Select(match => match.Value).ToArray();

    public IReadOnlyList<RetrievedSource> Retrieve(string query, int limit = 4)
    {
        var terms = Tokenize(query).Where(token => !StopWords.Contains(token)).ToList();
        if (terms.Count == 0)
        {
            return Array.Empty<RetrievedSource>();
        }

        var distinctTerms = terms.Distinct(StringComparer.Ordinal).ToList();
        var n = _documents.Count;
        var scored = new List<(double Score, KnowledgeDocument Document)>();
        foreach (var document in _documents)
        {
            var frequencies = distinctTerms.ToDictionary(
                term => term,
                term => document.Tokens.Count(token => string.Equals(token, term, StringComparison.Ordinal)),
                StringComparer.Ordinal);
            double score = 0;
            foreach (var term in terms)
            {
                var tf = frequencies.GetValueOrDefault(term);
                if (tf == 0)
                {
                    continue;
                }

                var df = _df.GetValueOrDefault(term);
                var idf = Math.Log(1 + (n - df + 0.5) / (df + 0.5));
                score += idf * tf * 2.2 / (tf + 1.2 * (0.25 + 0.75 * document.Tokens.Length / _avgdl));
            }

            if (score > 0)
            {
                scored.Add((score, document));
            }
        }

        scored.Sort((left, right) =>
        {
            var byScore = right.Score.CompareTo(left.Score);
            return byScore != 0 ? byScore : string.CompareOrdinal(left.Document.Id, right.Document.Id);
        });

        var take = Math.Max(1, Math.Min(limit, 8));
        return scored
            .Take(take)
            .Select(item => new RetrievedSource(
                item.Document.Id,
                item.Document.Title,
                item.Document.Publisher,
                item.Document.SourceUrl,
                item.Document.Published,
                item.Document.Text,
                Math.Round(item.Score, 4, MidpointRounding.ToEven)))
            .ToList();
    }
}
