using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Infrastructure.Local;

namespace GenAiDocsAssistant.Infrastructure.Tests;

public class LocalProviderTests
{
    private readonly LocalEmbeddingGenerator _embedder = new();
    private readonly ExtractiveAnswerGenerator _answers = new();

    [Fact]
    public async Task Embeddings_are_deterministic_unit_vectors_of_fixed_dimension()
    {
        var a = await _embedder.EmbedAsync("Error budgets allow some unreliability.", default);
        var b = await _embedder.EmbedAsync("Error budgets allow some unreliability.", default);

        Assert.Equal(LocalEmbeddingGenerator.Dimension, a.Dimension);
        Assert.Equal(_embedder.ModelId, a.ModelId);
        Assert.Equal(a.Values.ToArray(), b.Values.ToArray());
        Assert.Equal(1.0, a.CosineSimilarity(a), 6);
        Assert.Equal(1.0, a.Values.ToArray().Sum(v => (double)v * v), 5);
    }

    [Fact]
    public async Task Related_text_is_more_similar_than_unrelated_text()
    {
        var query = await _embedder.EmbedAsync("How do indexes speed up database queries?", default);
        var related = await _embedder.EmbedAsync("An index lets the database find rows without scanning the whole table in queries.", default);
        var unrelated = await _embedder.EmbedAsync("Spot capacity is cheaper but can be reclaimed at short notice.", default);

        Assert.True(query.CosineSimilarity(related) > query.CosineSimilarity(unrelated));
    }

    [Fact]
    public async Task Stemming_makes_word_forms_match()
    {
        var singular = await _embedder.EmbedAsync("budget", default);
        var plural = await _embedder.EmbedAsync("budgets", default);

        Assert.Equal(1.0, singular.CosineSimilarity(plural), 6);
    }

    [Theory]
    [InlineData("")]
    [InlineData("the and of")]
    public async Task Text_without_meaningful_tokens_embeds_to_the_zero_vector(string text)
    {
        var vector = await _embedder.EmbedAsync(text, default);

        Assert.All(vector.Values.ToArray(), v => Assert.Equal(0f, v));
    }

    private static List<ContextPassage> Passages(params string[] texts) =>
        texts.Select((t, i) => new ContextPassage(i + 1, $"Doc {i + 1}", t)).ToList();

    [Fact]
    public async Task Answer_uses_the_best_matching_sentences_and_cites_their_passages()
    {
        var passages = Passages(
            "Unrelated opening sentence. The error budget is the amount of unreliability the SLO allows.",
            "Spot capacity is cheaper. Another filler sentence.");

        var answer = await _answers.GenerateAsync("What is the error budget?", passages, default);

        Assert.Equal("The error budget is the amount of unreliability the SLO allows. [1]", answer);
    }

    [Fact]
    public async Task Answer_is_limited_to_three_sentences_in_passage_order()
    {
        var passages = Passages(
            "Budget alpha. Budget beta.",
            "Budget gamma. Budget delta.");

        var answer = await _answers.GenerateAsync("budget", passages, default);

        Assert.Equal(3, answer.Split("[", StringSplitOptions.RemoveEmptyEntries).Length - 1);
        Assert.Equal("Budget alpha. [1] Budget beta. [1] Budget gamma. [2]", answer);
    }

    [Fact]
    public async Task Markdown_headings_and_repeated_overlap_sentences_are_not_used()
    {
        var passages = Passages(
            "## Error budgets\n\nThe error budget limits risk.",
            "The error budget limits risk.\nA second fact about budget.");

        var answer = await _answers.GenerateAsync("error budget", passages, default);

        Assert.DoesNotContain("##", answer);
        Assert.DoesNotContain("Error budgets [", answer);
        Assert.Equal(1, answer.Split("The error budget limits risk.").Length - 1);
    }

    [Fact]
    public async Task Without_any_matching_term_the_answer_falls_back_to_the_first_sentence()
    {
        var answer = await _answers.GenerateAsync("zzzz qqqq", Passages("First sentence here. Second one."), default);

        Assert.Equal("First sentence here. [1]", answer);
    }

    [Fact]
    public void Provider_is_named_local()
    {
        Assert.Equal("local", _answers.ProviderName);
    }
}
