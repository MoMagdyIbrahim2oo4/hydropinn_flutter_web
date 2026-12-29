using System.Text.Json;

namespace HydroPinn.Core.Pinn;

public sealed class InferenceUnavailableException : Exception
{
    public string Code { get; }

    public InferenceUnavailableException(string code, string message) : base(message)
    {
        Code = code;
    }
}

public sealed record ModelManifest(
    string ModelId,
    string ModelVersion,
    string DataVersion,
    string ValidationReport,
    string Status,
    IReadOnlyDictionary<string, string> Units,
    IReadOnlyDictionary<string, IReadOnlyList<double>> Domain);

/// <summary>
/// Fail-closed inference gate. No validated model artifact or verified physical metadata is
/// registered in this repository, so every request is refused with a stable error code.
/// </summary>
public sealed class PinnInferenceService
{
    private readonly ModelManifest? _manifest;

    public PinnInferenceService(ModelManifest? manifest = null)
    {
        _manifest = manifest;
    }

    public object Predict(JsonElement request)
    {
        if (_manifest is null)
        {
            throw new InferenceUnavailableException("MODEL_NOT_REGISTERED", "No validated PINN model artifact is registered");
        }

        if (_manifest.Status != "validated")
        {
            throw new InferenceUnavailableException("MODEL_NOT_VALIDATED", "PINN artifact has not passed the scientific release gate");
        }

        throw new InferenceUnavailableException("INFERENCE_ADAPTER_MISSING", "A verified model runtime adapter is required");
    }
}

public sealed class DemoUnavailableException : Exception
{
    public DemoUnavailableException(string message) : base(message)
    {
    }
}

/// <summary>
/// Synthetic PINN demo gate. The original demo depended on a PyTorch checkpoint trained by
/// ai/pinn/src/benchmark.py. The .NET backend does not host a PyTorch runtime, so the demo
/// stays disabled by default and reports a clear 503 instead of fabricating predictions.
/// </summary>
public sealed class PinnDemo
{
    private readonly string? _checkpointPath;

    public PinnDemo(string? checkpointPath = null)
    {
        var configured = checkpointPath ?? Environment.GetEnvironmentVariable("HYDROPINN_PINN_DEMO_CHECKPOINT");
        _checkpointPath = string.IsNullOrEmpty(configured) ? null : configured;
    }

    public bool Configured => _checkpointPath is not null;

    /// <summary>True only when a demo model can actually be served by this backend.</summary>
    public bool Available => false;

    public object Predict(JsonElement body)
    {
        if (!Configured)
        {
            throw new DemoUnavailableException("Configure the synthetic demo checkpoint first");
        }

        throw new DemoUnavailableException(
            "Synthetic PINN demo predictions require the Python PyTorch runtime and are not served by the .NET backend");
    }
}
