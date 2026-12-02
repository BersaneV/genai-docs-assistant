using System.Text.Json;
using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;
using GenAiDocsAssistant.Application;
using GenAiDocsAssistant.Application.Ports;
using GenAiDocsAssistant.Domain;
using GenAiDocsAssistant.Domain.Errors;

namespace GenAiDocsAssistant.Infrastructure.Bedrock;

/// <summary>
/// Embeddings through InvokeModel using the Titan Text Embeddings V2 body format.
/// Not exercised against the real AWS service in this repository: covered by unit tests with a fake client only.
/// </summary>
public sealed class BedrockEmbeddingGenerator(IAmazonBedrockRuntime client, BedrockOptions options) : IEmbeddingGenerator
{
    public string ModelId => $"bedrock:{options.EmbeddingModelId}:{options.EmbeddingDimensions}";

    public async Task<EmbeddingVector> EmbedAsync(string text, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            inputText = text,
            dimensions = options.EmbeddingDimensions,
            normalize = true,
        });

        var response = await BedrockErrors.CallAsync(
            () => client.InvokeModelAsync(
                new InvokeModelRequest
                {
                    ModelId = options.EmbeddingModelId,
                    ContentType = "application/json",
                    Accept = "application/json",
                    Body = new MemoryStream(body),
                },
                cancellationToken),
            "embedding",
            cancellationToken);

        try
        {
            using var json = await JsonDocument.ParseAsync(response.Body, cancellationToken: cancellationToken);
            var values = json.RootElement.GetProperty("embedding").EnumerateArray().Select(e => e.GetSingle()).ToArray();
            return values.Length == options.EmbeddingDimensions
                ? new EmbeddingVector(ModelId, values)
                : throw new AiProviderException($"Bedrock returned {values.Length} dimensions, expected {options.EmbeddingDimensions}.");
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or DomainException)
        {
            throw new AiProviderException("Bedrock embedding response had an unexpected format.", inner: ex);
        }
    }
}
