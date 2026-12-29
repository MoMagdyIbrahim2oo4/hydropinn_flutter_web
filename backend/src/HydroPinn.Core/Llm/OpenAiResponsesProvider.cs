using System.Text.Json;
using HydroPinn.Core.Rag;

namespace HydroPinn.Core.Llm;

/// <summary>Optional OpenAI Responses API provider using only server-side environment secrets.</summary>
public sealed class OpenAiResponsesProvider : ILlmProvider
{
    private const string Endpoint = "https://api.openai.com/v1/responses";

    private readonly string _apiKey;
    private readonly string _model;
    private readonly HttpClient _httpClient;

    public OpenAiResponsesProvider(string? apiKey = null, string? model = null, HttpClient? httpClient = null)
    {
        _apiKey = string.IsNullOrEmpty(apiKey) ? Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? string.Empty : apiKey;
        _model = string.IsNullOrEmpty(model)
            ? Environment.GetEnvironmentVariable("HYDROPINN_LLM_MODEL") ?? "gpt-6-astra"
            : model;
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
    }

    public bool Enabled => !string.IsNullOrEmpty(_apiKey);

    public async Task<string> AnswerAsync(string question, IReadOnlyList<RetrievedSource> evidence, CancellationToken cancellationToken = default)
    {
        if (!Enabled)
        {
            throw new LlmUnavailableException("OPENAI_API_KEY is not configured");
        }

        if (evidence.Count == 0)
        {
            throw new LlmUnavailableException("No retrieved evidence; refusing an ungrounded answer");
        }

        var payload = new Dictionary<string, object?>
        {
            ["model"] = _model,
            ["instructions"] = LlmPrompts.OpenAiInstructions,
            ["input"] = LlmPrompts.EvidenceQuestion(evidence, question),
            ["max_output_tokens"] = 700,
        };

        JsonDocument document;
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
            document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or OperationCanceledException or JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException or FormatException)
        {
            throw new LlmUnavailableException("LLM provider request failed", ex);
        }

        using (document)
        {
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("error", out var error) &&
                error.ValueKind is not (JsonValueKind.Null or JsonValueKind.False or JsonValueKind.Undefined))
            {
                throw new LlmUnavailableException("LLM provider returned an error");
            }

            var answer = document.RootElement.ValueKind == JsonValueKind.Object
                ? ResponsesOutput.ExtractText(document.RootElement)
                : string.Empty;
            if (answer.Length == 0)
            {
                throw new LlmUnavailableException("LLM provider returned no text");
            }

            return answer;
        }
    }
}
