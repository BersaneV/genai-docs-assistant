using GenAiDocsAssistant.Domain;

namespace GenAiDocsAssistant.Application.Ports;

public interface IDocumentRepository
{
    /// <summary>Persists the document and all its chunks atomically.</summary>
    Task SaveAsync(Document document, IReadOnlyList<Chunk> chunks, CancellationToken cancellationToken);

    /// <summary>Deletes the document and its chunks; false when it does not exist.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Documents ordered by creation time, oldest first.</summary>
    Task<IReadOnlyList<Document>> ListAsync(CancellationToken cancellationToken);
}
