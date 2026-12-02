using GenAiDocsAssistant.Domain.Errors;

namespace GenAiDocsAssistant.Domain;

public sealed class Document
{
    public Document(Guid id, string title, DateTimeOffset createdAt, int chunkCount)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("Document id must not be empty.");
        }

        title = title?.Trim() ?? string.Empty;
        if (title.Length is 0 or > DocumentLimits.MaxTitleLength)
        {
            throw new DomainException($"Document title must have 1 to {DocumentLimits.MaxTitleLength} characters.");
        }

        if (chunkCount < 1)
        {
            throw new DomainException("A document must have at least one chunk.");
        }

        Id = id;
        Title = title;
        CreatedAt = createdAt;
        ChunkCount = chunkCount;
    }

    public Guid Id { get; }

    public string Title { get; }

    public DateTimeOffset CreatedAt { get; }

    public int ChunkCount { get; }
}
