namespace GenAiDocsAssistant.Domain.Chunking;

/// <param name="MaxChars">Maximum characters per chunk, overlap included.</param>
/// <param name="OverlapChars">Approximate tail of the previous chunk repeated at the start of the next one.</param>
public sealed record ChunkingOptions(int MaxChars = 800, int OverlapChars = 120);
