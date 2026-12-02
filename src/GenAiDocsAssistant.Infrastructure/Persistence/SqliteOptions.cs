namespace GenAiDocsAssistant.Infrastructure.Persistence;

public sealed class SqliteOptions
{
    public string Path { get; init; } = "genai-docs.db";
}
