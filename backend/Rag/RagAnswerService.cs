namespace ArjenRuokaApuri.Api.Rag;

public interface IRagAnswerService
{
    Task<RagAnswerResponse> AskAsync(
        string question,
        int? topK = null,
        double? minScore = null,
        string? requiredReader = null,
        CancellationToken ct = default);
}

/// <summary>
/// Muodostaa lähdeviitteisiin perustuvan vastauksen tai palauttaa suoraan ilmoituksen puuttuvasta tiedosta.
/// </summary>
public sealed class RagAnswerService(
    IRagRetriever retriever,
    IRagAnswerGenerator generator) : IRagAnswerService
{
    private const int MaxQuestionLength = 500;

    public async Task<RagAnswerResponse> AskAsync(
        string question,
        int? topK = null,
        double? minScore = null,
        string? requiredReader = null,
        CancellationToken ct = default)
    {
        var cleanedQuestion = question?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(cleanedQuestion))
        {
            throw new ArgumentException("Kysymys on pakollinen.", nameof(question));
        }

        if (cleanedQuestion.Length > MaxQuestionLength)
        {
            throw new ArgumentException($"Kysymys saa olla enintään {MaxQuestionLength} merkkiä.", nameof(question));
        }

        if (topK is < 1 or > 8)
        {
            throw new ArgumentException("topK-arvon täytyy olla välillä 1–8.", nameof(topK));
        }

        if (minScore is < 0.0 or > 1.0)
        {
            throw new ArgumentException("minScore-arvon täytyy olla välillä 0.0–1.0.", nameof(minScore));
        }

        var hits = await retriever.SearchAsync(cleanedQuestion, topK, minScore, requiredReader, ct);
        if (hits.Count == 0)
        {
            return new RagAnswerResponse(
                Question: cleanedQuestion,
                Answer: RagGroundingRules.NotFoundReply,
                Grounded: false,
                Mode: generator.Mode,
                Model: generator.ModelName,
                Sources: [],
                InvalidCitations: []);
        }

        var initialSources = hits
            .Select((hit, index) => new RagCitedSource(
                Number: index + 1,
                ChunkId: hit.Chunk.ChunkId,
                Document: hit.Chunk.Document,
                Title: hit.Chunk.Title,
                Score: Math.Round(hit.Score, 4),
                Text: hit.Chunk.Text,
                Cited: false))
            .ToList();

        var systemPrompt = RagGroundingRules.BuildSystemPrompt();
        var userPrompt = RagGroundingRules.BuildUserPrompt(cleanedQuestion, initialSources);
        var rawAnswer = (await generator.GenerateAnswerAsync(systemPrompt, userPrompt, ct)).Trim();

        if (string.IsNullOrWhiteSpace(rawAnswer))
        {
            rawAnswer = RagGroundingRules.NotFoundReply;
        }

        var (validatedSources, invalidCitations) = RagGroundingRules.ValidateCitations(rawAnswer, initialSources);
        var isNotFound = rawAnswer.Contains(RagGroundingRules.NotFoundReply, StringComparison.OrdinalIgnoreCase);

        if (isNotFound)
        {
            validatedSources = validatedSources.Select(s => s with { Cited = false }).ToList();
        }

        var grounded = !isNotFound
            && validatedSources.Any(s => s.Cited)
            && invalidCitations.Count == 0;

        return new RagAnswerResponse(
            Question: cleanedQuestion,
            Answer: rawAnswer,
            Grounded: grounded,
            Mode: generator.Mode,
            Model: generator.ModelName,
            Sources: validatedSources,
            InvalidCitations: invalidCitations);
    }
}
