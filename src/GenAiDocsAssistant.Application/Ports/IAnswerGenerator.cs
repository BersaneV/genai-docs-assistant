using GenAiDocsAssistant.Application.Models;

namespace GenAiDocsAssistant.Application.Ports;

public interface IAnswerGenerator
{
    /// <summary>Provider name returned to API clients ("local" or "bedrock").</summary>
    string ProviderName { get; }

    /// <summary>
    /// Produces an answer grounded only in <paramref name="passages"/>, citing them as [n]
    /// where n is <see cref="ContextPassage.Index"/>.
    /// </summary>
    Task<string> GenerateAsync(string question, IReadOnlyList<ContextPassage> passages, CancellationToken cancellationToken);
}
