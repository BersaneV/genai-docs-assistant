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
        Assert.Equal((2, 1), (report.PositiveTotal, report.HitAt1));
        Assert.Equal(1, report.Cases[0].Rank);
        Assert.Equal(0, report.NegativeTotal);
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

        Assert.Equal((0, 0.0, 0.0, 0.0, 0.0), (report.Total, report.HitRate, report.CitedRate, report.Mrr, report.RefusalRate));
    }

    [Fact]
    public async Task Rank_hit_at_one_and_mrr_are_computed_over_the_positive_cases_only()
    {
        var evaluation = Build(
            [Chunk("Alpha"), Chunk("Beta"), Chunk("Beta"), Chunk("Gamma")],
            _ => "grounded [1]",
            new EvaluationCase("q1", "Alpha"),
            new EvaluationCase("q2", "Beta"),
            new EvaluationCase("q3", "Gamma"),
            new EvaluationCase("q4", "Delta"),
            new EvaluationCase("out of scope", ExpectRefusal: true));

        var report = await evaluation.ExecuteAsync(4, CancellationToken.None);

        Assert.Equal([1, 2, 3, null, null], report.Cases.Select(c => c.Rank));
        Assert.Equal((5, 4, 1), (report.Total, report.PositiveTotal, report.NegativeTotal));
        Assert.Equal((3, 0.75), (report.HitAtK, report.HitRate));
        Assert.Equal((1, 0.25), (report.HitAt1, report.HitRateAt1));
        Assert.Equal((1.0 + 1.0 / 2 + 1.0 / 3) / 4, report.Mrr, 10);
        Assert.Equal(1.0, report.CitedRate); // cited only checks the marker, so a miss (q4) can still be cited
    }

    [Fact]
    public async Task Negative_cases_count_as_correct_refusals_only_when_the_system_declines_to_answer()
    {
        var declining = Build([], _ => "unused", new EvaluationCase("q1", ExpectRefusal: true), new EvaluationCase("q2", ExpectRefusal: true));
        var answering = Build([Chunk("Alpha")], _ => "confident [1]", new EvaluationCase("q1", ExpectRefusal: true), new EvaluationCase("q2", ExpectRefusal: true));

        var refused = await declining.ExecuteAsync(3, CancellationToken.None);
        var answered = await answering.ExecuteAsync(3, CancellationToken.None);

        Assert.Equal((2, 1.0), (refused.CorrectRefusals, refused.RefusalRate));
        Assert.All(refused.Cases, c => Assert.True(c.Refused && c.ExpectRefusal && !c.Hit && c.Rank is null));
        Assert.Equal((0, 0.0), (answered.CorrectRefusals, answered.RefusalRate));
        Assert.All(answered.Cases, c => Assert.False(c.Refused));
        Assert.Equal((0, 0.0, 0.0, 0.0), (answered.HitAtK, answered.HitRate, answered.CitedRate, answered.Mrr));
    }

    [Fact]
    public async Task A_generator_that_declines_with_the_standard_message_counts_as_a_refusal()
    {
        var evaluation = Build([Chunk("Alpha")], _ => $"  {AskQuestionUseCase.NoContextAnswer} ", new EvaluationCase("q", ExpectRefusal: true));

        var report = await evaluation.ExecuteAsync(3, CancellationToken.None);

        Assert.True(report.Cases[0].Refused);
        Assert.Equal(1.0, report.RefusalRate);
    }
}
