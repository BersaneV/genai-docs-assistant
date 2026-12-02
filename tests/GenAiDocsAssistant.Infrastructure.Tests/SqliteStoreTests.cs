using GenAiDocsAssistant.Domain;
using GenAiDocsAssistant.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;

namespace GenAiDocsAssistant.Infrastructure.Tests;

public sealed class SqliteStoreTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"genai-test-{Guid.NewGuid():N}.db");
    private readonly SqliteStore _store;

    public SqliteStoreTests() => _store = new SqliteStore(new SqliteOptions { Path = _path });

    public void Dispose()
    {
        SqliteConnection.ClearAllPools(); // pooled connections keep the file open
        foreach (var f in new[] { _path, _path + "-wal", _path + "-shm" })
        {
            File.Delete(f);
        }
    }

    private static EmbeddingVector Vec(string model, params float[] v) => new(model, v);

    private static (Document, List<Chunk>) NewDocument(string title, DateTimeOffset createdAt, string model, params float[][] vectors)
    {
        var doc = new Document(Guid.NewGuid(), title, createdAt, vectors.Length);
        var chunks = vectors.Select((v, i) => new Chunk(Guid.NewGuid(), doc.Id, i, $"{title} chunk {i}", Vec(model, v))).ToList();
        return (doc, chunks);
    }

    [Fact]
    public async Task Saved_documents_are_listed_oldest_first_with_exact_values()
    {
        var t0 = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var (older, olderChunks) = NewDocument("Older", t0, "m", [1, 0]);
        var (newer, newerChunks) = NewDocument("Newer", t0.AddMinutes(5).AddTicks(123), "m", [0, 1], [1, 1]);
        await _store.SaveAsync(newer, newerChunks, default);
        await _store.SaveAsync(older, olderChunks, default);

        var listed = await _store.ListAsync(default);

        Assert.Equal(["Older", "Newer"], listed.Select(d => d.Title));
        Assert.Equal(newer.Id, listed[1].Id);
        Assert.Equal(2, listed[1].ChunkCount);
        Assert.Equal(newer.CreatedAt, listed[1].CreatedAt);
    }

    [Fact]
    public async Task Search_ranks_chunks_by_cosine_similarity_and_honours_topK()
    {
        var (doc, chunks) = NewDocument("Doc", DateTimeOffset.UtcNow, "m", [1, 0], [1, 1], [0, 1]);
        await _store.SaveAsync(doc, chunks, default);

        var results = await _store.SearchAsync(Vec("m", 1, 0), 2, default);

        Assert.Equal([0, 1], results.Select(r => r.ChunkIndex));
        Assert.Equal(1.0, results[0].Score, 6);
        Assert.Equal(Math.Sqrt(2) / 2, results[1].Score, 6);
        Assert.Equal("Doc", results[0].DocumentTitle);
        Assert.Equal("Doc chunk 0", results[0].Text);
        Assert.Equal(doc.Id, results[0].DocumentId);
    }

    [Fact]
    public async Task Search_only_considers_chunks_embedded_with_the_same_model_and_dimension()
    {
        var (a, aChunks) = NewDocument("ModelA", DateTimeOffset.UtcNow, "model-a", [1, 0]);
        var (b, bChunks) = NewDocument("ModelB", DateTimeOffset.UtcNow, "model-b", [1, 0]);
        var (c, cChunks) = NewDocument("ThreeDims", DateTimeOffset.UtcNow, "model-a", [1, 0, 0]);
        foreach (var (d, ch) in new[] { (a, aChunks), (b, bChunks), (c, cChunks) })
        {
            await _store.SaveAsync(d, ch, default);
        }

        var results = await _store.SearchAsync(Vec("model-a", 1, 0), 10, default);

        Assert.Equal(["ModelA"], results.Select(r => r.DocumentTitle));
    }

    [Fact]
    public async Task Delete_removes_the_document_and_its_chunks()
    {
        var (doc, chunks) = NewDocument("Doc", DateTimeOffset.UtcNow, "m", [1, 0], [0, 1]);
        await _store.SaveAsync(doc, chunks, default);

        Assert.True(await _store.DeleteAsync(doc.Id, default));

        Assert.Empty(await _store.ListAsync(default));
        Assert.Empty(await _store.SearchAsync(Vec("m", 1, 0), 10, default));
    }

    [Fact]
    public async Task Delete_of_unknown_document_returns_false()
    {
        Assert.False(await _store.DeleteAsync(Guid.NewGuid(), default));
    }

    [Fact]
    public async Task Data_survives_a_new_store_instance_on_the_same_file()
    {
        var (doc, chunks) = NewDocument("Persisted", DateTimeOffset.UtcNow, "m", [0.25f, -0.5f]);
        await _store.SaveAsync(doc, chunks, default);

        var reopened = new SqliteStore(new SqliteOptions { Path = _path });
        var results = await reopened.SearchAsync(Vec("m", 0.25f, -0.5f), 1, default);

        Assert.Equal("Persisted", Assert.Single(results).DocumentTitle);
        Assert.Equal(1.0, results[0].Score, 6);
    }

    [Fact]
    public async Task Failed_save_leaves_nothing_behind()
    {
        var (doc, chunks) = NewDocument("Broken", DateTimeOffset.UtcNow, "m", [1, 0], [0, 1]);
        chunks[1] = new Chunk(chunks[0].Id, doc.Id, 1, "duplicate primary key", Vec("m", 1, 1));

        await Assert.ThrowsAsync<SqliteException>(() => _store.SaveAsync(doc, chunks, default));

        Assert.Empty(await _store.ListAsync(default));
    }

    [Fact]
    public async Task Titles_with_sql_metacharacters_are_stored_verbatim()
    {
        const string title = "x'); DROP TABLE documents;--";
        var (doc, chunks) = NewDocument(title, DateTimeOffset.UtcNow, "m", [1, 0]);
        await _store.SaveAsync(doc, chunks, default);

        Assert.Equal(title, Assert.Single(await _store.ListAsync(default)).Title);
    }

    [Fact]
    public void Vector_codec_round_trips_exactly()
    {
        float[] values = [0f, 1.5f, -2.25f, float.Epsilon, 123456.789f];

        Assert.Equal(values, VectorCodec.Decode(VectorCodec.Encode(values)));
    }
}
