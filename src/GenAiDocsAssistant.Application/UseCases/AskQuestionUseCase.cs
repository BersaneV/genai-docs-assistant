using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.Ports;
using GenAiDocsAssistant.Domain.Errors;
using Microsoft.Extensions.Logging;

namespace GenAiDocsAssistant.Application.UseCases;

/// <param name="MinScore">Chunks with retrieval score at or below this value are not used as context.</param>
public sealed record AskOptions(double MinScore = 0.0, RetrievalMode Mode = RetrievalMode.Vector);

public sealed class AskQuestionUseCase(
    IEmbeddingGenerator embeddings,
    IChunkStore chunks,
    IAnswerGenerator answers,
    AskOptions options,
    ILogger<AskQuestionUseCase> logger)
{
    public const int MaxTopK = 10;
    public const int SnippetLength = 240;
    public const string NoContextAnswer = "I could not find relevant information about this question in the indexed documents.";

    public async Task<AskResult> ExecuteAsync(string question, int topK, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            throw new DomainException("Question must not be blank.");
        }

        if (topK is < 1 or > MaxTopK)
        {
            throw new DomainException($"topK must be between 1 and {MaxTopK}.");
        }

        var query = await embeddings.EmbedAsync(question, cancellationToken);
        var limit = options.Mode == RetrievalMode.Vector ? topK : int.MaxValue;
        var candidates = await chunks.SearchAsync(query, limit, cancellationToken);
        var retrieved = Retrieval.Rank(question, candidates, options.Mode, topK, options.MinScore);

        // Question text is deliberately not logged (it may contain sensitive data).
        logger.LogInformation("Retrieved {Count} chunks for a question of {Length} chars", retrieved.Count, question.Length);

        if (retrieved.Count == 0)
        {
            return new AskResult(NoContextAnswer, answers.ProviderName, []);
        }

        var passages = retrieved.Select((c, i) => new ContextPassage(i + 1, c.DocumentTitle, c.Text)).ToList();
        var answer = await answers.GenerateAsync(question, passages, cancellationToken);
        var citations = retrieved
            .Select(c => new Citation(c.DocumentId, c.DocumentTitle, c.ChunkIndex, Snippet(c.Text), c.Score))
            .ToList();
        return new AskResult(answer, answers.ProviderName, citations);
    }

    private static string Snippet(string text) =>
        text.Length <= SnippetLength ? text : text[..SnippetLength].TrimEnd() + "...";
}
