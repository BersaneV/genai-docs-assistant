namespace GenAiDocsAssistant.Application.Models;

/// <summary>A retrieved chunk handed to the answer generator; <see cref="Index"/> is 1-based.</summary>
public sealed record ContextPassage(int Index, string DocumentTitle, string Text);

/// <summary>Read model returned by the vector search.</summary>
public sealed record ScoredChunk(Guid DocumentId, string DocumentTitle, int ChunkIndex, string Text, double Score);

public sealed record Citation(Guid DocumentId, string Title, int ChunkIndex, string Snippet, double Score);

/// <summary>Answer plus the retrieved passages; "[n]" in the answer refers to <c>Citations[n - 1]</c>.</summary>
public sealed record AskResult(string Answer, string Provider, IReadOnlyList<Citation> Citations);

/// <summary>
/// One evaluation question. A positive case names the document that must be retrieved; a negative case
/// (<paramref name="ExpectRefusal"/>) has no expected document and must be answered with "no relevant information".
/// </summary>
public sealed record EvaluationCase(string Question, string? ExpectedDocument = null, bool ExpectRefusal = false);

/// <param name="Rank">1-based position of the expected document among the distinct retrieved documents; null on a miss or a negative case.</param>
/// <param name="Hit">Positive cases only: the expected document was retrieved (<c>Rank</c> is not null).</param>
/// <param name="Refused">The system answered "no relevant information" (no context retrieved, or the generator said so).</param>
public sealed record EvaluationCaseResult(
    string Question,
    string? ExpectedDocument,
    bool ExpectRefusal,
    IReadOnlyList<string> RetrievedDocuments,
    bool Hit,
    int? Rank,
    bool Refused,
    bool Cited,
    string Answer);

/// <summary>
/// Retrieval metrics (hit, hit@1, MRR, cited rate) are computed over the positive cases only;
/// the refusal rate is computed over the negative cases only. Rates are 0 when their denominator is 0.
/// </summary>
public sealed record EvaluationReport(
    int Total,
    int K,
    int PositiveTotal,
    int NegativeTotal,
    int HitAtK,
    double HitRate,
    int HitAt1,
    double HitRateAt1,
    double Mrr,
    double CitedRate,
    int CorrectRefusals,
    double RefusalRate,
    IReadOnlyList<EvaluationCaseResult> Cases);
