namespace GenAiDocsAssistant.Api.Configuration;

public sealed class RagOptions
{
    public int ChunkSize { get; init; } = 800;

    public int ChunkOverlap { get; init; } = 120;

    public int DefaultTopK { get; init; } = 4;

    public double MinScore { get; init; }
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
