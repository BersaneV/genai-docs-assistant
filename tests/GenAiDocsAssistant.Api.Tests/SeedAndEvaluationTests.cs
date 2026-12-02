using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace GenAiDocsAssistant.Api.Tests;

public class SeedAndEvaluationTests
{
    [Fact]
    public async Task Seed_is_off_by_default()
    {
        using var api = new TestApi();

        var docs = await api.CreateClient().GetFromJsonAsync<JsonElement>("/api/documents");

        Assert.Empty(docs.EnumerateArray());
    }

    [Fact]
    public async Task Seed_loads_every_sample_document_and_is_idempotent_across_restarts_on_the_same_database()
    {
        var db = Path.Combine(Path.GetTempPath(), $"genai-seed-{Guid.NewGuid():N}.db");
        try
        {
            var settings = new Dictionary<string, string> { ["Seed:Enabled"] = "true", ["Sqlite:Path"] = db };
            int firstCount;
            using (var first = new TestApi(settings))
            {
                var docs = await first.CreateClient().GetFromJsonAsync<JsonElement>("/api/documents");
                firstCount = docs.GetArrayLength();
                Assert.Equal(Directory.GetFiles(RepoPaths.SampleDocs, "*.md").Length, firstCount);
                Assert.All(docs.EnumerateArray(), d => Assert.True(d.GetProperty("chunkCount").GetInt32() >= 1));
            }

            using var second = new TestApi(settings);
            var again = await second.CreateClient().GetFromJsonAsync<JsonElement>("/api/documents");
            Assert.Equal(firstCount, again.GetArrayLength());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(db);
        }
    }

    [Fact]
    public async Task Evaluation_runs_the_dataset_offline_and_reports_metrics_per_case()
    {
        using var api = new TestApi(new() { ["Seed:Enabled"] = "true" });
        var client = api.CreateClient();

        var response = await client.PostAsync("/api/evaluations/run", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<JsonElement>();
        var datasetSize = JsonDocument.Parse(await File.ReadAllTextAsync(RepoPaths.Dataset)).RootElement.GetArrayLength();
        Assert.Equal(datasetSize, report.GetProperty("total").GetInt32());
        Assert.Equal(datasetSize, report.GetProperty("cases").GetArrayLength());
        var hits = report.GetProperty("cases").EnumerateArray().Count(c => c.GetProperty("hit").GetBoolean());
        Assert.Equal(hits, report.GetProperty("hitAtK").GetInt32());
        Assert.Equal((double)hits / datasetSize, report.GetProperty("hitRate").GetDouble(), 10);
        Assert.InRange(report.GetProperty("citedRate").GetDouble(), 0, 1);
        var first = report.GetProperty("cases")[0];
        foreach (var name in new[] { "question", "expectedDocument", "retrievedDocuments", "hit", "answer" })
        {
            Assert.True(first.TryGetProperty(name, out _), $"case is missing '{name}'");
        }

        // regression guard for the local lexical retriever (the measured value is recorded in docs/EVALUATION.md)
        Assert.True(report.GetProperty("hitRate").GetDouble() >= 0.75, "hit@K regressed below 0.75");
    }

    [Fact]
    public async Task Evaluation_without_indexed_documents_counts_every_case_as_a_miss()
    {
        using var api = new TestApi();

        var report = await (await api.CreateClient().PostAsync("/api/evaluations/run", null)).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(0, report.GetProperty("hitAtK").GetInt32());
        Assert.Equal(0.0, report.GetProperty("citedRate").GetDouble());
    }

    [Fact]
    public void The_sample_data_meets_the_documented_minimums_and_references_existing_documents()
    {
        var titles = Directory.GetFiles(RepoPaths.SampleDocs, "*.md")
            .Select(f => File.ReadLines(f).First(l => l.StartsWith("# ", StringComparison.Ordinal))[2..].Trim())
            .ToHashSet<string?>();
        var cases = JsonDocument.Parse(File.ReadAllText(RepoPaths.Dataset)).RootElement.EnumerateArray().ToList();

        Assert.True(titles.Count >= 6);
        Assert.True(cases.Count >= 12);
        Assert.All(cases, c => Assert.Contains(c.GetProperty("expectedDocument").GetString(), titles));
    }
}
