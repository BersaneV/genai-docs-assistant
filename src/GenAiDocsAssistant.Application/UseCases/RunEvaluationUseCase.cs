using System.Text.RegularExpressions;
using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.Ports;

namespace GenAiDocsAssistant.Application.UseCases;

/// <summary>
/// Runs the evaluation dataset against the documents currently indexed. Metrics:
/// hit@K (expected document among the retrieved ones) and cited rate (the answer references a retrieved passage as [n]).
/// Answer correctness is NOT scored: that would need a human or an LLM judge.
/// </summary>
public sealed partial class RunEvaluationUseCase(IEvaluationDatasetSource dataset, AskQuestionUseCase ask)
{
    public async Task<EvaluationReport> ExecuteAsync(int topK, CancellationToken cancellationToken)
    {
        var cases = await dataset.LoadAsync(cancellationToken);
        var results = new List<EvaluationCaseResult>(cases.Count);

        foreach (var c in cases)
        {
            var result = await ask.ExecuteAsync(c.Question, topK, cancellationToken);
            var retrieved = result.Citations.Select(x => x.Title).Distinct(StringComparer.Ordinal).ToList();
            var hit = retrieved.Contains(c.ExpectedDocument, StringComparer.OrdinalIgnoreCase);
            results.Add(new EvaluationCaseResult(c.Question, c.ExpectedDocument, retrieved, hit, HasCitation(result), result.Answer));
        }

        var hits = results.Count(r => r.Hit);
        var cited = results.Count(r => r.Cited);
        return new EvaluationReport(
            results.Count,
            topK,
            hits,
            results.Count == 0 ? 0 : (double)hits / results.Count,
            results.Count == 0 ? 0 : (double)cited / results.Count,
            results);
    }

    private static bool HasCitation(AskResult result) =>
        CitationMarker().Matches(result.Answer)
            .Any(m => int.TryParse(m.Groups[1].Value, out var n) && n >= 1 && n <= result.Citations.Count);

    [GeneratedRegex(@"\[(\d+)\]")]
    private static partial Regex CitationMarker();
}
