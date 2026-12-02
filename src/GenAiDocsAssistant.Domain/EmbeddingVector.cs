using GenAiDocsAssistant.Domain.Errors;

namespace GenAiDocsAssistant.Domain;

/// <summary>
/// Immutable embedding tagged with the model that produced it. Vectors from different models
/// (or dimensions) are never comparable, so comparing them is a domain error.
/// </summary>
public sealed class EmbeddingVector
{
    private readonly float[] _values;

    public EmbeddingVector(string modelId, ReadOnlySpan<float> values)
    {
        if (string.IsNullOrWhiteSpace(modelId))
        {
            throw new DomainException("Embedding model id must not be blank.");
        }

        if (values.IsEmpty)
        {
            throw new DomainException("Embedding must have at least one dimension.");
        }

        foreach (var v in values)
        {
            if (!float.IsFinite(v))
            {
                throw new DomainException("Embedding values must be finite numbers.");
            }
        }

        ModelId = modelId;
        _values = values.ToArray();
    }

    public string ModelId { get; }

    public int Dimension => _values.Length;

    public ReadOnlySpan<float> Values => _values;

    /// <summary>Cosine similarity in [-1, 1]; 0 when either vector has zero magnitude.</summary>
    public double CosineSimilarity(EmbeddingVector other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (!string.Equals(ModelId, other.ModelId, StringComparison.Ordinal) || Dimension != other.Dimension)
        {
            throw new DomainException("Embeddings from different models or dimensions cannot be compared.");
        }

        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < _values.Length; i++)
        {
            double a = _values[i], b = other._values[i];
            dot += a * b;
            normA += a * a;
            normB += b * b;
        }

        return normA == 0 || normB == 0 ? 0 : dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }
}
