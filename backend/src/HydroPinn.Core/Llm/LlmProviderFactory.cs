namespace HydroPinn.Core.Llm;

/// <summary>
/// Selects the configured provider using the same precedence as the original Python service:
/// Gemini key, explicit Pollinations opt-in, xAI key, local LLM URL, then OpenAI (disabled without a key).
/// </summary>
public static class LlmProviderFactory
{
    public static ILlmProvider Create(Func<string, string?> getSetting, HttpClient? httpClient = null)
    {
        var geminiKey = getSetting("GEMINI_API_KEY");
        if (!string.IsNullOrEmpty(geminiKey))
        {
            return new GeminiProvider(geminiKey, getSetting("HYDROPINN_GEMINI_MODEL"), httpClient);
        }

        if (getSetting("HYDROPINN_FREE_LLM") == "pollinations")
        {
            return new PollinationsClassicProvider(httpClient);
        }

        var xaiKey = getSetting("XAI_API_KEY");
        if (!string.IsNullOrEmpty(xaiKey))
        {
            return new GrokResponsesProvider(xaiKey, getSetting("HYDROPINN_XAI_MODEL"), httpClient);
        }

        var localUrl = getSetting("HYDROPINN_LOCAL_LLM_URL");
        if (!string.IsNullOrEmpty(localUrl))
        {
            return new LocalLlamaProvider(localUrl, httpClient);
        }

        return new OpenAiResponsesProvider(getSetting("OPENAI_API_KEY"), getSetting("HYDROPINN_LLM_MODEL"), httpClient);
    }
}
