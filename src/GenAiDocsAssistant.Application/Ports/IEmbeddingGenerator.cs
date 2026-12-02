using GenAiDocsAssistant.Domain;

namespace GenAiDocsAssistant.Application.Ports;

public interface IEmbeddingGenerator
{
    /// <summary>Identifies model and dimension; stored with each vector so only comparable vectors are searched.</summary>
    string ModelId { get; }

    Task<EmbeddingVector> EmbedAsync(string text, CancellationToken cancellationToken);
}
