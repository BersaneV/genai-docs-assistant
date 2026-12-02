using System.Buffers.Binary;
using System.Globalization;
using GenAiDocsAssistant.Application.Models;
using GenAiDocsAssistant.Application.Ports;
using GenAiDocsAssistant.Domain;
using Microsoft.Data.Sqlite;

namespace GenAiDocsAssistant.Infrastructure.Persistence;

/// <summary>
/// SQLite persistence for documents and chunks (vectors as little-endian float32 BLOBs).
/// shortcut: similarity search loads every chunk of the current embedding model and scores it in memory;
/// fine up to some tens of thousands of chunks, move to a vector index (sqlite-vec, pgvector, OpenSearch) beyond that.
/// </summary>
public sealed class SqliteStore(SqliteOptions options) : IDocumentRepository, IChunkStore
{
    private readonly string _connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = options.Path,
        Mode = SqliteOpenMode.ReadWriteCreate,
        ForeignKeys = true,
    }.ToString();

    private readonly SemaphoreSlim _schemaLock = new(1, 1);
    private bool _schemaReady;

    public async Task SaveAsync(Document document, IReadOnlyList<Chunk> chunks, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var tx = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO documents (id, title, created_at, chunk_count) VALUES ($id, $title, $createdAt, $count)";
            cmd.Parameters.AddWithValue("$id", document.Id.ToString());
            cmd.Parameters.AddWithValue("$title", document.Title);
            cmd.Parameters.AddWithValue("$createdAt", document.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
            cmd.Parameters.AddWithValue("$count", document.ChunkCount);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var chunk in chunks)
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO chunks (id, document_id, chunk_index, text, model_id, dimension, embedding)
                VALUES ($id, $documentId, $index, $text, $model, $dimension, $embedding)
                """;
            cmd.Parameters.AddWithValue("$id", chunk.Id.ToString());
            cmd.Parameters.AddWithValue("$documentId", chunk.DocumentId.ToString());
            cmd.Parameters.AddWithValue("$index", chunk.Index);
            cmd.Parameters.AddWithValue("$text", chunk.Text);
            cmd.Parameters.AddWithValue("$model", chunk.Embedding.ModelId);
            cmd.Parameters.AddWithValue("$dimension", chunk.Embedding.Dimension);
            cmd.Parameters.AddWithValue("$embedding", VectorCodec.Encode(chunk.Embedding.Values));
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM documents WHERE id = $id"; // chunks go with it (ON DELETE CASCADE)
        cmd.Parameters.AddWithValue("$id", id.ToString());
        return await cmd.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<IReadOnlyList<Document>> ListAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id, title, created_at, chunk_count FROM documents ORDER BY created_at, rowid";
        var documents = new List<Document>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            documents.Add(new Document(
                Guid.Parse(reader.GetString(0)),
                reader.GetString(1),
                DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                reader.GetInt32(3)));
        }

        return documents;
    }

    public async Task<IReadOnlyList<ScoredChunk>> SearchAsync(EmbeddingVector query, int topK, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT c.document_id, d.title, c.chunk_index, c.text, c.embedding
            FROM chunks c JOIN documents d ON d.id = c.document_id
            WHERE c.model_id = $model AND c.dimension = $dimension
            """;
        cmd.Parameters.AddWithValue("$model", query.ModelId);
        cmd.Parameters.AddWithValue("$dimension", query.Dimension);

        var scored = new List<ScoredChunk>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var vector = new EmbeddingVector(query.ModelId, VectorCodec.Decode(reader.GetFieldValue<byte[]>(4)));
            scored.Add(new ScoredChunk(
                Guid.Parse(reader.GetString(0)),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetString(3),
                query.CosineSimilarity(vector)));
        }

        return scored
            .OrderByDescending(c => c.Score).ThenBy(c => c.DocumentTitle, StringComparer.Ordinal).ThenBy(c => c.ChunkIndex)
            .Take(topK)
            .ToList();
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        await EnsureSchemaAsync(cancellationToken);
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private async Task EnsureSchemaAsync(CancellationToken cancellationToken)
    {
        if (_schemaReady)
        {
            return;
        }

        await _schemaLock.WaitAsync(cancellationToken);
        try
        {
            if (_schemaReady)
            {
                return;
            }

            var directory = Path.GetDirectoryName(Path.GetFullPath(options.Path));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS documents (
                    id TEXT PRIMARY KEY,
                    title TEXT NOT NULL,
                    created_at TEXT NOT NULL,
                    chunk_count INTEGER NOT NULL
                );
                CREATE TABLE IF NOT EXISTS chunks (
                    id TEXT PRIMARY KEY,
                    document_id TEXT NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
                    chunk_index INTEGER NOT NULL,
                    text TEXT NOT NULL,
                    model_id TEXT NOT NULL,
                    dimension INTEGER NOT NULL,
                    embedding BLOB NOT NULL
                );
                CREATE INDEX IF NOT EXISTS ix_chunks_document ON chunks(document_id);
                CREATE INDEX IF NOT EXISTS ix_chunks_model ON chunks(model_id, dimension);
                """;
            await cmd.ExecuteNonQueryAsync(cancellationToken);
            _schemaReady = true;
        }
        finally
        {
            _schemaLock.Release();
        }
    }
}

internal static class VectorCodec
{
    public static byte[] Encode(ReadOnlySpan<float> values)
    {
        var bytes = new byte[values.Length * sizeof(float)];
        for (var i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * sizeof(float)), values[i]);
        }

        return bytes;
    }

    public static float[] Decode(byte[] bytes)
    {
        var values = new float[bytes.Length / sizeof(float)];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(i * sizeof(float)));
        }

        return values;
    }
}
