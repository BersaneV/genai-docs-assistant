using GenAiDocsAssistant.Application.Ports;
using GenAiDocsAssistant.Domain;
using GenAiDocsAssistant.Domain.Chunking;
using GenAiDocsAssistant.Domain.Errors;
using Microsoft.Extensions.Logging;

namespace GenAiDocsAssistant.Application.UseCases;

public sealed class IngestDocumentUseCase(
    TextChunker chunker,
    IEmbeddingGenerator embeddings,
    IDocumentRepository repository,
    TimeProvider clock,
    ILogger<IngestDocumentUseCase> logger)
{
    // shortcut: this lock only makes "check the title, then save" atomic inside one process; several API instances
    // sharing one database would also need a unique constraint on the title.
    private readonly SemaphoreSlim _ingestLock = new(1, 1);

    public async Task<Document> ExecuteAsync(string title, string content, CancellationToken cancellationToken)
    {
        var texts = chunker.Split(content);
        if (texts.Count == 0)
        {
            throw new EmptyDocumentException();
        }

        var documentId = Guid.NewGuid();
        var document = new Document(documentId, title, clock.GetUtcNow(), texts.Count);

        await _ingestLock.WaitAsync(cancellationToken);
        try
        {
            // Titles identify documents in the seed and in the evaluation dataset, so they must be unique (case-insensitive;
            // Document already trimmed the title).
            var existing = await repository.ListAsync(cancellationToken);
            if (existing.Any(d => string.Equals(d.Title, document.Title, StringComparison.OrdinalIgnoreCase)))
            {
                throw new DuplicateDocumentTitleException();
            }

            var chunks = new List<Chunk>(texts.Count);
            for (var i = 0; i < texts.Count; i++)
            {
                var vector = await embeddings.EmbedAsync(texts[i], cancellationToken);
                chunks.Add(new Chunk(Guid.NewGuid(), documentId, i, texts[i], vector));
            }

            await repository.SaveAsync(document, chunks, cancellationToken);
            logger.LogInformation("Ingested document {DocumentId} with {ChunkCount} chunks", document.Id, chunks.Count);
            return document;
        }
        finally
        {
            _ingestLock.Release();
        }
    }
}
