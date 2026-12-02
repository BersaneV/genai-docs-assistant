using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.Ports;
using GenAiDocsAssistant.Domain;

namespace GenAiDocsAssistant.Application.Tests;

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

/// <summary>Embeds the text length into a 2-d vector; enough to assert wiring without any real model.</summary>
internal sealed class FakeEmbedder : IEmbeddingGenerator
{
    public List<string> Embedded { get; } = [];

    public string ModelId => "fake";

    public Task<EmbeddingVector> EmbedAsync(string text, CancellationToken cancellationToken)
    {
        Embedded.Add(text);
        return Task.FromResult(new EmbeddingVector(ModelId, new float[] { text.Length, 1 }));
    }
}

/// <summary>Yields to other work while embedding, so that unsynchronised check-then-save code would interleave.</summary>
internal sealed class SlowEmbedder : IEmbeddingGenerator
{
    public string ModelId => "slow";

    public async Task<EmbeddingVector> EmbedAsync(string text, CancellationToken cancellationToken)
    {
        await Task.Delay(30, cancellationToken);
        return new EmbeddingVector(ModelId, new float[] { text.Length, 1 });
    }
}

internal sealed class InMemoryRepository : IDocumentRepository
{
    public List<(Document Document, IReadOnlyList<Chunk> Chunks)> Saved { get; } = [];

    public Task SaveAsync(Document document, IReadOnlyList<Chunk> chunks, CancellationToken cancellationToken)
    {
        Saved.Add((document, chunks));
        return Task.CompletedTask;
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Saved.RemoveAll(s => s.Document.Id == id) > 0);

    public Task<IReadOnlyList<Document>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Document>>(Saved.Select(s => s.Document).ToList());
}

internal sealed class StubChunkStore(params ScoredChunk[] results) : IChunkStore
{
    public int? RequestedTopK { get; private set; }

    public Task<IReadOnlyList<ScoredChunk>> SearchAsync(EmbeddingVector query, int topK, CancellationToken cancellationToken)
    {
        RequestedTopK = topK;
        return Task.FromResult<IReadOnlyList<ScoredChunk>>(results);
    }
}

internal sealed class RecordingAnswerGenerator(Func<IReadOnlyList<ContextPassage>, string>? answer = null) : IAnswerGenerator
{
    public string ProviderName => "fake";

    public List<(string Question, IReadOnlyList<ContextPassage> Passages)> Calls { get; } = [];

    public Task<string> GenerateAsync(string question, IReadOnlyList<ContextPassage> passages, CancellationToken cancellationToken)
    {
        Calls.Add((question, passages));
        return Task.FromResult(answer?.Invoke(passages) ?? "answer [1]");
    }
}

internal sealed class StubDataset(params EvaluationCase[] cases) : IEvaluationDatasetSource
{
    public Task<IReadOnlyList<EvaluationCase>> LoadAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<EvaluationCase>>(cases);
}
