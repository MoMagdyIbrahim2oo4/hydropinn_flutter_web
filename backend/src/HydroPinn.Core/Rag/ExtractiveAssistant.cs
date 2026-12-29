using System.Text.RegularExpressions;

namespace HydroPinn.Core.Rag;

/// <summary>
/// Offline source excerpts. No model, network, or generated scientific claims.
/// Port of ai_backend/extractive_assistant.py.
/// </summary>
public static class ExtractiveAssistant
{
    private static readonly Regex SentenceSplit = new(@"(?<=[.!؟])\s+|\n+", RegexOptions.Compiled);
    private static readonly Regex ArabicScript = new(@"[\u0600-\u06ff]", RegexOptions.Compiled);

    private sealed record Passage(bool LanguageMatch, int Overlap, double Score, string Text, string SourceId, int Order);

    public static string? ExtractAnswer(string question, IReadOnlyList<RetrievedSource> evidence)
    {
        var terms = KnowledgeBase.Tokenize(question)
            .Where(token => !KnowledgeBase.StopWords.Contains(token))
            .ToHashSet(StringComparer.Ordinal);
        if (terms.Count == 0)
        {
            return null;
        }

        var arabicQuery = ArabicScript.IsMatch(question);
        var passages = new List<Passage>();
        var order = 0;
        foreach (var document in evidence)
        {
            foreach (var text in SentenceSplit.Split(document.Text))
            {
                var tokens = KnowledgeBase.Tokenize(text)
                    .Where(token => !KnowledgeBase.StopWords.Contains(token))
                    .ToHashSet(StringComparer.Ordinal);
                var overlap = terms.Count(tokens.Contains);
                if (overlap == 0)
                {
                    continue;
                }

                var arabicText = ArabicScript.IsMatch(text);
                passages.Add(new Passage(arabicQuery == arabicText, overlap, document.Score, text, document.Id, order++));
            }
        }

        if (passages.Count == 0)
        {
            return null;
        }

        var ordered = passages
            .OrderByDescending(p => p.LanguageMatch)
            .ThenByDescending(p => p.Overlap)
            .ThenByDescending(p => p.Score)
            .ThenBy(p => p.Order);

        var selected = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var passage in ordered)
        {
            if (!passage.LanguageMatch || seen.Contains(passage.SourceId))
            {
                continue;
            }

            selected.Add($"{passage.Text} [{passage.SourceId}]");
            seen.Add(passage.SourceId);
            if (selected.Count == 2)
            {
                break;
            }
        }

        return selected.Count > 0 ? string.Join("\n\n", selected) : null;
    }
}
