using GenAiDocsAssistant.Application;
using System.Text.RegularExpressions;
using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.Ports;

namespace GenAiDocsAssistant.Infrastructure.Local;

/// <summary>
/// Offline "generator": no model is involved. It picks the sentences of the retrieved passages that share
/// the most terms with the question and cites each one as [n]. Deterministic and always grounded in the context.
/// </summary>
public sealed partial class ExtractiveAnswerGenerator : IAnswerGenerator
{
    private const int MaxSentences = 3;

    public string ProviderName => "local";

    public Task<string> GenerateAsync(string question, IReadOnlyList<ContextPassage> passages, CancellationToken cancellationToken)
    {
        var questionTerms = TextTokenizer.Tokenize(question).ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var candidates = new List<(string Text, int Passage, int Position, int Score)>();

        foreach (var passage in passages)
        {
            var position = 0;
            foreach (var raw in SentenceBreak().Split(passage.Text))
            {
                if (raw.TrimStart().StartsWith('#'))
                {
                    continue; // Markdown headings are not answers
                }

                var sentence = Markup().Replace(raw, string.Empty).Trim();
                if (sentence.Length == 0 || !seen.Add(sentence))
                {
                    continue; // chunk overlap repeats sentences; keep the first occurrence only
                }

                var score = TextTokenizer.Tokenize(sentence).Distinct(StringComparer.Ordinal).Count(questionTerms.Contains);
                candidates.Add((sentence, passage.Index, position++, score));
            }
        }

        var chosen = candidates
            .Where(c => c.Score > 0)
            .OrderByDescending(c => c.Score).ThenBy(c => c.Passage).ThenBy(c => c.Position)
            .Take(MaxSentences)
            .OrderBy(c => c.Passage).ThenBy(c => c.Position)
            .ToList();

        if (chosen.Count == 0 && candidates.Count > 0)
        {
            chosen.Add(candidates[0]);
        }

        var answer = string.Join(" ", chosen.Select(c => $"{c.Text} [{c.Passage}]"));
        return Task.FromResult(answer);
    }

    [GeneratedRegex(@"(?<=[.!?])\s+|\n+")]
    private static partial Regex SentenceBreak();

    [GeneratedRegex(@"^\s*(#+|[-*]|\d+\.)\s+")]
    private static partial Regex Markup();
}
