using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GenAiDocsAssistant.Api.Tests;

public static class RepoPaths
{
    public static string Root { get; } = FindRoot();

    public static string SampleDocs => Path.Combine(Root, "data", "sample-docs");

    public static string Dataset => Path.Combine(Root, "data", "eval", "dataset.json");

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GenAiDocsAssistant.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}

/// <summary>In-process API with a throwaway SQLite file and the Local provider.</summary>
public sealed class TestApi : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"genai-api-{Guid.NewGuid():N}.db");
    private readonly Dictionary<string, string> _settings;
    private readonly Action<IServiceCollection>? _services;

    public TestApi(Dictionary<string, string>? settings = null, Action<IServiceCollection>? services = null)
    {
        _settings = settings ?? [];
        _services = services;
    }

    public List<string> LogMessages { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Sqlite:Path", _dbPath);
        builder.UseSetting("Seed:Path", RepoPaths.SampleDocs);
        builder.UseSetting("Evaluation:DatasetPath", RepoPaths.Dataset);
        builder.UseSetting("RateLimit:PermitLimit", "1000");
        builder.UseSetting("RateLimit:AiPermitLimit", "1000");
        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureLogging(l => l.AddProvider(new CapturingLoggerProvider(LogMessages)));
        builder.ConfigureServices(s => _services?.Invoke(s));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
        {
            File.Delete(f);
        }
    }

    public async Task<Guid> IngestAsync(HttpClient client, string title, string content)
    {
        var response = await client.PostAsJsonAsync("/api/documents", new { title, content });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<IdOnly>())!.Id;
    }

    public sealed record IdOnly(Guid Id);
}

internal sealed class CapturingLoggerProvider(List<string> sink) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new Capture(sink);

    public void Dispose()
    {
    }

    private sealed class Capture(List<string> sink) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (sink)
            {
                sink.Add(formatter(state, exception) + (exception?.ToString() ?? string.Empty));
            }
        }
    }
}
