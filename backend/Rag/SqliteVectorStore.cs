using System.Globalization;
using Microsoft.Data.Sqlite;

namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Paikallinen SQLite-pohjainen vektorivarasto valittavalla indeksihakemistolla.
/// </summary>
public sealed class SqliteVectorStore
{
    private readonly string _connectionString;

    public SqliteVectorStore(
        string indexDirectory,
        string embeddingModel,
        int dimensions,
        int maxChars = 800,
        int overlapChars = 200)
    {
        if (string.IsNullOrWhiteSpace(indexDirectory))
        {
            throw new ArgumentException("Indeksihakemisto ei saa olla tyhjä.", nameof(indexDirectory));
        }

        if (string.IsNullOrWhiteSpace(embeddingModel))
        {
            throw new ArgumentException("Embedding-malli ei saa olla tyhjä.", nameof(embeddingModel));
        }

        if (dimensions <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dimensions), "Ulottuvuuksien määrän on oltava positiivinen.");
        }

        if (maxChars <= overlapChars || overlapChars < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxChars), "Pilkkomisasetukset ovat virheelliset (maxChars > overlapChars >= 0).");
        }

        IndexDirectory = Path.GetFullPath(indexDirectory);
        EmbeddingModel = embeddingModel;
        Dimensions = dimensions;
        MaxChars = maxChars;
        OverlapChars = overlapChars;

        Directory.CreateDirectory(IndexDirectory);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(IndexDirectory, "rag.db"),
            Pooling = false
        }.ToString();

        EnsureInitialized();
    }

    public string IndexDirectory { get; }
    public string EmbeddingModel { get; }
    public int Dimensions { get; }
    public int MaxChars { get; }
    public int OverlapChars { get; }

    public RagIndexStatus GetIndexStatus()
    {
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();

        var status = ReadMetadata(conn, tx, "last_index_status") ?? "empty";
        var lastError = ReadMetadata(conn, tx, "last_index_error");
        if (string.IsNullOrEmpty(lastError))
        {
            lastError = null;
        }

        DateTime? lastIndexedAtUtc = null;
        var rawTimestamp = ReadMetadata(conn, tx, "last_indexed_at_utc");
        if (!string.IsNullOrWhiteSpace(rawTimestamp) &&
            DateTime.TryParse(rawTimestamp, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsedTs))
        {
            lastIndexedAtUtc = parsedTs;
        }

        var model = ReadMetadata(conn, tx, "embedding_model") ?? EmbeddingModel;
        var dims = int.TryParse(ReadMetadata(conn, tx, "dimensions"), CultureInfo.InvariantCulture, out var parsedDims)
            ? parsedDims
            : Dimensions;
        var maxChars = int.TryParse(ReadMetadata(conn, tx, "max_chars"), CultureInfo.InvariantCulture, out var parsedMax)
            ? parsedMax
            : MaxChars;
        var overlapChars = int.TryParse(ReadMetadata(conn, tx, "overlap_chars"), CultureInfo.InvariantCulture, out var parsedOverlap)
            ? parsedOverlap
            : OverlapChars;

        using var countCmd = conn.CreateCommand();
        countCmd.Transaction = tx;
        countCmd.CommandText = "SELECT COUNT(*) FROM Chunks;";
        var totalChunks = Convert.ToInt32(countCmd.ExecuteScalar(), CultureInfo.InvariantCulture);

        return new RagIndexStatus(status, lastError, lastIndexedAtUtc, model, dims, maxChars, overlapChars, totalChunks);
    }

    public void RecordIndexSuccess(DateTime timestampUtc)
    {
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();
        WriteMetadata(conn, tx);
        UpsertMeta(conn, tx, "last_index_status", "ok");
        UpsertMeta(conn, tx, "last_index_error", string.Empty);
        UpsertMeta(conn, tx, "last_indexed_at_utc", timestampUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        tx.Commit();
    }

    public void RecordIndexFailure(string errorMessage, DateTime timestampUtc)
    {
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();
        UpsertMeta(conn, tx, "last_index_status", "failed");
        UpsertMeta(conn, tx, "last_index_error", errorMessage ?? "Tuntematon indeksointivirhe.");
        UpsertMeta(conn, tx, "last_indexed_at_utc", timestampUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        tx.Commit();
    }

    public IReadOnlyDictionary<string, string> GetDocumentHashes()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT Document, Sha256 FROM Chunks;";

        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            hashes[reader.GetString(0)] = reader.GetString(1);
        }

        return hashes;
    }

    public int Count()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Chunks;";
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public void UpsertDocument(
        string document,
        string sha256,
        IReadOnlyList<RagChunk> chunks,
        IReadOnlyList<float[]> vectors)
    {
        if (chunks.Count != vectors.Count)
        {
            throw new ArgumentException("Katkelmien ja vektorien määrän täytyy täsmätä.");
        }

        for (var i = 0; i < vectors.Count; i++)
        {
            if (vectors[i].Length != Dimensions)
            {
                throw new ArgumentException($"Odotettiin {Dimensions}-ulotteista vektoria, mutta saatiin {vectors[i].Length}.");
            }
        }

        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();

        using (var deleteCmd = conn.CreateCommand())
        {
            deleteCmd.Transaction = tx;
            deleteCmd.CommandText = "DELETE FROM Chunks WHERE Document = $document;";
            deleteCmd.Parameters.AddWithValue("$document", document);
            deleteCmd.ExecuteNonQuery();
        }

        using (var insertCmd = conn.CreateCommand())
        {
            insertCmd.Transaction = tx;
            insertCmd.CommandText = """
                INSERT INTO Chunks (ChunkId, Document, Title, Sha256, Owner, Readers, Text, VectorBlob)
                VALUES ($chunkId, $document, $title, $sha256, $owner, $readers, $text, $vectorBlob);
                """;

            var pChunkId = insertCmd.Parameters.Add("$chunkId", SqliteType.Text);
            var pDocument = insertCmd.Parameters.Add("$document", SqliteType.Text);
            var pTitle = insertCmd.Parameters.Add("$title", SqliteType.Text);
            var pSha256 = insertCmd.Parameters.Add("$sha256", SqliteType.Text);
            var pOwner = insertCmd.Parameters.Add("$owner", SqliteType.Text);
            var pReaders = insertCmd.Parameters.Add("$readers", SqliteType.Text);
            var pText = insertCmd.Parameters.Add("$text", SqliteType.Text);
            var pBlob = insertCmd.Parameters.Add("$vectorBlob", SqliteType.Blob);

            for (var i = 0; i < chunks.Count; i++)
            {
                var chunk = chunks[i];
                pChunkId.Value = chunk.ChunkId;
                pDocument.Value = document;
                pTitle.Value = chunk.Title;
                pSha256.Value = sha256;
                pOwner.Value = chunk.Owner;
                pReaders.Value = chunk.Readers;
                pText.Value = chunk.Text;
                pBlob.Value = ToBytes(vectors[i]);
                insertCmd.ExecuteNonQuery();
            }
        }

        tx.Commit();
    }

    public void RemoveDocument(string document)
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Chunks WHERE Document = $document;";
        cmd.Parameters.AddWithValue("$document", document);
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<RagSearchHit> Search(
        float[] queryVector,
        int topK = 4,
        double minScore = 0.0,
        string? requiredReader = null)
    {
        ArgumentNullException.ThrowIfNull(queryVector);
        if (queryVector.Length != Dimensions)
        {
            throw new ArgumentException($"Kyselyvektorin pituuden ({queryVector.Length}) täytyy vastata indeksin ulottuvuutta ({Dimensions}).");
        }

        if (topK <= 0)
        {
            return [];
        }

        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        if (!string.IsNullOrWhiteSpace(requiredReader))
        {
            cmd.CommandText = """
                SELECT ChunkId, Document, Title, Owner, Readers, Text, VectorBlob
                FROM Chunks
                WHERE Readers = $reader;
                """;
            cmd.Parameters.AddWithValue("$reader", requiredReader);
        }
        else
        {
            cmd.CommandText = """
                SELECT ChunkId, Document, Title, Owner, Readers, Text, VectorBlob
                FROM Chunks;
                """;
        }

        var hits = new List<RagSearchHit>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var chunk = new RagChunk(
                ChunkId: reader.GetString(0),
                Document: reader.GetString(1),
                Title: reader.GetString(2),
                Text: reader.GetString(5),
                Owner: reader.GetString(3),
                Readers: reader.GetString(4));

            var vectorBytes = (byte[])reader[6];
            var chunkVector = FromBytes(vectorBytes, Dimensions);
            var score = RagVectorMath.CosineSimilarity(queryVector, chunkVector);

            if (score >= minScore)
            {
                hits.Add(new RagSearchHit(chunk, score));
            }
        }

        return hits
            .OrderByDescending(h => h.Score)
            .ThenBy(h => h.Chunk.ChunkId, StringComparer.Ordinal)
            .Take(topK)
            .ToList();
    }

    public void Reset()
    {
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM Chunks;";
        cmd.ExecuteNonQuery();
        WriteMetadata(conn, tx);
        UpsertMeta(conn, tx, "last_index_status", "empty");
        UpsertMeta(conn, tx, "last_index_error", string.Empty);
        tx.Commit();
    }

    private SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    private void EnsureInitialized()
    {
        using var conn = OpenConnection();
        using var tx = conn.BeginTransaction();

        using (var ddl = conn.CreateCommand())
        {
            ddl.Transaction = tx;
            ddl.CommandText = """
                CREATE TABLE IF NOT EXISTS IndexMetadata (
                    Key TEXT PRIMARY KEY,
                    Value TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS Chunks (
                    ChunkId TEXT PRIMARY KEY,
                    Document TEXT NOT NULL,
                    Title TEXT NOT NULL,
                    Sha256 TEXT NOT NULL,
                    Owner TEXT NOT NULL,
                    Readers TEXT NOT NULL,
                    Text TEXT NOT NULL,
                    VectorBlob BLOB NOT NULL
                );
                """;
            ddl.ExecuteNonQuery();
        }

        var existingModel = ReadMetadata(conn, tx, "embedding_model");
        var existingDims = ReadMetadata(conn, tx, "dimensions");
        var existingMaxChars = ReadMetadata(conn, tx, "max_chars");
        var existingOverlapChars = ReadMetadata(conn, tx, "overlap_chars");
        var expectedDims = Dimensions.ToString(CultureInfo.InvariantCulture);
        var expectedMaxChars = MaxChars.ToString(CultureInfo.InvariantCulture);
        var expectedOverlapChars = OverlapChars.ToString(CultureInfo.InvariantCulture);

        var modelChanged = existingModel is not null &&
            (existingModel != EmbeddingModel || existingDims != expectedDims);
        var chunkerChanged =
            (existingMaxChars is not null && existingMaxChars != expectedMaxChars) ||
            (existingOverlapChars is not null && existingOverlapChars != expectedOverlapChars);

        if (modelChanged || chunkerChanged)
        {
            // Eri embedding-mallin, ulottuvuuden tai pilkkomisasetusten vektorit eivät ole vertailukelpoisia: aloitetaan puhtaalta pöydältä.
            using var clearCmd = conn.CreateCommand();
            clearCmd.Transaction = tx;
            clearCmd.CommandText = "DELETE FROM Chunks;";
            clearCmd.ExecuteNonQuery();
            UpsertMeta(conn, tx, "last_index_status", "empty");
            UpsertMeta(conn, tx, "last_index_error", string.Empty);
        }

        WriteMetadata(conn, tx);
        tx.Commit();
    }

    private static string? ReadMetadata(SqliteConnection conn, SqliteTransaction tx, string key)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT Value FROM IndexMetadata WHERE Key = $key;";
        cmd.Parameters.AddWithValue("$key", key);
        return cmd.ExecuteScalar() as string;
    }

    private void WriteMetadata(SqliteConnection conn, SqliteTransaction tx)
    {
        UpsertMeta(conn, tx, "embedding_model", EmbeddingModel);
        UpsertMeta(conn, tx, "dimensions", Dimensions.ToString(CultureInfo.InvariantCulture));
        UpsertMeta(conn, tx, "max_chars", MaxChars.ToString(CultureInfo.InvariantCulture));
        UpsertMeta(conn, tx, "overlap_chars", OverlapChars.ToString(CultureInfo.InvariantCulture));
    }

    private static void UpsertMeta(SqliteConnection conn, SqliteTransaction tx, string key, string value)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO IndexMetadata (Key, Value)
            VALUES ($key, $value)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value;
            """;
        cmd.Parameters.AddWithValue("$key", key);
        cmd.Parameters.AddWithValue("$value", value);
        cmd.ExecuteNonQuery();
    }

    private static byte[] ToBytes(float[] vector)
    {
        var bytes = new byte[vector.Length * sizeof(float)];
        Buffer.BlockCopy(vector, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    private static float[] FromBytes(byte[] bytes, int dimensions)
    {
        if (bytes.Length != dimensions * sizeof(float))
        {
            throw new InvalidOperationException("Tallennetun vektorin koko ei vastaa indeksin ulottuvuutta.");
        }

        var vector = new float[dimensions];
        Buffer.BlockCopy(bytes, 0, vector, 0, bytes.Length);
        return vector;
    }
}
