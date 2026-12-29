using System.Net;
using System.Text;
using System.Text.Json;
using HydroPinn.Core.Llm;
using HydroPinn.Core.Rag;

namespace HydroPinn.Tests;

public class LlmProviderTests
{
    private static readonly RetrievedSource[] Evidence =
    {
        new("S1", "Water", "Test", "https://example.org", "2025", "Water below ground.", 0.9),
    };

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        public string? LastUrl { get; private set; }
        public string? LastBody { get; private set; }
        public Dictionary<string, string> LastHeaders { get; } = new(StringComparer.OrdinalIgnoreCase);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastUrl = request.RequestUri?.ToString();
            foreach (var header in request.Headers)
            {
                LastHeaders[header.Key] = string.Join(",", header.Value);
            }

            if (request.Content is not null)
            {
                LastBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return _responder(request);
        }
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task GeminiGenerationRequest()
    {
        var handler = new FakeHandler(_ => JsonResponse("""
            {"candidates":[{"content":{"parts":[{"text":"Groundwater [S1]"}]}}]}
            """));
        var provider = new GeminiProvider("test-key", "gemini-2.5-flash", new HttpClient(handler));

        var result = await provider.AnswerAsync("What is groundwater?", Evidence);

        Assert.Equal("Groundwater [S1]", result);
        Assert.Contains(":generateContent", handler.LastUrl);
        Assert.DoesNotContain("test-key", handler.LastUrl);
        Assert.Equal("test-key", handler.LastHeaders["x-goog-api-key"]);
        using var body = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal(700, body.RootElement.GetProperty("generationConfig").GetProperty("maxOutputTokens").GetInt32());
        Assert.Contains("Evidence:", body.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task GeminiMissingKeyIsDisabled()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GEMINI_API_KEY")))
        {
            return;
        }

        var provider = new GeminiProvider();
        Assert.False(provider.Enabled);
        await Assert.ThrowsAsync<LlmUnavailableException>(() => provider.AnswerAsync("Question", Evidence));
    }

    [Fact]
    public async Task GeminiRejectsInvalidModelId()
    {
        var handler = new FakeHandler(_ => JsonResponse("{}"));
        var provider = new GeminiProvider("test-key", "bad model!", new HttpClient(handler));

        await Assert.ThrowsAsync<LlmUnavailableException>(() => provider.AnswerAsync("Question", Evidence));
        Assert.Null(handler.LastUrl);
    }

    [Fact]
    public async Task GeminiMapsProviderErrors()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var provider = new GeminiProvider("test-key", "gemini-2.5-flash", new HttpClient(handler));

        await Assert.ThrowsAsync<LlmUnavailableException>(() => provider.AnswerAsync("Question", Evidence));
    }

    [Fact]
    public async Task GrokRequestAndResponse()
    {
        var handler = new FakeHandler(_ => JsonResponse("""
            {"output":[{"type":"message","content":[{"type":"output_text","text":"Answer [S1]"}]}]}
            """));
        var provider = new GrokResponsesProvider("test-key", "test-model", new HttpClient(handler));

        var answer = await provider.AnswerAsync("Question", Evidence);

        Assert.Equal("Answer [S1]", answer);
        Assert.Equal("https://api.x.ai/v1/responses", handler.LastUrl);
        Assert.Equal("Bearer test-key", handler.LastHeaders["Authorization"]);
        using var body = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal("test-model", body.RootElement.GetProperty("model").GetString());
        Assert.Equal(700, body.RootElement.GetProperty("max_output_tokens").GetInt32());
        await Assert.ThrowsAsync<LlmUnavailableException>(() => provider.AnswerAsync("Question", Array.Empty<RetrievedSource>()));
    }

