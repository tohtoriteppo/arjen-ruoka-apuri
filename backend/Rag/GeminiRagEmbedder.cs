using System.Net.Http.Json;
using System.Text.Json;

namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Kulkee Gemini API:n embedding-päätepisteeseen ilman erillisiä kolmannen osapuolen paketteja.
/// API-avain lähetetään vain otsakkeessa eikä sitä kirjata virheisiin tai lokeihin.
/// </summary>
public sealed class GeminiRagEmbedder : IRagEmbedder
{
    private const int MaxBatchSize = 100;
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;

    public GeminiRagEmbedder(
        string apiKey,
        string modelName = "gemini-embedding-2-preview",
        int dimensions = 768,
        HttpClient? httpClient = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ArgumentException("GEMINI_API_KEY puuttuu.", nameof(apiKey));
        }

        _apiKey = apiKey;
        ModelName = modelName;
        Dimensions = dimensions;
        _httpClient = httpClient ?? new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    public string ModelName { get; }
    public int Dimensions { get; }

    public async Task<IReadOnlyList<float[]>> EmbedDocumentsAsync(
        IReadOnlyList<(string Title, string Text)> items,
        CancellationToken ct = default)
    {
        if (items.Count == 0)
        {
            return [];
        }

        var results = new List<float[]>(items.Count);
        for (var offset = 0; offset < items.Count; offset += MaxBatchSize)
        {
            var batch = items.Skip(offset).Take(MaxBatchSize).ToList();
            var batchVectors = await EmbedBatchAsync(batch, ct);
            results.AddRange(batchVectors);
        }

        return results;
    }

    public async Task<float[]> EmbedQueryAsync(string query, CancellationToken ct = default)
    {
        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(ModelName)}:embedContent";
        var payload = new
        {
            content = new
            {
                parts = new[] { new { text = RagVectorMath.FormatQuery(query) } }
            },
            outputDimensionality = Dimensions
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("x-goog-api-key", _apiKey);

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Gemini embedding -kysely epäonnistui (HTTP {(int)response.StatusCode}).");
        }

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        if (!doc.RootElement.TryGetProperty("embedding", out var embeddingElement) ||
            !embeddingElement.TryGetProperty("values", out var valuesElement))
        {
            throw new InvalidOperationException("Gemini embedding -vastaus ei sisältänyt embedding.values-kenttää.");
        }

        return ParseAndNormalizeVector(valuesElement);
    }

    private async Task<List<float[]>> EmbedBatchAsync(
        IReadOnlyList<(string Title, string Text)> batch,
        CancellationToken ct)
    {
        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(ModelName)}:batchEmbedContents";
        var modelPath = $"models/{ModelName}";
        var payload = new
        {
            requests = batch.Select(item => new
            {
                model = modelPath,
                content = new
                {
                    parts = new[] { new { text = RagVectorMath.FormatDocument(item.Title, item.Text) } }
                },
                outputDimensionality = Dimensions
            }).ToArray()
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("x-goog-api-key", _apiKey);

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Gemini batch-embedding epäonnistui (HTTP {(int)response.StatusCode}).");
        }

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        if (!doc.RootElement.TryGetProperty("embeddings", out var embeddingsElement) ||
            embeddingsElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("Gemini batch-embedding-vastaus ei sisältänyt embeddings-taulukkoa.");
        }

        var vectors = new List<float[]>(batch.Count);
        foreach (var item in embeddingsElement.EnumerateArray())
        {
            if (!item.TryGetProperty("values", out var valuesElement))
            {
                throw new InvalidOperationException("Gemini batch-embedding-vastauksesta puuttui values-kenttä.");
            }

            vectors.Add(ParseAndNormalizeVector(valuesElement));
        }

        if (vectors.Count != batch.Count)
        {
            throw new InvalidOperationException($"Odotettiin {batch.Count} embedding-vektoria, mutta saatiin {vectors.Count}.");
        }

        return vectors;
    }

    private float[] ParseAndNormalizeVector(JsonElement valuesElement)
    {
        var raw = valuesElement.EnumerateArray().Select(v => v.GetSingle()).ToArray();
        if (raw.Length != Dimensions)
        {
            throw new InvalidOperationException($"Odotettiin {Dimensions}-ulotteista vektoria, mutta saatiin {raw.Length}.");
        }

        return RagVectorMath.Normalize(raw);
    }
}
