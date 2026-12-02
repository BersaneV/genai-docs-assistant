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
        var dataset = JsonDocument.Parse(await File.ReadAllTextAsync(RepoPaths.Dataset)).RootElement.EnumerateArray().ToList();
        var negatives = dataset.Count(c => c.TryGetProperty("expectRefusal", out var e) && e.GetBoolean());
        var positives = dataset.Count - negatives;
        Assert.Equal(dataset.Count, report.GetProperty("total").GetInt32());
        Assert.Equal((positives, negatives), (report.GetProperty("positiveTotal").GetInt32(), report.GetProperty("negativeTotal").GetInt32()));
        Assert.Equal(dataset.Count, report.GetProperty("cases").GetArrayLength());

        var cases = report.GetProperty("cases").EnumerateArray().ToList();
        var hits = cases.Count(c => c.GetProperty("hit").GetBoolean());
        var hitsAt1 = cases.Count(c => c.GetProperty("rank").ValueKind == JsonValueKind.Number && c.GetProperty("rank").GetInt32() == 1);
        var refusals = cases.Count(c => c.GetProperty("expectRefusal").GetBoolean() && c.GetProperty("refused").GetBoolean());
        Assert.Equal(hits, report.GetProperty("hitAtK").GetInt32());
        Assert.Equal((double)hits / positives, report.GetProperty("hitRate").GetDouble(), 10);
        Assert.Equal(hitsAt1, report.GetProperty("hitAt1").GetInt32());
        Assert.Equal((double)hitsAt1 / positives, report.GetProperty("hitRateAt1").GetDouble(), 10);
        var mrr = cases.Where(c => c.GetProperty("rank").ValueKind == JsonValueKind.Number).Sum(c => 1.0 / c.GetProperty("rank").GetInt32()) / positives;
        Assert.Equal(mrr, report.GetProperty("mrr").GetDouble(), 10);
        Assert.Equal(refusals, report.GetProperty("correctRefusals").GetInt32());
        Assert.Equal((double)refusals / negatives, report.GetProperty("refusalRate").GetDouble(), 10);
        Assert.InRange(report.GetProperty("citedRate").GetDouble(), 0, 1);

        var positive = cases[0];
        foreach (var name in new[] { "question", "expectedDocument", "expectRefusal", "retrievedDocuments", "hit", "rank", "refused", "cited", "answer" })
        {
            Assert.True(positive.TryGetProperty(name, out _), $"case is missing '{name}'");
        }

        var negative = cases.First(c => c.GetProperty("expectRefusal").GetBoolean());
        Assert.Equal(JsonValueKind.Null, negative.GetProperty("expectedDocument").ValueKind);

        // regression guards for the local lexical retriever and the MinScore default (measured values: docs/EVALUATION.md)
        Assert.True(report.GetProperty("hitRate").GetDouble() >= 0.8, "hit@K regressed below 0.8");
        Assert.True(report.GetProperty("refusalRate").GetDouble() >= 0.8, "refusal rate regressed below 0.8");
    }

    [Fact]
    public async Task Evaluation_without_indexed_documents_misses_every_positive_and_refuses_every_negative()
    {
        using var api = new TestApi();

        var report = await (await api.CreateClient().PostAsync("/api/evaluations/run", null)).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(0, report.GetProperty("hitAtK").GetInt32());
        Assert.Equal(0.0, report.GetProperty("mrr").GetDouble());
        Assert.Equal(0.0, report.GetProperty("citedRate").GetDouble());
        Assert.Equal(report.GetProperty("negativeTotal").GetInt32(), report.GetProperty("correctRefusals").GetInt32());
        Assert.Equal(1.0, report.GetProperty("refusalRate").GetDouble());
    }

    [Fact]
    public void The_sample_data_meets_the_documented_minimums_and_references_existing_documents()
    {
        var titles = Directory.GetFiles(RepoPaths.SampleDocs, "*.md")
            .Select(f => File.ReadLines(f).First(l => l.StartsWith("# ", StringComparison.Ordinal))[2..].Trim())
            .ToHashSet<string?>();
        var cases = JsonDocument.Parse(File.ReadAllText(RepoPaths.Dataset)).RootElement.EnumerateArray().ToList();

        Assert.True(titles.Count >= 6);
        var positives = cases.Where(c => !c.TryGetProperty("expectRefusal", out _)).ToList();
        var negatives = cases.Except(positives).ToList();
        Assert.True(positives.Count >= 12);
        Assert.True(negatives.Count >= 6);
        Assert.All(positives, c => Assert.Contains(c.GetProperty("expectedDocument").GetString(), titles));
        Assert.All(negatives, c => Assert.False(c.TryGetProperty("expectedDocument", out _)));
    }
}
