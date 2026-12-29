using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace HydroPinn.Api;

public sealed record BodyParseResult(JsonDocument? Document, string? ErrorCode, string? ErrorMessage);

public static class ApiSupport
{
    public const int MaxBodyBytes = 64_000;

    private static readonly JsonSerializerOptions ResponseJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static async Task WriteJsonAsync(HttpContext context, int statusCode, object? value)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, ResponseJsonOptions);
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.ContentLength = bytes.Length;
        await context.Response.Body.WriteAsync(bytes, context.RequestAborted);
    }

    public static Task WriteErrorAsync(HttpContext context, int statusCode, string code, string message)
    {
        var requestId = Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
        return WriteJsonAsync(context, statusCode, new
        {
            error = new
            {
                code,
                message,
                requestId,
            },
        });
    }

    public static async Task<BodyParseResult> ReadJsonObjectAsync(HttpContext context)
    {
        if (context.Request.ContentLength is > MaxBodyBytes)
        {
            return new BodyParseResult(null, "INVALID_BODY_SIZE", "Request body must be between 1 and 64000 bytes");
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        var total = 0;
        while (true)
        {
            var read = await context.Request.Body.ReadAsync(chunk, context.RequestAborted);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > MaxBodyBytes)
            {
                return new BodyParseResult(null, "INVALID_BODY_SIZE", "Request body must be between 1 and 64000 bytes");
            }

            buffer.Write(chunk, 0, read);
        }

        if (total == 0)
        {
            return new BodyParseResult(null, "INVALID_BODY_SIZE", "Request body must be between 1 and 64000 bytes");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(buffer.ToArray());
        }
        catch (JsonException)
        {
            return new BodyParseResult(null, "INVALID_JSON", "Request body must be a valid JSON object");
        }

        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            document.Dispose();
            return new BodyParseResult(null, "INVALID_REQUEST", "JSON object required");
        }

        return new BodyParseResult(document, null, null);
    }
}
