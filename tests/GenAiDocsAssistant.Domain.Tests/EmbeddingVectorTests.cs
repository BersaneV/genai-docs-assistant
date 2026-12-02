using GenAiDocsAssistant.Domain;
using GenAiDocsAssistant.Domain.Errors;

namespace GenAiDocsAssistant.Domain.Tests;

public class EmbeddingVectorTests
{
    private static EmbeddingVector V(params float[] values) => new("m", values);

    [Fact]
    public void Identical_vectors_have_similarity_one()
    {
        Assert.Equal(1.0, V(1, 2, 3).CosineSimilarity(V(1, 2, 3)), 10);
    }

    [Fact]
    public void Orthogonal_vectors_have_similarity_zero()
    {
        Assert.Equal(0.0, V(1, 0).CosineSimilarity(V(0, 1)), 10);
    }

    [Fact]
    public void Opposite_vectors_have_similarity_minus_one()
    {
        Assert.Equal(-1.0, V(1, 2).CosineSimilarity(V(-1, -2)), 10);
    }

    [Fact]
    public void Similarity_ignores_magnitude()
    {
        Assert.Equal(1.0, V(1, 2, 3).CosineSimilarity(V(10, 20, 30)), 6);
    }

    [Fact]
    public void Known_angle_matches_hand_computed_value()
    {
        // cos(45 degrees) = sqrt(2) / 2
        Assert.Equal(Math.Sqrt(2) / 2, V(1, 0).CosineSimilarity(V(1, 1)), 6);
    }

    [Fact]
    public void Zero_vector_has_similarity_zero_instead_of_nan()
    {
        Assert.Equal(0.0, V(0, 0).CosineSimilarity(V(1, 1)));
    }

    [Fact]
    public void Different_models_cannot_be_compared()
    {
        var other = new EmbeddingVector("other", new float[] { 1, 2 });
        Assert.Throws<DomainException>(() => V(1, 2).CosineSimilarity(other));
    }

    [Fact]
    public void Different_dimensions_cannot_be_compared()
    {
        Assert.Throws<DomainException>(() => V(1, 2).CosineSimilarity(V(1, 2, 3)));
    }

    [Fact]
    public void Values_are_copied_so_the_source_array_cannot_mutate_the_vector()
    {
        var source = new float[] { 1, 2 };
        var vector = new EmbeddingVector("m", source);
        source[0] = 99;
        Assert.Equal(1f, vector.Values[0]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Blank_model_id_is_rejected(string model)
    {
        Assert.Throws<DomainException>(() => new EmbeddingVector(model, new float[] { 1 }));
    }

    [Fact]
    public void Empty_vector_is_rejected()
    {
        Assert.Throws<DomainException>(() => new EmbeddingVector("m", ReadOnlySpan<float>.Empty));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Non_finite_values_are_rejected(float bad)
    {
        Assert.Throws<DomainException>(() => new EmbeddingVector("m", new float[] { 1, bad }));
    }
}
