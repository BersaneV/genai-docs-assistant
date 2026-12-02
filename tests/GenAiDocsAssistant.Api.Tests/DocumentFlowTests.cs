using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace GenAiDocsAssistant.Api.Tests;

public sealed class DocumentFlowTests : IDisposable
{
    private readonly TestApi _api = new();

    public void Dispose() => _api.Dispose();

    private const string Content =
        "Error budgets define how much unreliability a service may have.\n\n" +
        "When the error budget is exhausted the team slows feature releases and invests in reliability.";

    [Fact]
    public async Task Health_reports_the_active_provider()
    {
        var response = await _api.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ok", json.GetProperty("status").GetString());
        Assert.Equal("local", json.GetProperty("provider").GetString());
    }

    [Fact]
    public async Task Ingest_ask_and_delete_work_end_to_end()
    {
        var client = _api.CreateClient();

        // ingest
        var created = await client.PostAsJsonAsync("/api/documents", new { title = "SRE notes", content = Content });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdJson = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = createdJson.GetProperty("id").GetGuid();
        Assert.Equal($"/api/documents/{id}", created.Headers.Location?.OriginalString);
        Assert.Equal("SRE notes", createdJson.GetProperty("title").GetString());
        Assert.True(createdJson.GetProperty("chunkCount").GetInt32() >= 1);

        // list
        var listed = await client.GetFromJsonAsync<JsonElement>("/api/documents");
        var item = Assert.Single(listed.EnumerateArray());
        Assert.Equal(id, item.GetProperty("id").GetGuid());
        Assert.True(item.TryGetProperty("createdAt", out _));

        // ask
        var ask = await client.PostAsJsonAsync("/api/ask", new { question = "What happens when the error budget is exhausted?", topK = 3 });
        Assert.Equal(HttpStatusCode.OK, ask.StatusCode);
        var answer = await ask.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("local", answer.GetProperty("provider").GetString());
        Assert.Contains("[1]", answer.GetProperty("answer").GetString());
        var citation = answer.GetProperty("citations")[0];
        Assert.Equal(id, citation.GetProperty("documentId").GetGuid());
        Assert.Equal("SRE notes", citation.GetProperty("title").GetString());
        Assert.True(citation.GetProperty("score").GetDouble() > 0);
        Assert.False(string.IsNullOrWhiteSpace(citation.GetProperty("snippet").GetString()));
        Assert.True(citation.TryGetProperty("chunkIndex", out _));

        // delete
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/documents/{id}")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/api/documents")).EnumerateArray());

        // after delete there is nothing to cite
        var after = await (await client.PostAsJsonAsync("/api/ask", new { question = "What happens when the error budget is exhausted?" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(after.GetProperty("citations").EnumerateArray());
        Assert.Contains("could not find", after.GetProperty("answer").GetString());
    }

    [Theory]
    [InlineData("SRE notes")]
    [InlineData("  sre NOTES ")]
    public async Task Ingesting_a_duplicate_title_returns_409_problem_details_and_keeps_a_single_document(string title)
    {
        var client = _api.CreateClient();
        await _api.IngestAsync(client, "SRE notes", Content);

        var response = await client.PostAsJsonAsync("/api/documents", new { title, content = "Different text about something else." });

        var problem = await ProblemAssert.IsProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal("A document with this title already exists.", problem.GetProperty("detail").GetString());
        Assert.False(response.Headers.Contains("Location"));
        Assert.Single((await client.GetFromJsonAsync<JsonElement>("/api/documents")).EnumerateArray());
    }

    [Fact]
    public async Task Deleting_an_unknown_document_returns_404_problem_details()
    {
        var response = await _api.CreateClient().DeleteAsync($"/api/documents/{Guid.NewGuid()}");

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Deleting_with_a_malformed_id_returns_404_problem_details()
    {
        var response = await _api.CreateClient().DeleteAsync("/api/documents/not-a-guid");

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Unknown_routes_return_problem_details_instead_of_an_empty_body()
    {
        var response = await _api.CreateClient().GetAsync("/api/nope");

        await ProblemAssert.IsProblemAsync(response, HttpStatusCode.NotFound);
    }
}
