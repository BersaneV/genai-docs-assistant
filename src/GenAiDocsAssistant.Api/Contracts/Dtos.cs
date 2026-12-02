namespace GenAiDocsAssistant.Api.Contracts;

// Border contracts: kept apart from Domain/Application types and mapped explicitly in the endpoints.
// Request members are nullable so that a missing field yields a field-level validation error instead of a binding failure.
public sealed record IngestDocumentRequest(string? Title, string? Content);

public sealed record DocumentCreatedResponse(Guid Id, string Title, int ChunkCount);

public sealed record DocumentResponse(Guid Id, string Title, int ChunkCount, DateTimeOffset CreatedAt);

public sealed record AskRequest(string? Question, int? TopK);

public sealed record CitationResponse(Guid DocumentId, string Title, int ChunkIndex, string Snippet, double Score);

public sealed record AskResponse(string Answer, string Provider, IReadOnlyList<CitationResponse> Citations);

public sealed record EvaluationCaseResponse(
    string Question,
    string? ExpectedDocument,
    bool ExpectRefusal,
    IReadOnlyList<string> RetrievedDocuments,
    bool Hit,
    int? Rank,
    bool Refused,
    bool Cited,
    string Answer);

public sealed record EvaluationResponse(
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
    IReadOnlyList<EvaluationCaseResponse> Cases);

public sealed record HealthResponse(string Status, string Provider);
