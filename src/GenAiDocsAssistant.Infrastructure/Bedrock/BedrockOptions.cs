namespace GenAiDocsAssistant.Infrastructure.Bedrock;

public sealed class BedrockOptions
{
    /// <summary>AWS region, e.g. "us-east-1". Required: there is no implicit default.</summary>
    public string Region { get; init; } = string.Empty;

    /// <summary>Embedding model; the request/response format implemented is the Titan Text Embeddings V2 one.</summary>
    public string EmbeddingModelId { get; init; } = "amazon.titan-embed-text-v2:0";

    /// <summary>Titan V2 supports 256, 512 or 1024.</summary>
    public int EmbeddingDimensions { get; init; } = 1024;

    /// <summary>
    /// Model id or inference profile id used by the Converse API. Required and deliberately without a default:
    /// availability depends on the account and region, so each user must set a model they have access to.
    /// </summary>
    public string AnswerModelId { get; init; } = string.Empty;

    /// <summary>Optional Guardrail; both id and version must be set together.</summary>
    public string? GuardrailId { get; init; }

    public string? GuardrailVersion { get; init; }

    public int TimeoutSeconds { get; init; } = 30;

    public int MaxRetries { get; init; } = 2;

    public int MaxOutputTokens { get; init; } = 512;

    public float Temperature { get; init; } = 0f;

    public bool UseGuardrail => !string.IsNullOrWhiteSpace(GuardrailId);

    /// <summary>Fails fast at startup instead of at the first request.</summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Region))
        {
            throw new InvalidOperationException("Bedrock:Region is required when Ai:Provider is Bedrock.");
        }

        if (string.IsNullOrWhiteSpace(AnswerModelId))
        {
            throw new InvalidOperationException(
                "Bedrock:AnswerModelId is required when Ai:Provider is Bedrock. Set a model id or inference profile id enabled in your account and region.");
        }

        if (string.IsNullOrWhiteSpace(EmbeddingModelId))
        {
            throw new InvalidOperationException("Bedrock:EmbeddingModelId must not be blank.");
        }

        if (UseGuardrail && string.IsNullOrWhiteSpace(GuardrailVersion))
        {
            throw new InvalidOperationException("Bedrock:GuardrailVersion is required when Bedrock:GuardrailId is set.");
        }

        if (TimeoutSeconds < 1 || MaxRetries < 0 || MaxOutputTokens < 1 || EmbeddingDimensions < 1)
        {
            throw new InvalidOperationException("Bedrock timeout, retries, token and dimension settings must be positive.");
        }
    }
}
