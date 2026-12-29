using System.Text.Json;
using HydroPinn.Core.Rag;

namespace HydroPinn.Core.Llm;

/// <summary>xAI Responses API. Credentials stay on the backend. Port of GrokResponsesProvider.</summary>
public sealed class GrokResponsesProvider : ILlmProvider
{
    private const string Endpoint = "https://api.x.ai/v1/responses";

    private readonly string _apiKey;
    private readonly string _model;
    private readonly HttpClient _httpClient;

    public GrokResponsesProvider(string? apiKey = null, string? model = null, HttpClient? httpClient = null)
    {
        _apiKey = string.IsNullOrEmpty(apiKey) ? Environment.GetEnvironmentVariable("XAI_API_KEY") ?? string.Empty : apiKey;
        _model = string.IsNullOrEmpty(model)
            ? Environment.GetEnvironmentVariable("HYDROPINN_XAI_MODEL") ?? "grok-4.7"
            : model;
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    }

    public bool Enabled => !string.IsNullOrEmpty(_apiKey);

    public async Task<string> AnswerAsync(string question, IReadOnlyList<RetrievedSource> evidence, CancellationToken cancellationToken = default)
    {
        if (!Enabled || evidence.Count == 0)
        {
            throw new LlmUnavailableException("Grok key or evidence unavailable");
        }

        var payload = new Dictionary<string, object?>
        {
            ["model"] = _model,
            ["instructions"] = LlmPrompts.Grounding,
            ["input"] = LlmPrompts.EvidenceQuestion(evidence, question),
            ["max_output_tokens"] = 700,
        };

        string answer;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
            {
                Content = LlmPrompts.JsonBody(payload),
            };
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {_apiKey}");
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            answer = ResponsesOutput.ExtractText(document.RootElement);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException or FormatException)
        {
            throw new LlmUnavailableException("Grok request failed", ex);
        }

        if (answer.Length == 0)
        {
            throw new LlmUnavailableException("Grok returned no text");
        }

        return answer;
    }
}

internal static class ResponsesOutput
{
    /// <summary>Reads text from the OpenAI/xAI Responses API output items.</summary>
    public static string ExtractText(JsonElement root)
    {
        if (!root.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array)
        {
            return string.Empty;
        }

        var texts = new List<string>();
        foreach (var item in output.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object ||
                !item.TryGetProperty("type", out var itemType) ||
                itemType.ValueKind != JsonValueKind.String ||
                itemType.GetString() != "message")
            {
                continue;
            }

            if (!item.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var part in content.EnumerateArray())
            {
                if (part.ValueKind == JsonValueKind.Object &&
                    part.TryGetProperty("type", out var partType) &&
                    partType.ValueKind == JsonValueKind.String &&
                    partType.GetString() == "output_text" &&
                    part.TryGetProperty("text", out var text) &&
                    text.ValueKind == JsonValueKind.String)
                {
                    var value = text.GetString();
                    if (!string.IsNullOrEmpty(value))
                    {
                        texts.Add(value);
                    }
                }
            }
        }

        return string.Join("\n", texts).Trim();
    }
}
