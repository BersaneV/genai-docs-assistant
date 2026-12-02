using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.UseCases;
using Microsoft.Extensions.Logging.Abstractions;

namespace GenAiDocsAssistant.Application.Tests;

public class RunEvaluationUseCaseTests
{
    private static RunEvaluationUseCase Build(IReadOnlyList<ScoredChunk> retrieved, Func<IReadOnlyList<ContextPassage>, string> answer, params EvaluationCase[] cases)
    {
        var ask = new AskQuestionUseCase(
            new FakeEmbedder(),
            new StubChunkStore([.. retrieved]),
            new RecordingAnswerGenerator(answer),
            new AskOptions(),
            NullLogger<AskQuestionUseCase>.Instance);
        return new RunEvaluationUseCase(new StubDataset(cases), ask);
    }

    private static ScoredChunk Chunk(string title) => new(Guid.NewGuid(), title, 0, "text", 0.5);

    [Fact]
    public async Task Computes_hit_and_cited_metrics_per_case_and_overall()
    {
        var evaluation = Build(
            [Chunk("Alpha"), Chunk("Beta")],
            passages => "grounded [1]",
            new EvaluationCase("q1", "Alpha"),
            new EvaluationCase("q2", "Gamma"));

        var report = await evaluation.ExecuteAsync(4, CancellationToken.None);

        Assert.Equal(2, report.Total);
        Assert.Equal(4, report.K);
        Assert.Equal(1, report.HitAtK);
        Assert.Equal(0.5, report.HitRate);
        Assert.Equal(1.0, report.CitedRate);
        Assert.True(report.Cases[0].Hit);
        Assert.False(report.Cases[1].Hit);
        Assert.Equal(["Alpha", "Beta"], report.Cases[0].RetrievedDocuments);
    }

    [Fact]
    public async Task Hit_matching_ignores_case_and_retrieved_titles_are_distinct()
    {
        var evaluation = Build([Chunk("Alpha"), Chunk("Alpha")], _ => "x [1]", new EvaluationCase("q", "alpha"));

        var report = await evaluation.ExecuteAsync(3, CancellationToken.None);

        Assert.True(report.Cases[0].Hit);
        Assert.Equal(["Alpha"], report.Cases[0].RetrievedDocuments);
    }

    [Theory]
    [InlineData("no marker at all", false)]
    [InlineData("points to a missing passage [7]", false)]
    [InlineData("points to a zero index [0]", false)]
    [InlineData("valid marker [2] among text", true)]
    [InlineData("multiple [3][1]", true)]
    public async Task Answer_counts_as_cited_only_with_a_marker_of_an_existing_passage(string answer, bool expected)
    {
        var evaluation = Build([Chunk("A"), Chunk("B"), Chunk("C")], _ => answer, new EvaluationCase("q", "A"));

        var report = await evaluation.ExecuteAsync(3, CancellationToken.None);

        Assert.Equal(expected, report.Cases[0].Cited);
        Assert.Equal(expected ? 1.0 : 0.0, report.CitedRate);
    }

    [Fact]
    public async Task Case_without_retrieved_context_is_a_miss_and_not_cited()
    {
        var evaluation = Build([], _ => "unused", new EvaluationCase("q", "A"));

        var report = await evaluation.ExecuteAsync(3, CancellationToken.None);

        Assert.False(report.Cases[0].Hit);
        Assert.False(report.Cases[0].Cited);
        Assert.Equal(AskQuestionUseCase.NoContextAnswer, report.Cases[0].Answer);
    }

    [Fact]
    public async Task Empty_dataset_yields_zero_rates_without_dividing_by_zero()
    {
        var report = await Build([], _ => "x").ExecuteAsync(3, CancellationToken.None);

        Assert.Equal((0, 0.0, 0.0), (report.Total, report.HitRate, report.CitedRate));
    }
}
