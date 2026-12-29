using System.Text.Json;
using HydroPinn.Core.Rag;

namespace HydroPinn.Core.Llm;

/// <summary>OpenAI-compatible local chat-completions endpoint. Port of LocalLlamaProvider.</summary>
public sealed class LocalLlamaProvider : ILlmProvider
{
    private readonly string _url;
    private readonly HttpClient _httpClient;

    public LocalLlamaProvider(string? url = null, HttpClient? httpClient = null)
    {
        var resolved = string.IsNullOrEmpty(url) ? Environment.GetEnvironmentVariable("HYDROPINN_LOCAL_LLM_URL") ?? string.Empty : url;
        _url = resolved.TrimEnd('/');
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
    }

    public bool Enabled => !string.IsNullOrEmpty(_url);

    public async Task<string> AnswerAsync(string question, IReadOnlyList<RetrievedSource> evidence, CancellationToken cancellationToken = default)
    {
        if (!Enabled || evidence.Count == 0)
        {
            throw new LlmUnavailableException("Local LLM or evidence unavailable");
        }

        var payload = new Dictionary<string, object?>
        {
            ["model"] = "hydropinn-local",
            ["temperature"] = 0.1,
            ["max_tokens"] = 500,
            ["messages"] = new[]
            {
                new Dictionary<string, object?> { ["role"] = "system", ["content"] = LlmPrompts.Grounding },
                new Dictionary<string, object?> { ["role"] = "user", ["content"] = LlmPrompts.EvidenceQuestion(evidence, question) },
            },
        };

        string answer;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _url + "/v1/chat/completions")
            {
                Content = LlmPrompts.JsonBody(payload),
            };
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            var content = document.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content");
            if (content.ValueKind != JsonValueKind.String)
            {
                throw new InvalidOperationException("Local LLM returned non-text content");
            }

            answer = (content.GetString() ?? string.Empty).Trim();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException or FormatException)
        {
            throw new LlmUnavailableException("Local LLM request failed", ex);
        }

        if (answer.Length == 0)
        {
            throw new LlmUnavailableException("Local LLM returned no text");
        }

        return answer;
    }
}
