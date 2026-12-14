using System.Net.Http.Json;
using System.Text.Json;
using GenAiDocsAssistant.Api.Configuration;
using GenAiDocsAssistant.Application.UseCases;

namespace GenAiDocsAssistant.Api.Tests;

public class MinScoreTests
{
    // Out of scope for the sample corpus; its best chunk scores about 0.096 with the Local embedder (see docs/EVALUATION.md).
    private const string OutOfScope = "Who won the football world cup in 2018?";
    private const string InScope = "What is the role of the incident commander?";

    private static async Task<JsonElement> AskAsync(TestApi api, string question) =>
        await (await api.CreateClient().PostAsJsonAsync("/api/ask", new { question })).Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task The_local_default_cutoff_refuses_an_out_of_scope_question_and_still_answers_an_in_scope_one()
    {
        using var api = new TestApi(new() { ["Seed:Enabled"] = "true" });

        var refused = await AskAsync(api, OutOfScope);
        var answered = await AskAsync(api, InScope);

        Assert.Equal(AskQuestionUseCase.NoContextAnswer, refused.GetProperty("answer").GetString());
        Assert.Empty(refused.GetProperty("citations").EnumerateArray());
        Assert.NotEmpty(answered.GetProperty("citations").EnumerateArray());
    }

    [Fact]
    public async Task An_explicit_Rag_MinScore_overrides_the_provider_default()
    {
        using var api = new TestApi(new() { ["Seed:Enabled"] = "true", ["Rag:MinScore"] = "0" });

        var answer = await AskAsync(api, OutOfScope);

        Assert.NotEmpty(answer.GetProperty("citations").EnumerateArray());
    }

    [Theory]
    [InlineData("Local", null, 0.12)]
    [InlineData("local", null, 0.12)]
    [InlineData("Ollama", null, 0.55)]
    [InlineData("Unlisted", null, 0.0)]
    [InlineData("Local", 0.3, 0.3)]
    [InlineData("Ollama", 0.0, 0.0)]
    public void The_cutoff_is_the_explicit_value_or_the_default_of_the_provider(string provider, double? explicitValue, double expected)
    {
        var options = new RagOptions
        {
            MinScore = explicitValue,
            MinScoreByProvider = new() { ["Local"] = 0.12, ["Ollama"] = 0.55 },
        };

        Assert.Equal(expected, options.ResolveMinScore(provider));
    }

    [Theory]
    [InlineData("Hybrid")]
    [InlineData("HybridReranked")]
    public async Task Hybrid_modes_apply_the_configured_threshold(string mode)
    {
        using var api = new TestApi(new() { ["Seed:Enabled"] = "true", ["Rag:Mode"] = mode, ["Rag:MinScore"] = "0.16" });
        var answer = await AskAsync(api, InScope);
        Assert.Contains(answer.GetProperty("citations").EnumerateArray(),
            c => c.GetProperty("title").GetString() == "Incident Response Playbook");
    }
}
