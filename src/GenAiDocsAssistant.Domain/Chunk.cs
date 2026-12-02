using GenAiDocsAssistant.Domain.Errors;

namespace GenAiDocsAssistant.Domain;

public sealed class Chunk
{
    public Chunk(Guid id, Guid documentId, int index, string text, EmbeddingVector embedding)
    {
        if (id == Guid.Empty || documentId == Guid.Empty)
        {
            throw new DomainException("Chunk and document ids must not be empty.");
        }

        if (index < 0)
        {
            throw new DomainException("Chunk index must not be negative.");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new DomainException("Chunk text must not be blank.");
        }

        Id = id;
        DocumentId = documentId;
        Index = index;
        Text = text;
        Embedding = embedding ?? throw new DomainException("Chunk embedding is required.");
    }

    public Guid Id { get; }

    public Guid DocumentId { get; }

    public int Index { get; }

    public string Text { get; }

    public EmbeddingVector Embedding { get; }
}
