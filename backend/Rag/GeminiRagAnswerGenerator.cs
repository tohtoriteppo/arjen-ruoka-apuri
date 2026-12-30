using System.Net.Http.Json;
using System.Text.Json;

namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Gemini API -pohjainen vastausgeneraattori lähdeperusteiseen RAG-vastaukseen.
/// </summary>
public sealed class GeminiRagAnswerGenerator : IRagAnswerGenerator, IRagUsageProvider
{
    private readonly HttpClient _httpClient;
    private readonly Func<string?> _apiKeyProvider;

    public GeminiRagAnswerGenerator(
        string apiKey,
        string modelName = "gemini-3.5-flash-lite",
        HttpClient? httpClient = null)
        : this(() => apiKey, modelName, httpClient)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ArgumentException("GEMINI_API_KEY puuttuu.", nameof(apiKey));
        }
    }

    public GeminiRagAnswerGenerator(
        Func<string?> apiKeyProvider,
        string modelName = "gemini-3.5-flash-lite",
        HttpClient? httpClient = null)
    {
        _apiKeyProvider = apiKeyProvider ?? throw new ArgumentNullException(nameof(apiKeyProvider));
        ModelName = modelName;
        _httpClient = httpClient ?? new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(120)
        };
    }

    public string Mode => "gemini";
    public string ModelName { get; }
    public RagTokenUsage? LastUsage { get; private set; }

    public async Task<string> GenerateAnswerAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken ct = default)
    {
        LastUsage = null;
        var apiKey = _apiKeyProvider();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("GEMINI_API_KEY puuttuu ympäristömuuttujista ja .env-tiedostosta.");
        }

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(ModelName)}:generateContent";
        var payload = new
        {
            system_instruction = new
            {
                parts = new[] { new { text = systemPrompt } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = userPrompt } }
                }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("x-goog-api-key", apiKey);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, ct);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException("Gemini-vastauskutsu aikakatkesi.");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Gemini-vastauskutsu epäonnistui (HTTP {(int)response.StatusCode}).");
            }

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            LastUsage = null;
            if (doc.RootElement.TryGetProperty("usageMetadata", out var usageEl)
                && usageEl.ValueKind == JsonValueKind.Object)
            {
                var promptTokens = usageEl.TryGetProperty("promptTokenCount", out var pEl) && pEl.TryGetInt32(out var p) ? p : 0;
                var candidateTokens = usageEl.TryGetProperty("candidatesTokenCount", out var cEl) && cEl.TryGetInt32(out var c) ? c : 0;
                var totalTokens = usageEl.TryGetProperty("totalTokenCount", out var tEl) && tEl.TryGetInt32(out var t) ? t : promptTokens + candidateTokens;
                LastUsage = new RagTokenUsage(promptTokens, candidateTokens, totalTokens);
            }

            if (!doc.RootElement.TryGetProperty("candidates", out var candidates) ||
                candidates.ValueKind != JsonValueKind.Array ||
                candidates.GetArrayLength() == 0)
            {
                return RagGroundingRules.NotFoundReply;
            }

            var firstCandidate = candidates[0];
            if (!firstCandidate.TryGetProperty("content", out var content) ||
                !content.TryGetProperty("parts", out var parts) ||
                parts.ValueKind != JsonValueKind.Array)
            {
                return RagGroundingRules.NotFoundReply;
            }

            var textParts = new List<string>();
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("text", out var textElement))
                {
                    var partText = textElement.GetString();
                    if (!string.IsNullOrWhiteSpace(partText))
                    {
                        textParts.Add(partText);
                    }
                }
            }

            return string.Join("\n", textParts).Trim();
        }
    }
}
