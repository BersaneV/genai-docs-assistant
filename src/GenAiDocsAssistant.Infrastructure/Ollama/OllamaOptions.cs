namespace GenAiDocsAssistant.Infrastructure.Ollama;

/// <summary>Settings of the local Ollama server (https://ollama.com); bound from the "Ollama" configuration section.</summary>
public sealed class OllamaOptions
{
    /// <summary>Base URL of the Ollama REST API. Loopback by default: the API has no authentication.</summary>
    public string BaseUrl { get; init; } = "http://127.0.0.1:11434";

    /// <summary>Embedding model. The vector dimension comes from the model, so it is not configured here.</summary>
    public string EmbeddingModel { get; init; } = "nomic-embed-text";

    public string AnswerModel { get; init; } = "qwen2.5:1.5b";

    /// <summary>Per attempt. CPU inference of a small model can take tens of seconds, hence the generous default.</summary>
    public int TimeoutSeconds { get; init; } = 120;

    /// <summary>Extra attempts after the first one, for connection errors, timeouts, 429 and 5xx.</summary>
    public int MaxRetries { get; init; } = 2;

    public int MaxOutputTokens { get; init; } = 512;

    public float Temperature { get; init; } = 0f;

    /// <summary>Base pause between attempts (multiplied by the attempt number).</summary>
    public int RetryDelayMilliseconds { get; init; } = 250;

    /// <summary>Base address with a trailing slash so relative endpoint paths resolve under any path prefix.</summary>
    public Uri BaseUri => new(BaseUrl.TrimEnd('/') + "/");

    /// <summary>Fails fast at startup instead of at the first request.</summary>
    public void Validate()
    {
        if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException("Ollama:BaseUrl must be an absolute http or https URL.");
        }

        if (string.IsNullOrWhiteSpace(EmbeddingModel) || string.IsNullOrWhiteSpace(AnswerModel))
        {
            throw new InvalidOperationException("Ollama:EmbeddingModel and Ollama:AnswerModel must not be blank.");
        }

        if (TimeoutSeconds < 1 || MaxOutputTokens < 1)
        {
            throw new InvalidOperationException("Ollama:TimeoutSeconds and Ollama:MaxOutputTokens must be positive.");
        }

        if (MaxRetries is < 0 or > 10 || RetryDelayMilliseconds < 0)
        {
            throw new InvalidOperationException("Ollama:MaxRetries must be between 0 and 10 and Ollama:RetryDelayMilliseconds must not be negative.");
        }

        if (Temperature is < 0f or > 2f)
        {
            throw new InvalidOperationException("Ollama:Temperature must be between 0 and 2.");
        }
    }
}
