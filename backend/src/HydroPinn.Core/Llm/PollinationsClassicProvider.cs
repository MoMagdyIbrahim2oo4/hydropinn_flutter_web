using System.Text.Json;
using HydroPinn.Core.Rag;

namespace HydroPinn.Core.Llm;

/// <summary>Free, rate-limited public generation. Explicit opt-in sends prompts externally.</summary>
public sealed class PollinationsClassicProvider : ILlmProvider
{
    private const string Endpoint = "https://text.pollinations.ai/openai";

    private readonly HttpClient _httpClient;

    public PollinationsClassicProvider(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    }

    public bool Enabled => true;

    public async Task<string> AnswerAsync(string question, IReadOnlyList<RetrievedSource> evidence, CancellationToken cancellationToken = default)
    {
        if (evidence.Count == 0)
        {
            throw new LlmUnavailableException("No evidence available");
        }

        var payload = new Dictionary<string, object?>
        {
            ["model"] = "openai",
            ["stream"] = false,
            ["messages"] = new[]
            {
                new Dictionary<string, object?> { ["role"] = "system", ["content"] = LlmPrompts.Grounding },
                new Dictionary<string, object?> { ["role"] = "user", ["content"] = LlmPrompts.EvidenceQuestion(evidence, question) },
            },
        };

        string answer;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
            {
                Content = LlmPrompts.JsonBody(payload),
            };
            request.Headers.TryAddWithoutValidation("User-Agent", "HydroPINN/1.0");
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            var content = document.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content");
            if (content.ValueKind != JsonValueKind.String)
            {
                throw new InvalidOperationException("Free generation service returned non-text content");
            }

            answer = (content.GetString() ?? string.Empty).Trim();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException or FormatException)
        {
            throw new LlmUnavailableException("Free generation service unavailable or rate limited", ex);
        }

        if (answer.Length == 0)
        {
            throw new LlmUnavailableException("Free generation service returned no text");
        }

        return answer;
    }
}
