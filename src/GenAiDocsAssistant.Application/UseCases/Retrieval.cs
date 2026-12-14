using GenAiDocsAssistant.Application.Models;

namespace GenAiDocsAssistant.Application.UseCases;

public enum RetrievalMode { Vector, Hybrid, HybridReranked }

public static class Retrieval
{
    // Input is the store's model-filtered cosine ranking. No scores cross model boundaries.
    public static IReadOnlyList<ScoredChunk> Rank(string question, IReadOnlyList<ScoredChunk> candidates,
        RetrievalMode mode, int topK, double threshold)
        => Select(Score(question, candidates, mode, topK), mode, topK, threshold);

    public static IReadOnlyList<ScoredChunk> Score(string question, IReadOnlyList<ScoredChunk> candidates,
        RetrievalMode mode, int topK)
    {
        if (mode == RetrievalMode.Vector)
            return candidates.Take(topK).ToArray();

        var terms = TextTokenizer.Tokenize(question).ToHashSet(StringComparer.Ordinal);
        return candidates.Select(chunk =>
        {
            var words = TextTokenizer.Tokenize(chunk.Text).ToHashSet(StringComparer.Ordinal);
            var coverage = terms.Count == 0 ? 0 : (double)terms.Count(words.Contains) / terms.Count;
            return chunk with { Score = terms.Count == 0 ? chunk.Score : 0.75 * chunk.Score + 0.25 * coverage };
        })
          .OrderByDescending(x => x.Score).ThenBy(x => x.DocumentTitle, StringComparer.Ordinal)
          .ThenBy(x => x.ChunkIndex).Take(topK * 3).ToList();

    }

    public static IReadOnlyList<ScoredChunk> Select(IReadOnlyList<ScoredChunk> scores, RetrievalMode mode,
        int topK, double threshold)
    {
        var ranked = scores.Where(x => x.Score > threshold).ToList();
        if (mode == RetrievalMode.HybridReranked)
        {
            // Stable diversity rerank: one best passage per source, then fill with remaining passages.
            var first = ranked.DistinctBy(x => x.DocumentId).ToArray();
            return first.Concat(ranked.Except(first)).Take(topK).ToArray();
        }
        return ranked.Take(topK).ToArray();
    }
}
