using System.Text.Json;
using System.Text.RegularExpressions;
using HydroPinn.Core.Rag;

namespace HydroPinn.Core.Llm;

/// <summary>Gemini Developer API with a server-side key. Port of GeminiProvider.</summary>
public sealed class GeminiProvider : ILlmProvider
{
    private static readonly Regex ModelPattern = new(@"^[a-zA-Z0-9._-]+\z", RegexOptions.Compiled);

    private readonly string _apiKey;
    private readonly string _model;
    private readonly HttpClient _httpClient;

    public GeminiProvider(string? apiKey = null, string? model = null, HttpClient? httpClient = null)
    {
        _apiKey = string.IsNullOrEmpty(apiKey) ? Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? string.Empty : apiKey;
        _model = string.IsNullOrEmpty(model)
            ? Environment.GetEnvironmentVariable("HYDROPINN_GEMINI_MODEL") ?? "gemini-2.5-flash"
            : model;
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    }

    public bool Enabled => !string.IsNullOrEmpty(_apiKey);

    public async Task<string> AnswerAsync(string question, IReadOnlyList<RetrievedSource> evidence, CancellationToken cancellationToken = default)
    {
        if (!Enabled || evidence.Count == 0)
        {
            throw new LlmUnavailableException("Gemini key or evidence unavailable");
        }

        if (!ModelPattern.IsMatch(_model))
        {
            throw new LlmUnavailableException("Invalid Gemini model ID");
        }

        var payload = new Dictionary<string, object?>
        {
            ["system_instruction"] = new Dictionary<string, object?>
            {
                ["parts"] = new[] { new Dictionary<string, object?> { ["text"] = LlmPrompts.Grounding } },
            },
            ["contents"] = new[]
            {
                new Dictionary<string, object?>
                {
                    ["role"] = "user",
                    ["parts"] = new[] { new Dictionary<string, object?> { ["text"] = LlmPrompts.EvidenceQuestion(evidence, question) } },
                },
            },
            ["generationConfig"] = new Dictionary<string, object?> { ["maxOutputTokens"] = 700 },
        };

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent";
        string answer;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = LlmPrompts.JsonBody(payload),
            };
            request.Headers.TryAddWithoutValidation("x-goog-api-key", _apiKey);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            var parts = document.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts");
            var texts = new List<string>();
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("text", out var textElement) &&
                    textElement.ValueKind == JsonValueKind.String &&
                    !(part.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True))
                {
                    texts.Add(textElement.GetString() ?? string.Empty);
                }
            }

            answer = string.Join("\n", texts).Trim();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException or FormatException)
        {
            throw new LlmUnavailableException("Gemini request failed", ex);
        }

        if (answer.Length == 0)
        {
            throw new LlmUnavailableException("Gemini returned no text");
        }

        return answer;
    }
}
