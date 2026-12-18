namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Muuntaa tekstikatkelmat ja kyselyt L2-normalisoiduiksi embedding-vektoreiksi.
/// </summary>
public interface IRagEmbedder
{
    string ModelName { get; }
    int Dimensions { get; }

    Task<IReadOnlyList<float[]>> EmbedDocumentsAsync(
        IReadOnlyList<(string Title, string Text)> items,
        CancellationToken ct = default);

    Task<float[]> EmbedQueryAsync(
        string query,
        CancellationToken ct = default);
}

/// <summary>
/// Vektorilaskennan ja asymmetristen syöte-etuliitteiden apufunktiot.
/// </summary>
public static class RagVectorMath
{
    public static float[] Normalize(float[] vector)
    {
        ArgumentNullException.ThrowIfNull(vector);

        double sumSquares = 0;
        for (var i = 0; i < vector.Length; i++)
        {
            sumSquares += (double)vector[i] * vector[i];
        }

        var norm = Math.Sqrt(sumSquares);
        var result = new float[vector.Length];
        if (norm == 0)
        {
            Array.Copy(vector, result, vector.Length);
            return result;
        }

        for (var i = 0; i < vector.Length; i++)
        {
            result[i] = (float)(vector[i] / norm);
        }

        return result;
    }

    public static double CosineSimilarity(float[] a, float[] b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        if (a.Length != b.Length)
        {
            throw new ArgumentException($"Vektorien pituudet eivät täsmää ({a.Length} != {b.Length}).");
        }

        double dot = 0;
        double normA = 0;
        double normB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += (double)a[i] * b[i];
            normA += (double)a[i] * a[i];
            normB += (double)b[i] * b[i];
        }

        var denom = Math.Sqrt(normA) * Math.Sqrt(normB);
        return denom == 0 ? 0.0 : dot / denom;
    }

    public static string FormatDocument(string title, string text) =>
        $"title: {title} | text: {text}";

    public static string FormatQuery(string query) =>
        $"task: search result | query: {query}";
}
