using GenAiDocsAssistant.Application;
using System.Text;
using GenAiDocsAssistant.Application.Ports;
using GenAiDocsAssistant.Domain;

namespace GenAiDocsAssistant.Infrastructure.Local;

/// <summary>
/// Offline, deterministic embeddings by feature hashing: each token is hashed (FNV-1a) into one of
/// <see cref="Dimension"/> buckets with a pseudo-random sign, weighted by 1 + ln(tf), then L2-normalised.
/// It captures lexical overlap only (no semantics); it exists so the pipeline runs and is testable without any service.
/// </summary>
public sealed class LocalEmbeddingGenerator : IEmbeddingGenerator
{
    public const int Dimension = 1024;

    public string ModelId => $"local-hash-{Dimension}";

    public Task<EmbeddingVector> EmbedAsync(string text, CancellationToken cancellationToken)
    {
        var vector = new float[Dimension];
        foreach (var group in TextTokenizer.Tokenize(text).GroupBy(t => t, StringComparer.Ordinal))
        {
            var hash = Fnv1a(group.Key);
            var sign = (hash >> 24 & 1) == 0 ? 1f : -1f;
            vector[(int)(hash % Dimension)] += sign * (1f + MathF.Log(group.Count()));
        }

        var norm = MathF.Sqrt(vector.Sum(v => v * v));
        if (norm > 0)
        {
            for (var i = 0; i < vector.Length; i++)
            {
                vector[i] /= norm;
            }
        }

        return Task.FromResult(new EmbeddingVector(ModelId, vector));
    }

    private static uint Fnv1a(string token)
    {
        var hash = 2166136261u;
        foreach (var b in Encoding.UTF8.GetBytes(token))
        {
            hash = (hash ^ b) * 16777619u;
        }

        return hash;
    }
}
