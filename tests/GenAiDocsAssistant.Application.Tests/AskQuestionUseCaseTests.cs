using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.UseCases;
using GenAiDocsAssistant.Domain.Errors;
using Microsoft.Extensions.Logging.Abstractions;

namespace GenAiDocsAssistant.Application.Tests;

public class AskQuestionUseCaseTests
{
    private static readonly Guid DocA = Guid.NewGuid();
    private static readonly Guid DocB = Guid.NewGuid();

    private static AskQuestionUseCase Build(StubChunkStore store, RecordingAnswerGenerator generator, double minScore = 0) =>
        new(new FakeEmbedder(), store, generator, new AskOptions(minScore), NullLogger<AskQuestionUseCase>.Instance);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Blank_question_is_rejected(string question)
    {
        var ask = Build(new StubChunkStore(), new RecordingAnswerGenerator());
        await Assert.ThrowsAsync<DomainException>(() => ask.ExecuteAsync(question, 3, CancellationToken.None));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(11)]
    public async Task TopK_outside_the_allowed_range_is_rejected(int topK)
    {
        var ask = Build(new StubChunkStore(), new RecordingAnswerGenerator());
        await Assert.ThrowsAsync<DomainException>(() => ask.ExecuteAsync("q", topK, CancellationToken.None));
    }

    [Fact]
    public async Task Without_retrieved_context_the_generator_is_not_called()
    {
        var generator = new RecordingAnswerGenerator();

        var result = await Build(new StubChunkStore(), generator).ExecuteAsync("q", 3, CancellationToken.None);

        Assert.Equal(AskQuestionUseCase.NoContextAnswer, result.Answer);
        Assert.Empty(result.Citations);
        Assert.Empty(generator.Calls);
        Assert.Equal("fake", result.Provider);
    }

    [Fact]
    public async Task Passages_are_numbered_from_one_in_ranking_order_and_mapped_to_citations()
    {
        var store = new StubChunkStore(
            new ScoredChunk(DocA, "Doc A", 2, "text of a", 0.9),
            new ScoredChunk(DocB, "Doc B", 0, "text of b", 0.4));
        var generator = new RecordingAnswerGenerator();

        var result = await Build(store, generator).ExecuteAsync("question?", 2, CancellationToken.None);

        var call = Assert.Single(generator.Calls);
        Assert.Equal("question?", call.Question);
        Assert.Equal([1, 2], call.Passages.Select(p => p.Index));
        Assert.Equal(["Doc A", "Doc B"], call.Passages.Select(p => p.DocumentTitle));
        Assert.Equal(2, store.RequestedTopK);
        Assert.Equal("answer [1]", result.Answer);
        Assert.Equal([DocA, DocB], result.Citations.Select(c => c.DocumentId));
        Assert.Equal([2, 0], result.Citations.Select(c => c.ChunkIndex));
        Assert.Equal([0.9, 0.4], result.Citations.Select(c => c.Score));
    }

    [Fact]
    public async Task Chunks_at_or_below_the_minimum_score_are_not_used_as_context()
    {
        var store = new StubChunkStore(
            new ScoredChunk(DocA, "Doc A", 0, "kept", 0.5),
            new ScoredChunk(DocB, "Doc B", 0, "dropped", 0.1),
            new ScoredChunk(DocB, "Doc B", 1, "zero", 0.0));
        var generator = new RecordingAnswerGenerator();

        var result = await Build(store, generator, minScore: 0.1).ExecuteAsync("q", 3, CancellationToken.None);

        Assert.Equal(["Doc A"], result.Citations.Select(c => c.Title));
    }

    [Fact]
    public async Task Long_chunk_text_is_truncated_in_the_snippet()
    {
        var store = new StubChunkStore(new ScoredChunk(DocA, "Doc A", 0, new string('x', 1000), 0.5));

        var result = await Build(store, new RecordingAnswerGenerator()).ExecuteAsync("q", 1, CancellationToken.None);

        var snippet = result.Citations[0].Snippet;
        Assert.True(snippet.Length <= AskQuestionUseCase.SnippetLength + 3);
        Assert.EndsWith("...", snippet);
    }

    [Fact]
    public async Task Provider_failures_propagate_to_the_caller()
    {
        var store = new StubChunkStore(new ScoredChunk(DocA, "Doc A", 0, "t", 0.5));
        var generator = new RecordingAnswerGenerator(_ => throw new AiProviderException("down"));

        await Assert.ThrowsAsync<AiProviderException>(() => Build(store, generator).ExecuteAsync("q", 1, CancellationToken.None));
    }
}
