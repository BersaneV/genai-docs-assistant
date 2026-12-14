using GenAiDocsAssistant.Application.Models;
using System.Diagnostics;
using System.Text.Json;
using GenAiDocsAssistant.Application.Ports;
using GenAiDocsAssistant.Application.UseCases;
using GenAiDocsAssistant.Domain.Chunking;
using GenAiDocsAssistant.Infrastructure.Evaluation;
using GenAiDocsAssistant.Infrastructure.Local;
using GenAiDocsAssistant.Infrastructure.Ollama;
using GenAiDocsAssistant.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
var dataset = await new JsonEvaluationDatasetSource("data/extended/dataset.json").LoadAsync(default);
var dev = await new JsonEvaluationDatasetSource("data/eval/dataset.json").LoadAsync(default);
if (dev.Count != 36 || dataset.Count != 100 || !dataset.Take(dev.Count).SequenceEqual(dev)) throw new InvalidDataException("Unexpected split");
var report = new List<object>();
foreach (var model in args.Length == 0 ? new[] { "local", "qwen3-embedding:0.6b", "mxbai-embed-large:latest" } : args)
{
    var options = new OllamaOptions { EmbeddingModel = model };
    IEmbeddingGenerator embed = model == "local" ? new LocalEmbeddingGenerator() :
        new OllamaEmbeddingGenerator(new OllamaClient(http, options, NullLogger<OllamaClient>.Instance), options);
    var dir = Directory.CreateTempSubdirectory();
    try
    {
        var store = new SqliteStore(new SqliteOptions { Path = Path.Combine(dir.FullName, "compare.db") });
        var ingest = new IngestDocumentUseCase(new TextChunker(new ChunkingOptions()), embed, store,
            TimeProvider.System, NullLogger<IngestDocumentUseCase>.Instance);
        foreach (var file in new[] { "data/sample-docs", "data/extended/extra" }.SelectMany(f => Directory.GetFiles(f, "*.md")).Order())
            await ingest.ExecuteAsync(File.ReadLines(file).First()[2..].Trim(), File.ReadAllText(file), default);
        Console.Error.WriteLine($"Indexed {model}");
        var samples = new List<Sample>();
        foreach (var q in dataset)
        {
            var sw = Stopwatch.StartNew();
            var vec = await embed.EmbedAsync(q.Question, default);
            var candidates = await store.SearchAsync(vec, int.MaxValue, default);
            var ms = sw.Elapsed.TotalMilliseconds;
            foreach (var mode in Enum.GetValues<RetrievalMode>())
            {
                sw.Restart();
                var scores = Retrieval.Score(q.Question, candidates, mode, 4);
                _ = Retrieval.Select(scores, mode, 4, 0);
                samples.Add(new Sample(mode, q.ExpectedDocument, scores, ms + sw.Elapsed.TotalMilliseconds));
            }
        }
        foreach (var mode in Enum.GetValues<RetrievalMode>())
        {
            var rows = samples.Where(x => x.Mode == mode).ToList();
            var threshold = Enumerable.Range(0, 101).Select(i => i / 100d)
                .OrderByDescending(t => Metrics(rows.Take(dev.Count).ToArray(), t).Balanced).First();
            var test = rows.Skip(dev.Count).ToArray();
            var times = test.Select(x => x.Ms).Order().ToArray();
            report.Add(new
            {
                model,
                mode = mode.ToString(),
                threshold,
                development = Metrics(rows.Take(dev.Count).ToArray(), threshold),
                evaluation = Metrics(test, threshold),
                p50Ms = Math.Round(times[(times.Length - 1) / 2], 2),
                p95Ms = Math.Round(times[(int)Math.Ceiling(times.Length * 0.95) - 1], 2),
                errors = test.Select((row, i) => (row, i))
                    .Where(a => a.row.Title is null
                        ? a.row.Hits.Any(h => h.Score > threshold)
                        : a.row.Rank(threshold) == 0)
                    .Select(a => a.i + dev.Count + 1).ToArray()
            });
        }
    }
    finally
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        dir.Delete(true);
    }
}
Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));

static Result Metrics(Sample[] rows, double t)
{
    var ranks = rows.Where(x => x.Title != null).Select(x => x.Rank(t)).ToArray();
    var neg = rows.Length - ranks.Length;
    var refusals = rows.Count(x => x.Title == null && !x.Hits.Any(h => h.Score > t));
    var hits = ranks.Count(r => r > 0);
    return new Result(hits, ranks.Count(r => r == 1), Math.Round(ranks.Average(r => r > 0 ? 1d / r : 0), 4), refusals,
        (hits / (double)ranks.Length + refusals / (double)neg) / 2);
}
record Result(int Hit4, int Hit1, double Mrr, int Refused, double Balanced);
record Sample(RetrievalMode Mode, string? Title, IReadOnlyList<ScoredChunk> Hits, double Ms)
{
    public int Rank(double t) => Retrieval.Select(Hits, Mode, 4, t).Select(h => h.DocumentTitle).Distinct().ToList().IndexOf(Title!) + 1;
}
