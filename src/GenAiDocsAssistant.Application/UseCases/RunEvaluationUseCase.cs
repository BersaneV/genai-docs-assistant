using System.Text.RegularExpressions;
using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.Ports;

namespace GenAiDocsAssistant.Application.UseCases;

/// <summary>
/// Runs the evaluation dataset against the documents currently indexed. Positive cases (a document is expected) give
/// hit@K, hit@1, MRR and the cited rate; negative cases (the question is out of scope) give the refusal rate.
/// Cited rate only checks that the answer carries a valid [n] marker; the extractive Local generator always emits one,
/// so it says nothing about quality there. Answer correctness is NOT scored: that would need a human or an LLM judge.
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
            var index = c.ExpectRefusal
                ? -1
                : retrieved.FindIndex(t => string.Equals(t, c.ExpectedDocument, StringComparison.OrdinalIgnoreCase));
            int? rank = index < 0 ? null : index + 1;
            results.Add(new EvaluationCaseResult(
                c.Question, c.ExpectedDocument, c.ExpectRefusal, retrieved, rank is not null, rank, IsRefusal(result), HasCitation(result), result.Answer));
        }

        var positives = results.Where(r => !r.ExpectRefusal).ToList();
        var negatives = results.Where(r => r.ExpectRefusal).ToList();
        var hits = positives.Count(r => r.Hit);
        var hitsAt1 = positives.Count(r => r.Rank == 1);
        var refusals = negatives.Count(r => r.Refused);
        return new EvaluationReport(
            results.Count,
            topK,
            positives.Count,
            negatives.Count,
            hits,
            Rate(hits, positives.Count),
            hitsAt1,
            Rate(hitsAt1, positives.Count),
            positives.Count == 0 ? 0 : positives.Sum(r => r.Rank is { } k ? 1.0 / k : 0) / positives.Count,
            Rate(positives.Count(r => r.Cited), positives.Count),
            refusals,
            Rate(refusals, negatives.Count),
            results);
    }

    private static double Rate(int count, int total) => total == 0 ? 0 : (double)count / total;

    // No context retrieved, or a generator that followed the "reply exactly" rule of its prompt (the answer prompt of the provider).
    private static bool IsRefusal(AskResult result) =>
        result.Citations.Count == 0 || result.Answer.Trim() == AskQuestionUseCase.NoContextAnswer;

    private static bool HasCitation(AskResult result) =>
        CitationMarker().Matches(result.Answer)
            .Any(m => int.TryParse(m.Groups[1].Value, out var n) && n >= 1 && n <= result.Citations.Count);

    [GeneratedRegex(@"\[(\d+)\]")]
    private static partial Regex CitationMarker();
}
