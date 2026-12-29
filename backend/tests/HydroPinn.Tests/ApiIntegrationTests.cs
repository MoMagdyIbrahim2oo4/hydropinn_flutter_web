using System.Net;
using System.Text;
using System.Text.Json;
using HydroPinn.Core.Llm;
using HydroPinn.Core.Rag;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HydroPinn.Tests;

public class ApiIntegrationTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly string _matrixPath;

    public ApiIntegrationTests()
    {
        _matrixPath = TestData.CreateStationMatrix(_temp);
    }

    public void Dispose() => _temp.Dispose();

    private sealed class ApiFactory : WebApplicationFactory<HydroPinn.Api.Program>
    {
        private readonly Dictionary<string, string?> _settings;
        private readonly Action<IServiceCollection>? _configureServices;

        public ApiFactory(Dictionary<string, string?> settings, Action<IServiceCollection>? configureServices = null)
        {
            _settings = settings;
            _configureServices = configureServices;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(_settings);
            });
            if (_configureServices is not null)
            {
                builder.ConfigureTestServices(_configureServices);
            }
        }
    }

    private Dictionary<string, string?> DefaultSettings() => new()
    {
        ["HYDROPINN_STATION_MATRIX"] = _matrixPath,
        ["HYDROPINN_COORDINATE_CRS"] = "EPSG:4326",
        ["HYDROPINN_KNOWLEDGE_DIR"] = TestPaths.KnowledgeDirectory,
        ["GEMINI_API_KEY"] = "",
        ["XAI_API_KEY"] = "",
        ["OPENAI_API_KEY"] = "",
        ["HYDROPINN_LOCAL_LLM_URL"] = "",
        ["HYDROPINN_FREE_LLM"] = "",
        ["HYDROPINN_PINN_DEMO_CHECKPOINT"] = "",
        ["HYDROPINN_CORS_ORIGIN"] = "",
        ["HYDROPINN_LLM_MODEL"] = "",
    };

    private ApiFactory CreateFactory(Dictionary<string, string?>? overrides = null, Action<IServiceCollection>? configureServices = null)
    {
        var settings = DefaultSettings();
        foreach (var pair in overrides ?? new Dictionary<string, string?>())
        {
            settings[pair.Key] = pair.Value;
        }

        return new ApiFactory(settings, configureServices);
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private sealed class FakeLlm : ILlmProvider
    {
        private readonly Func<Task<string>> _answer;

        public FakeLlm(Func<Task<string>> answer)
        {
            _answer = answer;
        }

        public bool Enabled => true;

        public Task<string> AnswerAsync(string question, IReadOnlyList<RetrievedSource> evidence, CancellationToken cancellationToken = default) => _answer();
    }

    [Fact]
    public async Task HealthAndReadinessEndpoints()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var liveResponse = await client.GetAsync("/api/v1/health/live");
        Assert.Equal(HttpStatusCode.OK, liveResponse.StatusCode);
        Assert.Equal("application/json", liveResponse.Content.Headers.ContentType?.MediaType);
        using (var live = JsonDocument.Parse(await liveResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal("live", live.RootElement.GetProperty("status").GetString());
        }

        var readyResponse = await client.GetAsync("/api/v1/health/ready");
        Assert.Equal(HttpStatusCode.OK, readyResponse.StatusCode);
        using var ready = JsonDocument.Parse(await readyResponse.Content.ReadAsStringAsync());
        Assert.Equal("ready", ready.RootElement.GetProperty("status").GetString());
        Assert.True(ready.RootElement.GetProperty("stationLookup").GetBoolean());
        Assert.True(ready.RootElement.GetProperty("rag").GetBoolean());
        Assert.False(ready.RootElement.GetProperty("llm").GetBoolean());
        Assert.False(ready.RootElement.GetProperty("pinnInference").GetBoolean());
        Assert.False(ready.RootElement.GetProperty("pinnSyntheticDemo").GetBoolean());
    }

    [Fact]
    public async Task StationLookupEndpointEndToEnd()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var exactResponse = await client.PostAsync("/api/v1/stations/decision-support:lookup",
            Json("""{"lookup":{"stationName":"Alwarpet"},"includeEvidence":true}"""));
        Assert.Equal(HttpStatusCode.OK, exactResponse.StatusCode);
        Assert.Equal("*", exactResponse.Headers.GetValues("Access-Control-Allow-Origin").Single());
        using (var exact = JsonDocument.Parse(await exactResponse.Content.ReadAsStringAsync()))
        {
            var root = exact.RootElement;
            Assert.Equal("matched", root.GetProperty("status").GetString());
            Assert.Equal("Alwarpet", root.GetProperty("station").GetProperty("id").GetString());
            Assert.Equal("exact_name", root.GetProperty("match").GetProperty("method").GetString());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("match").GetProperty("distanceMeters").ValueKind);
            Assert.Equal(0.458, root.GetProperty("decision").GetProperty("riskScore").GetDouble());
            Assert.Equal("30% reduction", root.GetProperty("decision").GetProperty("recommendedPumpingReduction").GetString());
            Assert.Equal(2, root.GetProperty("decision").GetProperty("recommendedInterventions").GetArrayLength());
            Assert.True(root.GetProperty("explanation").GetProperty("notIndependentlyValidated").GetBoolean());
            Assert.Equal(64, root.GetProperty("provenance").GetProperty("datasetVersion").GetString()!.Length);
        }

        var candidateResponse = await client.PostAsync("/api/v1/stations/decision-support:lookup",
            Json("""{"lookup":{"latitude":13.02501,"longitude":80.258333},"includeEvidence":true}"""));
        Assert.Equal(HttpStatusCode.OK, candidateResponse.StatusCode);
        using (var candidate = JsonDocument.Parse(await candidateResponse.Content.ReadAsStringAsync()))
        {
            var root = candidate.RootElement;
            Assert.Equal("confirmation_required", root.GetProperty("status").GetString());
            Assert.Equal("Alwarpet", root.GetProperty("candidate").GetProperty("station").GetProperty("id").GetString());
            Assert.False(root.TryGetProperty("decision", out _));
        }

        var confirmedResponse = await client.PostAsync("/api/v1/stations/decision-support:lookup",
            Json("""{"lookup":{"latitude":13.02501,"longitude":80.258333},"confirmNearest":true,"includeEvidence":true}"""));
        Assert.Equal(HttpStatusCode.OK, confirmedResponse.StatusCode);
        using (var confirmed = JsonDocument.Parse(await confirmedResponse.Content.ReadAsStringAsync()))
        {
            var root = confirmed.RootElement;
            Assert.Equal("matched", root.GetProperty("status").GetString());
            Assert.Equal("nearest_coordinate", root.GetProperty("match").GetProperty("method").GetString());
            Assert.True(root.GetProperty("match").GetProperty("requiresConfirmation").GetBoolean());
            Assert.True(root.GetProperty("match").GetProperty("distanceMeters").GetDouble() > 0);
        }

        var notFoundResponse = await client.PostAsync("/api/v1/stations/decision-support:lookup",
            Json("""{"lookup":{"stationName":"Nowhere"}}"""));
        Assert.Equal(HttpStatusCode.NotFound, notFoundResponse.StatusCode);
        using (var notFound = JsonDocument.Parse(await notFoundResponse.Content.ReadAsStringAsync()))
        {
            var error = notFound.RootElement.GetProperty("error");
            Assert.Equal("STATION_NOT_FOUND", error.GetProperty("code").GetString());
            Assert.Equal("No matching station was found", error.GetProperty("message").GetString());
            Assert.Equal(16, error.GetProperty("requestId").GetString()!.Length);
        }

        var invalidResponse = await client.PostAsync("/api/v1/stations/decision-support:lookup", Json("""{"lookup":{}}"""));
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        using (var invalid = JsonDocument.Parse(await invalidResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal("INVALID_REQUEST", invalid.RootElement.GetProperty("error").GetProperty("code").GetString());
        }

        var badConfirmResponse = await client.PostAsync("/api/v1/stations/decision-support:lookup",
            Json("""{"lookup":{"latitude":13.02501,"longitude":80.258333},"confirmNearest":"yes"}"""));
        Assert.Equal(HttpStatusCode.BadRequest, badConfirmResponse.StatusCode);
    }

    [Fact]
    public async Task AssistantEndpointEndToEnd()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/v1/assistant/ask", Json("""{"question":"Chennai aquifer management","topK":4}"""));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using (var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync()))
        {
            var root = doc.RootElement;
            Assert.Equal("extractive", root.GetProperty("status").GetString());
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("answer").GetString()));
            Assert.Contains("[CGWB-", root.GetProperty("answer").GetString());
            var sources = root.GetProperty("sources");
            Assert.True(sources.GetArrayLength() > 0);
            Assert.Equal("CGWB-CHENNAI-2017", sources[0].GetProperty("id").GetString());
            Assert.StartsWith("https://", sources[0].GetProperty("source_url").GetString());
            Assert.True(sources[0].GetProperty("score").GetDouble() > 0);
        }

        var arabicResponse = await client.PostAsync("/api/v1/assistant/ask", Json("""{"question":"المياه الجوفية الاستخراج","topK":4}"""));
        Assert.Equal(HttpStatusCode.OK, arabicResponse.StatusCode);
        using (var arabic = JsonDocument.Parse(await arabicResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal("extractive", arabic.RootElement.GetProperty("status").GetString());
            Assert.Contains("[CGWB-", arabic.RootElement.GetProperty("answer").GetString());
        }

        var insufficientResponse = await client.PostAsync("/api/v1/assistant/ask", Json("""{"question":"moon phases and lunar craters"}"""));
        Assert.Equal(HttpStatusCode.OK, insufficientResponse.StatusCode);
        using (var insufficient = JsonDocument.Parse(await insufficientResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal("insufficient_evidence", insufficient.RootElement.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, insufficient.RootElement.GetProperty("answer").ValueKind);
            Assert.Equal(0, insufficient.RootElement.GetProperty("sources").GetArrayLength());
        }

        var topKStringResponse = await client.PostAsync("/api/v1/assistant/ask", Json("""{"question":"Chennai aquifer management","topK":"1"}"""));
        Assert.Equal(HttpStatusCode.OK, topKStringResponse.StatusCode);
        using (var topK = JsonDocument.Parse(await topKStringResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal(1, topK.RootElement.GetProperty("sources").GetArrayLength());
        }

        var invalidQuestion = await client.PostAsync("/api/v1/assistant/ask", Json("""{"question":"   "}"""));
        Assert.Equal(HttpStatusCode.BadRequest, invalidQuestion.StatusCode);
        using (var invalid = JsonDocument.Parse(await invalidQuestion.Content.ReadAsStringAsync()))
        {
            Assert.Equal("INVALID_REQUEST", invalid.RootElement.GetProperty("error").GetProperty("code").GetString());
        }

        var invalidTopK = await client.PostAsync("/api/v1/assistant/ask", Json("""{"question":"Chennai","topK":"many"}"""));
        Assert.Equal(HttpStatusCode.BadRequest, invalidTopK.StatusCode);
    }

    [Fact]
    public async Task AssistantUsesConfiguredLlmAndMapsProviderFailure()
    {
        using (var factory = CreateFactory(configureServices: services =>
               {
                   services.AddSingleton<ILlmProvider>(new FakeLlm(() => Task.FromResult("Generated [CGWB-CHENNAI-2017]")));
               }))
        using (var client = factory.CreateClient())
        {
            using var response = await client.PostAsync("/api/v1/assistant/ask", Json("""{"question":"Chennai aquifer management"}"""));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("answered", doc.RootElement.GetProperty("status").GetString());
            Assert.Equal("Generated [CGWB-CHENNAI-2017]", doc.RootElement.GetProperty("answer").GetString());
            Assert.True(doc.RootElement.GetProperty("sources").GetArrayLength() > 0);
        }

        using (var factory = CreateFactory(configureServices: services =>
               {
                   services.AddSingleton<ILlmProvider>(new FakeLlm(() => throw new LlmUnavailableException("down")));
               }))
        using (var client = factory.CreateClient())
        {
            using var response = await client.PostAsync("/api/v1/assistant/ask", Json("""{"question":"Chennai aquifer management"}"""));
            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("LLM_PROVIDER_UNAVAILABLE", doc.RootElement.GetProperty("error").GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task GatedPinnEndpointsReturnStableErrorCodes()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var predict = await client.PostAsync("/api/v1/pinn/predict", Json("""{"x":1}"""));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, predict.StatusCode);
        using (var doc = JsonDocument.Parse(await predict.Content.ReadAsStringAsync()))
        {
            Assert.Equal("MODEL_NOT_REGISTERED", doc.RootElement.GetProperty("error").GetProperty("code").GetString());
        }

        var demo = await client.PostAsync("/api/v1/pinn/demo:predict", Json("""{"x":0.5,"y":0.5,"t":0.5}"""));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, demo.StatusCode);
        using (var doc = JsonDocument.Parse(await demo.Content.ReadAsStringAsync()))
        {
            Assert.Equal("DEMO_UNAVAILABLE", doc.RootElement.GetProperty("error").GetProperty("code").GetString());
            Assert.Contains("checkpoint", doc.RootElement.GetProperty("error").GetProperty("message").GetString(), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task BodyValidationAndUnknownRoutesUseErrorEnvelope()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var notFound = await client.GetAsync("/api/v1/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        using (var doc = JsonDocument.Parse(await notFound.Content.ReadAsStringAsync()))
        {
            Assert.Equal("NOT_FOUND", doc.RootElement.GetProperty("error").GetProperty("code").GetString());
            Assert.Equal("Endpoint not found", doc.RootElement.GetProperty("error").GetProperty("message").GetString());
        }

        var malformed = await client.PostAsync("/api/v1/stations/decision-support:lookup", Json("not json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        using (var doc = JsonDocument.Parse(await malformed.Content.ReadAsStringAsync()))
        {
            Assert.Equal("INVALID_JSON", doc.RootElement.GetProperty("error").GetProperty("code").GetString());
        }

        var arrayBody = await client.PostAsync("/api/v1/stations/decision-support:lookup", Json("[]"));
        Assert.Equal(HttpStatusCode.BadRequest, arrayBody.StatusCode);
        using (var doc = JsonDocument.Parse(await arrayBody.Content.ReadAsStringAsync()))
        {
            Assert.Equal("INVALID_REQUEST", doc.RootElement.GetProperty("error").GetProperty("code").GetString());
            Assert.Equal("JSON object required", doc.RootElement.GetProperty("error").GetProperty("message").GetString());
        }

        var empty = await client.PostAsync("/api/v1/stations/decision-support:lookup", new StringContent("", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        using (var doc = JsonDocument.Parse(await empty.Content.ReadAsStringAsync()))
        {
            Assert.Equal("INVALID_BODY_SIZE", doc.RootElement.GetProperty("error").GetProperty("code").GetString());
        }

        var huge = await client.PostAsync("/api/v1/stations/decision-support:lookup",
            new StringContent(new string('x', 70_000), Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, huge.StatusCode);
        using (var doc = JsonDocument.Parse(await huge.Content.ReadAsStringAsync()))
        {
            Assert.Equal("INVALID_BODY_SIZE", doc.RootElement.GetProperty("error").GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task StationUnavailableWhenMatrixNotConfigured()
    {
        using var factory = CreateFactory(new Dictionary<string, string?> { ["HYDROPINN_STATION_MATRIX"] = "" });
        using var client = factory.CreateClient();

        using (var ready = JsonDocument.Parse(await client.GetStringAsync("/api/v1/health/ready")))
        {
            Assert.False(ready.RootElement.GetProperty("stationLookup").GetBoolean());
        }

        var lookup = await client.PostAsync("/api/v1/stations/decision-support:lookup", Json("""{"lookup":{"stationName":"Alwarpet"}}"""));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, lookup.StatusCode);
        using (var doc = JsonDocument.Parse(await lookup.Content.ReadAsStringAsync()))
        {
            var error = doc.RootElement.GetProperty("error");
            Assert.Equal("DATASET_UNAVAILABLE", error.GetProperty("code").GetString());
            Assert.Contains("HYDROPINN_STATION_MATRIX", error.GetProperty("message").GetString());
        }

        var invalid = await client.PostAsync("/api/v1/stations/decision-support:lookup", Json("not json"));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task CorsPreflightAndConfigurableOrigin()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var preflightRequest = new HttpRequestMessage(HttpMethod.Options, "/api/v1/assistant/ask");
        preflightRequest.Headers.Add("Origin", "http://localhost:5000");
        preflightRequest.Headers.Add("Access-Control-Request-Method", "POST");
        preflightRequest.Headers.Add("Access-Control-Request-Headers", "content-type");
        var preflight = await client.SendAsync(preflightRequest);
        Assert.Equal(HttpStatusCode.NoContent, preflight.StatusCode);
        Assert.Equal("*", preflight.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("GET, POST, OPTIONS", preflight.Headers.GetValues("Access-Control-Allow-Methods").Single());
        Assert.Equal("Content-Type", preflight.Headers.GetValues("Access-Control-Allow-Headers").Single());
        Assert.Empty(await preflight.Content.ReadAsByteArrayAsync());

        using var customFactory = CreateFactory(new Dictionary<string, string?> { ["HYDROPINN_CORS_ORIGIN"] = "https://app.example.org" });
        using var customClient = customFactory.CreateClient();
        var live = await customClient.GetAsync("/api/v1/health/live");
        Assert.Equal("https://app.example.org", live.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }
}
