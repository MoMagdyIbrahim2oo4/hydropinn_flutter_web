using System.Text;
using System.Text.Json;
using HydroPinn.Core.Rag;

namespace HydroPinn.Core.Llm;

public sealed class LlmUnavailableException : Exception
{
    public LlmUnavailableException(string message) : base(message)
    {
    }

    public LlmUnavailableException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

/// <summary>Optional server-side LLM generation. Keys never leave the backend process.</summary>
public interface ILlmProvider
{
    bool Enabled { get; }

    Task<string> AnswerAsync(string question, IReadOnlyList<RetrievedSource> evidence, CancellationToken cancellationToken = default);
}

public static class LlmPrompts
{
    public const string Grounding =
        "Answer only using the supplied evidence. Distinguish source statements from inference. " +
        "If evidence is insufficient, say so. Do not invent aquifer parameters, predictions, units " +
        "or risk thresholds, or give site-specific pumping recommendations. " +
        "Cite the supplied source IDs in square brackets. Answer in the user's language.";

    public const string OpenAiInstructions =
        "Answer only from the supplied evidence. Clearly distinguish source statements from inference. " +
        "If evidence is insufficient, say so. Do not make site-specific pumping recommendations or invent " +
        "aquifer parameters, predictions, units, or risk thresholds. Cite source IDs like [CGWB-CHENNAI-2017].";

    public static string EvidencePrompt(IReadOnlyList<RetrievedSource> evidence) =>
        string.Join("\n\n", evidence.Select(d =>
            $"[{d.Id}] {d.Title} ({d.Publisher}, {d.Published})\n{d.Text}\nSource: {d.SourceUrl}"));

    public static string EvidenceQuestion(IReadOnlyList<RetrievedSource> evidence, string question) =>
        $"Evidence:\n{EvidencePrompt(evidence)}\n\nQuestion: {question}";

    public static StringContent JsonBody(object payload) =>
        new(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
}
