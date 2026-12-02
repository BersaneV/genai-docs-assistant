using GenAiDocsAssistant.Api.Configuration;
using GenAiDocsAssistant.Application.UseCases;

namespace GenAiDocsAssistant.Api;

/// <summary>Loads the sample documents when <c>Seed:Enabled</c> is true. Idempotent by title (case-insensitive, like the ingestion rule); failures are logged, not fatal.</summary>
public sealed class SeedHostedService(
    SeedOptions options,
    ListDocumentsUseCase list,
    IngestDocumentUseCase ingest,
    ILogger<SeedHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!options.Enabled)
        {
            return;
        }

        try
        {
            var directory = PathResolver.Resolve(options.Path);
            var existing = (await list.ExecuteAsync(cancellationToken)).Select(d => d.Title).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var added = 0;
            foreach (var file in Directory.EnumerateFiles(directory, "*.md").Order(StringComparer.Ordinal))
            {
                var content = await File.ReadAllTextAsync(file, cancellationToken);
                var title = TitleOf(content) ?? Path.GetFileNameWithoutExtension(file);
                if (!existing.Add(title))
                {
                    continue;
                }

                await ingest.ExecuteAsync(title, content, cancellationToken);
                added++;
            }

            logger.LogInformation("Seed finished: {Added} documents added", added);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Seed failed; the API keeps running without the sample documents");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static string? TitleOf(string markdown) =>
        markdown.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal))?[2..].Trim();
}

public static class PathResolver
{
    /// <summary>Relative paths resolve against the application directory, where the data files are copied on build/publish.</summary>
    public static string Resolve(string path) => Path.IsPathRooted(path) ? path : Path.Combine(AppContext.BaseDirectory, path);
}
