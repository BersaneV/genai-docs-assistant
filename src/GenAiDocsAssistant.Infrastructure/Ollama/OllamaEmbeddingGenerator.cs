using System.Text.Json;
using GenAiDocsAssistant.Application;
using GenAiDocsAssistant.Application.Ports;
using GenAiDocsAssistant.Domain;
using GenAiDocsAssistant.Domain.Errors;

namespace GenAiDocsAssistant.Infrastructure.Ollama;

/// <summary>
/// Embeddings through POST /api/embed. The dimension is whatever the model returns; the model name goes into
/// <see cref="ModelId"/> so vectors of different models are never compared.
/// </summary>
public sealed class OllamaEmbeddingGenerator(OllamaClient client, OllamaOptions options) : IEmbeddingGenerator
{
    public string ModelId => $"ollama:{options.EmbeddingModel}";

    public async Task<EmbeddingVector> EmbedAsync(string text, CancellationToken cancellationToken)
    {
        using var json = await client.PostAsync("api/embed", new { model = options.EmbeddingModel, input = text }, "embedding", cancellationToken);
        try
        {
            var values = json.RootElement.GetProperty("embeddings")[0].EnumerateArray().Select(e => e.GetSingle()).ToArray();
            return new EmbeddingVector(ModelId, values);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException or DomainException)
        {
            throw new AiProviderException("Ollama embedding response had an unexpected format.", inner: ex);
        }
    }
}
