using System.Globalization;
using System.Text;
using System.Text.Json;
using HydroPinn.Api;
using HydroPinn.Core.Llm;
using HydroPinn.Core.Pinn;
using HydroPinn.Core.Rag;
using HydroPinn.Core.Stations;

namespace HydroPinn.Api;

public sealed record StationLookupProvider(StationService? Service);

public partial class Program
{
    public static void Main(string[] args)
    {
        var app = BuildApp(args);
        app.Run();
    }

    public static WebApplication BuildApp(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        configure?.Invoke(builder);

        var host = builder.Configuration["HYDROPINN_HOST"];
        var port = builder.Configuration["HYDROPINN_PORT"];
        host = string.IsNullOrEmpty(host) ? "127.0.0.1" : host;
        port = string.IsNullOrEmpty(port) ? "8080" : port;
        var explicitUrls = builder.Configuration["urls"] ?? Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
        if (string.IsNullOrEmpty(explicitUrls))
        {
            builder.WebHost.UseUrls($"http://{host}:{port}");
        }

        builder.Services.AddSingleton<StationLookupProvider>(services =>
        {
            var configuration = services.GetRequiredService<IConfiguration>();
            var matrixPath = configuration["HYDROPINN_STATION_MATRIX"];
            if (string.IsNullOrEmpty(matrixPath))
            {
                return new StationLookupProvider(null);
            }

            var coordinateCrs = configuration["HYDROPINN_COORDINATE_CRS"] ?? string.Empty;
            return new StationLookupProvider(new StationService(matrixPath, coordinateCrs));
        });

        builder.Services.AddSingleton(services =>
        {
            var configuration = services.GetRequiredService<IConfiguration>();
            var directory = ResolveKnowledgeDirectory(configuration);
            return KnowledgeBase.FromDirectory(directory);
        });

        builder.Services.AddSingleton<ILlmProvider>(services =>
        {
            var configuration = services.GetRequiredService<IConfiguration>();
            return LlmProviderFactory.Create(key => configuration[key]);
        });

        builder.Services.AddSingleton(_ => new PinnInferenceService());
        builder.Services.AddSingleton(services =>
        {
            var configuration = services.GetRequiredService<IConfiguration>();
            return new PinnDemo(configuration["HYDROPINN_PINN_DEMO_CHECKPOINT"]);
        });

        var app = builder.Build();

        // Eagerly resolve startup dependencies so a broken station matrix or missing corpus fails fast,
        // matching the original Python service which initialised everything before binding a port.
        _ = app.Services.GetRequiredService<StationLookupProvider>();
        _ = app.Services.GetRequiredService<KnowledgeBase>();
        _ = app.Services.GetRequiredService<ILlmProvider>();
        _ = app.Services.GetRequiredService<PinnInferenceService>();
        _ = app.Services.GetRequiredService<PinnDemo>();

        var corsOrigin = app.Configuration["HYDROPINN_CORS_ORIGIN"];
        corsOrigin = string.IsNullOrEmpty(corsOrigin) ? "*" : corsOrigin;

        app.Use(async (context, next) =>
        {
            context.Response.Headers["Access-Control-Allow-Origin"] = corsOrigin;
            context.Response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
            context.Response.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
            if (HttpMethods.IsOptions(context.Request.Method))
            {
                context.Response.StatusCode = StatusCodes.Status204NoContent;
                return;
            }

            await next();
        });

        app.MapGet("/api/v1/health/live", async (HttpContext context) =>
        {
            await ApiSupport.WriteJsonAsync(context, StatusCodes.Status200OK, new Dictionary<string, object?> { ["status"] = "live" });
        });

        app.MapGet("/api/v1/health/ready", async (HttpContext context) =>
        {
            var station = context.RequestServices.GetRequiredService<StationLookupProvider>().Service;
            var corpus = context.RequestServices.GetRequiredService<KnowledgeBase>();
            var llm = context.RequestServices.GetRequiredService<ILlmProvider>();
            var demo = context.RequestServices.GetRequiredService<PinnDemo>();
            await ApiSupport.WriteJsonAsync(context, StatusCodes.Status200OK, new Dictionary<string, object?>
            {
                ["status"] = "ready",
                ["stationLookup"] = station is not null,
                ["rag"] = !corpus.IsEmpty,
                ["llm"] = llm.Enabled,
                ["pinnInference"] = false,
                ["pinnSyntheticDemo"] = demo.Available,
            });
        });

        app.MapPost("/api/v1/stations/decision-support:lookup", async (HttpContext context) =>
        {
            var body = await ApiSupport.ReadJsonObjectAsync(context);
            if (body.ErrorCode is not null)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status400BadRequest, body.ErrorCode, body.ErrorMessage!);
                return;
            }

            using var document = body.Document!;
            var station = context.RequestServices.GetRequiredService<StationLookupProvider>().Service;
            if (station is null)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "DATASET_UNAVAILABLE", "Set HYDROPINN_STATION_MATRIX to enable station lookup");
                return;
            }

            try
            {
                var result = station.Lookup(document.RootElement);
                await ApiSupport.WriteJsonAsync(context, StatusCodes.Status200OK, result);
            }
            catch (StationNotFoundException)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status404NotFound, "STATION_NOT_FOUND", "No matching station was found");
            }
            catch (Exception ex) when (ex is InvalidLookupException or FormatException or OverflowException or ArgumentException)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status400BadRequest, "INVALID_REQUEST", "Provide a valid station name or EPSG:4326 coordinates");
            }
            catch (StationDataException)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "DATASET_UNAVAILABLE", "Station matrix validation failed");
            }
        });

        app.MapPost("/api/v1/pinn/demo:predict", async (HttpContext context) =>
        {
            var body = await ApiSupport.ReadJsonObjectAsync(context);
            if (body.ErrorCode is not null)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status400BadRequest, body.ErrorCode, body.ErrorMessage!);
                return;
            }

            using var document = body.Document!;
            var demo = context.RequestServices.GetRequiredService<PinnDemo>();
            try
            {
                var result = demo.Predict(document.RootElement);
                await ApiSupport.WriteJsonAsync(context, StatusCodes.Status200OK, result);
            }
            catch (DemoUnavailableException ex)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status503ServiceUnavailable, "DEMO_UNAVAILABLE", ex.Message);
            }
        });

        app.MapPost("/api/v1/pinn/predict", async (HttpContext context) =>
        {
            var body = await ApiSupport.ReadJsonObjectAsync(context);
            if (body.ErrorCode is not null)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status400BadRequest, body.ErrorCode, body.ErrorMessage!);
                return;
            }

            using var document = body.Document!;
            var pinn = context.RequestServices.GetRequiredService<PinnInferenceService>();
            try
            {
                var result = pinn.Predict(document.RootElement);
                await ApiSupport.WriteJsonAsync(context, StatusCodes.Status200OK, result);
            }
            catch (InferenceUnavailableException ex)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status503ServiceUnavailable, ex.Code, ex.Message);
            }
        });

        app.MapPost("/api/v1/assistant/ask", async (HttpContext context) =>
        {
            var body = await ApiSupport.ReadJsonObjectAsync(context);
            if (body.ErrorCode is not null)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status400BadRequest, body.ErrorCode, body.ErrorMessage!);
                return;
            }

            using var document = body.Document!;
            var root = document.RootElement;
            if (!root.TryGetProperty("question", out var questionElement) ||
                questionElement.ValueKind != JsonValueKind.String)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status400BadRequest, "INVALID_REQUEST", "question must contain 1 to 2000 characters");
                return;
            }

            var question = questionElement.GetString() ?? string.Empty;
            var questionLength = question.EnumerateRunes().Count();
            if (string.IsNullOrWhiteSpace(question) || questionLength == 0 || questionLength > 2000)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status400BadRequest, "INVALID_REQUEST", "question must contain 1 to 2000 characters");
                return;
            }

            if (!TryReadTopK(root, out var topK))
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status400BadRequest, "INVALID_REQUEST", "topK must be an integer");
                return;
            }

            var corpus = context.RequestServices.GetRequiredService<KnowledgeBase>();
            var llm = context.RequestServices.GetRequiredService<ILlmProvider>();
            var evidence = corpus.Retrieve(question, topK);
            if (evidence.Count == 0)
            {
                await ApiSupport.WriteJsonAsync(context, StatusCodes.Status200OK, new Dictionary<string, object?>
                {
                    ["status"] = "insufficient_evidence",
                    ["answer"] = null,
                    ["sources"] = Array.Empty<RetrievedSource>(),
                });
                return;
            }

            if (!llm.Enabled)
            {
                var answer = ExtractiveAssistant.ExtractAnswer(question, evidence);
                await ApiSupport.WriteJsonAsync(context, StatusCodes.Status200OK, new Dictionary<string, object?>
                {
                    ["status"] = answer is not null ? "extractive" : "insufficient_evidence",
                    ["answer"] = answer,
                    ["sources"] = evidence,
                });
                return;
            }

            try
            {
                var generated = await llm.AnswerAsync(question, evidence, context.RequestAborted);
                await ApiSupport.WriteJsonAsync(context, StatusCodes.Status200OK, new Dictionary<string, object?>
                {
                    ["status"] = "answered",
                    ["answer"] = generated,
                    ["sources"] = evidence,
                });
            }
            catch (LlmUnavailableException)
            {
                await ApiSupport.WriteErrorAsync(context, StatusCodes.Status502BadGateway, "LLM_PROVIDER_UNAVAILABLE", "Grounded answer generation failed");
            }
        });

        app.MapFallback(async (HttpContext context) =>
        {
            await ApiSupport.WriteErrorAsync(context, StatusCodes.Status404NotFound, "NOT_FOUND", "Endpoint not found");
        });

        return app;
    }

    private static bool TryReadTopK(JsonElement body, out int topK)
    {
        topK = 4;
        if (!body.TryGetProperty("topK", out var element))
        {
            return true;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                if (element.TryGetInt32(out var integer))
                {
                    topK = integer;
                    return true;
                }

                if (element.TryGetDouble(out var number) && double.IsFinite(number) &&
                    number >= int.MinValue && number <= int.MaxValue)
                {
                    topK = (int)Math.Truncate(number);
                    return true;
                }

                return false;
            case JsonValueKind.String:
                return int.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out topK);
            case JsonValueKind.True:
                topK = 1;
                return true;
            case JsonValueKind.False:
                topK = 0;
                return true;
            default:
                return false;
        }
    }

    private static string ResolveKnowledgeDirectory(IConfiguration configuration)
    {
        var configured = configuration["HYDROPINN_KNOWLEDGE_DIR"];
        if (!string.IsNullOrEmpty(configured))
        {
            if (HasKnowledgeCorpus(configured))
            {
                return Path.GetFullPath(configured);
            }

            throw new InvalidOperationException($"Knowledge corpus not found in HYDROPINN_KNOWLEDGE_DIR: {configured}");
        }

        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var directory = new DirectoryInfo(Path.GetFullPath(start));
            for (var depth = 0; directory is not null && depth < 10; depth++, directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, "knowledge");
                if (HasKnowledgeCorpus(candidate))
                {
                    return candidate;
                }
            }
        }

        throw new InvalidOperationException("Knowledge corpus directory 'knowledge' was not found. Set HYDROPINN_KNOWLEDGE_DIR.");
    }

    private static bool HasKnowledgeCorpus(string directory) =>
        Directory.Exists(directory) &&
        File.Exists(Path.Combine(directory, "cgwb_groundwater.jsonl")) &&
        File.Exists(Path.Combine(directory, "egypt_groundwater.jsonl"));
}