    [Fact]
    public async Task OpenAiResponsesRequestAndErrors()
    {
        var handler = new FakeHandler(_ => JsonResponse("""
            {"output":[{"type":"message","content":[{"type":"output_text","text":"Part A"},{"type":"output_text","text":"Part B"}]}]}
            """));
        var provider = new OpenAiResponsesProvider("test-key", "test-model", new HttpClient(handler));

        var answer = await provider.AnswerAsync("Question", Evidence);

        Assert.Equal("Part A\nPart B", answer);
        Assert.Equal("https://api.openai.com/v1/responses", handler.LastUrl);
        using (var body = JsonDocument.Parse(handler.LastBody!))
        {
            Assert.Equal("test-model", body.RootElement.GetProperty("model").GetString());
            Assert.Contains("Cite source IDs", body.RootElement.GetProperty("instructions").GetString());
        }

        var errorProvider = new OpenAiResponsesProvider("test-key", "test-model",
            new HttpClient(new FakeHandler(_ => JsonResponse("{\"error\":{\"message\":\"bad\"}}"))));
        await Assert.ThrowsAsync<LlmUnavailableException>(() => errorProvider.AnswerAsync("Question", Evidence));

        var emptyProvider = new OpenAiResponsesProvider("test-key", "test-model",
            new HttpClient(new FakeHandler(_ => JsonResponse("{\"output\":[]}"))));
        await Assert.ThrowsAsync<LlmUnavailableException>(() => emptyProvider.AnswerAsync("Question", Evidence));

        var disabled = new OpenAiResponsesProvider("test-key", "test-model");
        await Assert.ThrowsAsync<LlmUnavailableException>(() => disabled.AnswerAsync("Question", Array.Empty<RetrievedSource>()));
    }

    [Fact]
    public async Task LocalLlamaAndPollinationsRequests()
    {
        var handler = new FakeHandler(_ => JsonResponse("""
            {"choices":[{"message":{"content":" Local answer [S1] "}}]}
            """));
        var local = new LocalLlamaProvider("http://127.0.0.1:11434/", new HttpClient(handler));

        var localAnswer = await local.AnswerAsync("Question", Evidence);

        Assert.Equal("Local answer [S1]", localAnswer);
        Assert.Equal("http://127.0.0.1:11434/v1/chat/completions", handler.LastUrl);
        using (var body = JsonDocument.Parse(handler.LastBody!))
        {
            Assert.Equal("hydropinn-local", body.RootElement.GetProperty("model").GetString());
            Assert.Equal(500, body.RootElement.GetProperty("max_tokens").GetInt32());
        }

        var pollinations = new PollinationsClassicProvider(new HttpClient(handler));
        var freeAnswer = await pollinations.AnswerAsync("Question", Evidence);
        Assert.Equal("Local answer [S1]", freeAnswer);
        Assert.Equal("https://text.pollinations.ai/openai", handler.LastUrl);
        Assert.Equal("HydroPINN/1.0", handler.LastHeaders["User-Agent"]);
    }

    [Fact]
    public void FactoryFollowsConfiguredPrecedence()
    {
        static string? Get(Dictionary<string, string> values, string key) => values.GetValueOrDefault(key);

        var gemini = LlmProviderFactory.Create(key => Get(new Dictionary<string, string>
        {
            ["GEMINI_API_KEY"] = "g",
            ["XAI_API_KEY"] = "x",
        }, key));
        Assert.IsType<GeminiProvider>(gemini);

        var pollinations = LlmProviderFactory.Create(key => Get(new Dictionary<string, string>
        {
            ["HYDROPINN_FREE_LLM"] = "pollinations",
            ["XAI_API_KEY"] = "x",
        }, key));
        Assert.IsType<PollinationsClassicProvider>(pollinations);
        Assert.True(pollinations.Enabled);

        var grok = LlmProviderFactory.Create(key => Get(new Dictionary<string, string> { ["XAI_API_KEY"] = "x" }, key));
        Assert.IsType<GrokResponsesProvider>(grok);
        Assert.True(grok.Enabled);

        var local = LlmProviderFactory.Create(key => Get(new Dictionary<string, string> { ["HYDROPINN_LOCAL_LLM_URL"] = "http://localhost:11434" }, key));
        Assert.IsType<LocalLlamaProvider>(local);
        Assert.True(local.Enabled);

        var openAi = LlmProviderFactory.Create(_ => null);
        Assert.IsType<OpenAiResponsesProvider>(openAi);
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("OPENAI_API_KEY")))
        {
            Assert.False(openAi.Enabled);
        }
    }
}
