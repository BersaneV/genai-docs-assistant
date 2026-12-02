using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Domain;

namespace GenAiDocsAssistant.Application.Ports;

public interface IChunkStore
{
    /// <summary>Top-K chunks by cosine similarity, best first, only among chunks embedded with the query's model.</summary>
    Task<IReadOnlyList<ScoredChunk>> SearchAsync(EmbeddingVector query, int topK, CancellationToken cancellationToken);
}
