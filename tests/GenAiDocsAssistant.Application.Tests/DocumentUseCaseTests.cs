using GenAiDocsAssistant.Application.UseCases;
using GenAiDocsAssistant.Domain.Chunking;
using GenAiDocsAssistant.Domain.Errors;
using Microsoft.Extensions.Logging.Abstractions;

namespace GenAiDocsAssistant.Application.Tests;

public class DocumentUseCaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private readonly FakeEmbedder _embedder = new();
    private readonly InMemoryRepository _repository = new();

    private IngestDocumentUseCase Ingest(int max = 60, int overlap = 0) =>
        new(new TextChunker(new ChunkingOptions(max, overlap)), _embedder, _repository, new FixedTimeProvider(Now), NullLogger<IngestDocumentUseCase>.Instance);

    [Fact]
    public async Task Ingest_embeds_every_chunk_and_saves_document_with_its_chunks()
    {
        var content = "First paragraph with some words.\n\nSecond paragraph with other words.\n\nThird paragraph closes it.";

        var document = await Ingest().ExecuteAsync("  My doc ", content, CancellationToken.None);

        var (saved, chunks) = Assert.Single(_repository.Saved);
        Assert.Equal(document, saved);
        Assert.Equal("My doc", saved.Title);
        Assert.Equal(Now, saved.CreatedAt);
        Assert.Equal(chunks.Count, saved.ChunkCount);
        Assert.True(chunks.Count >= 2);
        Assert.Equal(chunks.Select(c => c.Text), _embedder.Embedded);
        Assert.Equal(Enumerable.Range(0, chunks.Count), chunks.Select(c => c.Index));
        Assert.All(chunks, c => Assert.Equal(saved.Id, c.DocumentId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n\n  ")]
    public async Task Ingest_rejects_content_without_text_and_saves_nothing(string content)
    {
        await Assert.ThrowsAsync<EmptyDocumentException>(() => Ingest().ExecuteAsync("T", content, CancellationToken.None));

        Assert.Empty(_repository.Saved);
    }

    [Fact]
    public async Task Ingest_rejects_blank_title_before_any_persistence()
    {
        await Assert.ThrowsAsync<DomainException>(() => Ingest().ExecuteAsync(" ", "some content", CancellationToken.None));

        Assert.Empty(_repository.Saved);
    }

    [Theory]
    [InlineData("My doc")]
    [InlineData("my DOC")]
    [InlineData("   My doc\t")]
    public async Task Ingest_rejects_a_duplicate_title_ignoring_case_and_edge_spaces_before_embedding(string title)
    {
        var ingest = Ingest();
        await ingest.ExecuteAsync("My doc", "first content", CancellationToken.None);
        var embeddedBefore = _embedder.Embedded.Count;

        await Assert.ThrowsAsync<DuplicateDocumentTitleException>(() => ingest.ExecuteAsync(title, "other content", CancellationToken.None));

        Assert.Single(_repository.Saved);
        Assert.Equal(embeddedBefore, _embedder.Embedded.Count);
    }

    [Fact]
    public async Task Ingest_accepts_a_title_again_after_the_document_was_deleted()
    {
        var ingest = Ingest();
        var first = await ingest.ExecuteAsync("My doc", "first content", CancellationToken.None);
        await new DeleteDocumentUseCase(_repository, NullLogger<DeleteDocumentUseCase>.Instance).ExecuteAsync(first.Id, CancellationToken.None);

        await ingest.ExecuteAsync("My doc", "second content", CancellationToken.None);

        Assert.Single(_repository.Saved);
    }

    [Fact]
    public async Task Concurrent_ingestions_of_the_same_title_save_exactly_one_document()
    {
        var ingest = new IngestDocumentUseCase(
            new TextChunker(new ChunkingOptions(60, 0)),
            new SlowEmbedder(),
            _repository,
            new FixedTimeProvider(Now),
            NullLogger<IngestDocumentUseCase>.Instance);

        var attempts = await Task.WhenAll(Enumerable.Range(0, 4).Select(async i =>
        {
            try
            {
                await ingest.ExecuteAsync("Same title", $"content number {i}", CancellationToken.None);
                return true;
            }
            catch (DuplicateDocumentTitleException)
            {
                return false;
            }
        }));

        Assert.Equal(1, attempts.Count(ok => ok));
        Assert.Single(_repository.Saved);
    }

    [Fact]
    public async Task Delete_removes_an_existing_document()
    {
        var document = await Ingest().ExecuteAsync("T", "some content", CancellationToken.None);
        var delete = new DeleteDocumentUseCase(_repository, NullLogger<DeleteDocumentUseCase>.Instance);

        await delete.ExecuteAsync(document.Id, CancellationToken.None);

        Assert.Empty(_repository.Saved);
    }

    [Fact]
    public async Task Delete_of_unknown_document_raises_not_found()
    {
        var delete = new DeleteDocumentUseCase(_repository, NullLogger<DeleteDocumentUseCase>.Instance);
        var id = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<DocumentNotFoundException>(() => delete.ExecuteAsync(id, CancellationToken.None));

        Assert.Equal(id, error.DocumentId);
    }

    [Fact]
    public async Task List_returns_the_stored_documents()
    {
        await Ingest().ExecuteAsync("A", "alpha content", CancellationToken.None);
        await Ingest().ExecuteAsync("B", "beta content", CancellationToken.None);

        var documents = await new ListDocumentsUseCase(_repository).ExecuteAsync(CancellationToken.None);

        Assert.Equal(["A", "B"], documents.Select(d => d.Title));
    }
}
