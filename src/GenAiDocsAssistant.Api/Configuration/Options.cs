namespace GenAiDocsAssistant.Api.Configuration;

public sealed class RagOptions
{
    public GenAiDocsAssistant.Application.UseCases.RetrievalMode Mode { get; init; }
    public int ChunkSize { get; init; } = 800;

    public int ChunkOverlap { get; init; } = 120;

    public int DefaultTopK { get; init; } = 4;

    /// <summary>Explicit cosine cutoff; when unset, <see cref="MinScoreByProvider"/> decides (the scale depends on the embedding model).</summary>
    public double? MinScore { get; init; }

    /// <summary>Default cutoff per <c>Ai:Provider</c> (case-insensitive). A provider that is not listed gets 0 (no cutoff beyond "positive").</summary>
    public Dictionary<string, double> MinScoreByProvider { get; init; } = [];

    public double ResolveMinScore(string provider) =>
        MinScore ?? MinScoreByProvider.FirstOrDefault(p => string.Equals(p.Key, provider, StringComparison.OrdinalIgnoreCase)).Value;
}

public sealed class SeedOptions
{
    public bool Enabled { get; init; }

    public string Path { get; init; } = "data/sample-docs";
}

public sealed class EvaluationOptions
{
    public string DatasetPath { get; init; } = "data/eval/dataset.json";
}

public sealed class RateLimitOptions
{
    public int PermitLimit { get; init; } = 60;

    /// <summary>Stricter limit for the endpoints that call the AI provider (ask and evaluation).</summary>
    public int AiPermitLimit { get; init; } = 20;

    public int WindowSeconds { get; init; } = 60;
}
