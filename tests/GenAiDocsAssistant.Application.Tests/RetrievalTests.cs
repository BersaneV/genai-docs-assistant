using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.UseCases;
using Microsoft.Extensions.Logging.Abstractions;

namespace GenAiDocsAssistant.Application.Tests;

public class RetrievalTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly ScoredChunk[] Rows = [
        new(A, "First", 0, "computing costs", 0.8),
        new(A, "First", 1, "compute allocation", 0.75),
        new(B, "Second", 0, "book renewal", 0.6)
    ];

    [Fact]
    public void Matching_text_can_rescue_a_chunk_outside_the_vector_top_k()
    {
        var ranked = Retrieval.Rank("book renewal", Rows, RetrievalMode.Hybrid, 1, 0.65);
        Assert.Equal(B, Assert.Single(ranked).DocumentId);
        Assert.Equal(0.7, ranked[0].Score, 8);
        Assert.Equal(0.6, Rows[2].Score);
    }

    [Fact]
    public void Reranking_keeps_one_passage_per_source_before_duplicates()
    {
        var ranked = Retrieval.Rank("the", Rows, RetrievalMode.HybridReranked, 3, 0);
        Assert.Equal(new[] { A, B, A }, ranked.Select(r => r.DocumentId));
        Assert.Equal(new[] { 0, 0, 1 }, ranked.Select(r => r.ChunkIndex));
    }

    [Fact]
    public void Below_threshold_sources_cannot_displace_a_second_eligible_passage()
    {
        var ranked = Retrieval.Rank("the", Rows, RetrievalMode.HybridReranked, 2, 0.65);
        Assert.Equal(new[] { 0, 1 }, ranked.Select(x => x.ChunkIndex));
        Assert.All(ranked, x => Assert.Equal(A, x.DocumentId));
    }

    [Theory]
    [InlineData(RetrievalMode.Vector)]
    [InlineData(RetrievalMode.Hybrid)]
    [InlineData(RetrievalMode.HybridReranked)]
    public void Threshold_is_exclusive_even_with_empty_vocabulary(RetrievalMode mode)
    {
        Assert.Empty(Retrieval.Rank("the", Rows, mode, 4, 0.8));
        Assert.Empty(Retrieval.Rank("query", [], mode, 4, 0));
    }

    [Fact]
    public async Task Ask_uses_the_reordered_context_and_citation_order()
    {
        var ask = new AskQuestionUseCase(new FakeEmbedder(), new StubChunkStore(Rows),
            new RecordingAnswerGenerator(p => p[0].DocumentTitle + " [1]"),
            new AskOptions(0.4, RetrievalMode.Hybrid), NullLogger<AskQuestionUseCase>.Instance);
        var result = await ask.ExecuteAsync("book renewal", 1, default);
        Assert.Equal("Second [1]", result.Answer);
        Assert.Equal(B, Assert.Single(result.Citations).DocumentId);
    }
}
