using GenAiDocsAssistant.Domain.Errors;

namespace GenAiDocsAssistant.Domain.Tests;

public class EntityInvariantTests
{
    private static readonly EmbeddingVector Vector = new("m", new float[] { 1 });

    [Fact]
    public void Document_trims_its_title()
    {
        var doc = new Document(Guid.NewGuid(), "  Title  ", DateTimeOffset.UnixEpoch, 2);
        Assert.Equal("Title", doc.Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Document_rejects_blank_title(string title)
    {
        Assert.Throws<DomainException>(() => new Document(Guid.NewGuid(), title, DateTimeOffset.UnixEpoch, 1));
    }

    [Fact]
    public void Document_rejects_title_above_limit()
    {
        var title = new string('t', DocumentLimits.MaxTitleLength + 1);
        Assert.Throws<DomainException>(() => new Document(Guid.NewGuid(), title, DateTimeOffset.UnixEpoch, 1));
    }

    [Fact]
    public void Document_requires_id_and_at_least_one_chunk()
    {
        Assert.Throws<DomainException>(() => new Document(Guid.Empty, "T", DateTimeOffset.UnixEpoch, 1));
        Assert.Throws<DomainException>(() => new Document(Guid.NewGuid(), "T", DateTimeOffset.UnixEpoch, 0));
    }

    [Fact]
    public void Chunk_rejects_invalid_state()
    {
        var id = Guid.NewGuid();
        Assert.Throws<DomainException>(() => new Chunk(Guid.Empty, id, 0, "x", Vector));
        Assert.Throws<DomainException>(() => new Chunk(id, Guid.Empty, 0, "x", Vector));
        Assert.Throws<DomainException>(() => new Chunk(id, id, -1, "x", Vector));
        Assert.Throws<DomainException>(() => new Chunk(id, id, 0, " ", Vector));
        Assert.Throws<DomainException>(() => new Chunk(id, id, 0, "x", null!));
    }

    [Fact]
    public void Valid_chunk_keeps_its_values()
    {
        var id = Guid.NewGuid();
        var doc = Guid.NewGuid();
        var chunk = new Chunk(id, doc, 3, "text", Vector);
        Assert.Equal((id, doc, 3, "text"), (chunk.Id, chunk.DocumentId, chunk.Index, chunk.Text));
    }
}
