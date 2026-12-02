namespace GenAiDocsAssistant.Application.Models;

/// <summary>A retrieved chunk handed to the answer generator; <see cref="Index"/> is 1-based.</summary>
public sealed record ContextPassage(int Index, string DocumentTitle, string Text);

/// <summary>Read model returned by the vector search.</summary>
public sealed record ScoredChunk(Guid DocumentId, string DocumentTitle, int ChunkIndex, string Text, double Score);

public sealed record Citation(Guid DocumentId, string Title, int ChunkIndex, string Snippet, double Score);

/// <summary>Answer plus the retrieved passages; "[n]" in the answer refers to <c>Citations[n - 1]</c>.</summary>
public sealed record AskResult(string Answer, string Provider, IReadOnlyList<Citation> Citations);

public sealed record EvaluationCase(string Question, string ExpectedDocument);

public sealed record EvaluationCaseResult(
    string Question,
    string ExpectedDocument,
    IReadOnlyList<string> RetrievedDocuments,
    bool Hit,
    bool Cited,
    string Answer);

public sealed record EvaluationReport(
    int Total,
    int K,
    int HitAtK,
    double HitRate,
    double CitedRate,
    IReadOnlyList<EvaluationCaseResult> Cases);
