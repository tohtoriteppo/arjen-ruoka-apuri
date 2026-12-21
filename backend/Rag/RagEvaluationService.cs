namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Yksittäinen RAG-arviointitapaus (docs/corpus.md).
/// </summary>
public sealed record RagEvalCase(
    string Id,
    string Question,
    bool Answerable,
    IReadOnlyList<string> ExpectedDocumentTitles);

/// <summary>
/// Yhden kysymyksen arviointitulos.
/// </summary>
public sealed record RagEvalCaseResult(
    string Id,
    string Question,
    bool Answerable,
    int ExpectedCount,
    int FoundExpectedCount,
    bool Hit,
    int RetrievedCount,
    double? TopScore,
    string? TopChunkId,
    bool? RefusedCorrectly,
    string? AnswerPreview);

/// <summary>
/// Koko arviointiajon raportti: hit@k, recall@k ja vastaamatta jättäminen erikseen.
/// </summary>
public sealed record RagEvalReport(
    int TopK,
    double MinScore,
    int HitNumerator,
    int HitDenominator,
    int RecallNumerator,
    int RecallDenominator,
    int UnanswerablePassed,
    int UnanswerableTotal,
    bool IncludesGenerationCheck,
    IReadOnlyList<RagEvalCaseResult> Results);

/// <summary>
/// Arvioi RAG-haun (hit@k, recall@k) ja vastaamatta jättämisen erikseen.
/// </summary>
public static class RagEvaluationService
{
    public static IReadOnlyList<RagEvalCase> DefaultCorpusCases { get; } =
    [
        new(
            "Q1",
            "Kuinka kauan kypsennetty pasta- tai kastikeruoka säilyy jääkaapissa ja missä ajassa kuuma ruoka tulee jäähdyttää?",
            Answerable: true,
            ExpectedDocumentTitles: ["sailyvyys-ja-pakastusopas.md :: Jäähdytys ja jääkaappisäilytys"]),
        new(
            "Q2",
            "Millä voin korvata 2 dl ruokakermaa arkikastikkeessa?",
            Answerable: true,
            ExpectedDocumentTitles: ["havikki-ja-korvausopas.md :: Maitotuotteiden ja ruokakerman korvaaminen"]),
        new(
            "Q3",
            "Miten 4 annoksen resepti kannattaa hyödyntää kahden hengen arjessa ja miten avatut perusainekset ketjutetaan?",
            Answerable: true,
            ExpectedDocumentTitles:
            [
                "arkiruoan-suunnitteluopas.md :: Kahden hengen eräkokkaus",
                "arkiruoan-suunnitteluopas.md :: Perusainesten ketjuttaminen 2–3 päivälle"
            ]),
        new(
            "Q4",
            "Paljonko 400 gramman jauhelihapaketti maksaa lähikaupassa tällä viikolla?",
            Answerable: false,
            ExpectedDocumentTitles: []),
        new(
            "Q5",
            "Kuinka monta kilokaloria on annoksessa kermaista kanapastaa, ja onko ruokakerman korvausohje varmasti turvallinen maitoallergiselle?",
            Answerable: false,
            ExpectedDocumentTitles: [])
    ];

    public static async Task<RagEvalReport> EvaluateAsync(
        IRagRetriever retriever,
        IReadOnlyList<RagEvalCase> cases,
        int topK = 4,
        double minScore = 0.65,
        IRagAnswerService? answerService = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(retriever);
        ArgumentNullException.ThrowIfNull(cases);

        var results = new List<RagEvalCaseResult>(cases.Count);
        var hitNumerator = 0;
        var hitDenominator = 0;
        var recallNumerator = 0;
        var recallDenominator = 0;
        var unanswerablePassed = 0;
        var unanswerableTotal = 0;

        foreach (var evalCase in cases)
        {
            if (evalCase.Answerable)
            {
                var hits = await retriever.SearchAsync(evalCase.Question, topK, minScore, ct: ct);
                var matchedExpected = evalCase.ExpectedDocumentTitles
                    .Count(expected => hits.Any(h => MatchesExpected(h.Chunk, expected)));
                var hit = matchedExpected > 0;

                hitDenominator++;
                if (hit)
                {
                    hitNumerator++;
                }

                recallDenominator += evalCase.ExpectedDocumentTitles.Count;
                recallNumerator += matchedExpected;

                results.Add(new RagEvalCaseResult(
                    Id: evalCase.Id,
                    Question: evalCase.Question,
                    Answerable: true,
                    ExpectedCount: evalCase.ExpectedDocumentTitles.Count,
                    FoundExpectedCount: matchedExpected,
                    Hit: hit,
                    RetrievedCount: hits.Count,
                    TopScore: hits.Count > 0 ? Math.Round(hits[0].Score, 4) : null,
                    TopChunkId: hits.Count > 0 ? hits[0].Chunk.ChunkId : null,
                    RefusedCorrectly: null,
                    AnswerPreview: null));
            }
            else
            {
                unanswerableTotal++;
                if (answerService is not null)
                {
                    var response = await answerService.AskAsync(evalCase.Question, topK, minScore, ct: ct);
                    var refused = !response.Grounded &&
                        response.Answer.Contains(RagGroundingRules.NotFoundReply, StringComparison.OrdinalIgnoreCase);
                    if (refused)
                    {
                        unanswerablePassed++;
                    }

                    results.Add(new RagEvalCaseResult(
                        Id: evalCase.Id,
                        Question: evalCase.Question,
                        Answerable: false,
                        ExpectedCount: 0,
                        FoundExpectedCount: 0,
                        Hit: false,
                        RetrievedCount: response.Sources.Count,
                        TopScore: response.Sources.Count > 0 ? response.Sources[0].Score : null,
                        TopChunkId: response.Sources.Count > 0 ? response.Sources[0].ChunkId : null,
                        RefusedCorrectly: refused,
                        AnswerPreview: response.Answer));
                }
                else
                {
                    var hits = await retriever.SearchAsync(evalCase.Question, topK, minScore, ct: ct);
                    results.Add(new RagEvalCaseResult(
                        Id: evalCase.Id,
                        Question: evalCase.Question,
                        Answerable: false,
                        ExpectedCount: 0,
                        FoundExpectedCount: 0,
                        Hit: false,
                        RetrievedCount: hits.Count,
                        TopScore: hits.Count > 0 ? Math.Round(hits[0].Score, 4) : null,
                        TopChunkId: hits.Count > 0 ? hits[0].Chunk.ChunkId : null,
                        RefusedCorrectly: null,
                        AnswerPreview: null));
                }
            }
        }

        return new RagEvalReport(
            TopK: topK,
            MinScore: minScore,
            HitNumerator: hitNumerator,
            HitDenominator: hitDenominator,
            RecallNumerator: recallNumerator,
            RecallDenominator: recallDenominator,
            UnanswerablePassed: unanswerablePassed,
            UnanswerableTotal: unanswerableTotal,
            IncludesGenerationCheck: answerService is not null,
            Results: results);
    }

    private static bool MatchesExpected(RagChunk chunk, string expectedDocumentAndTitle)
    {
        var parts = expectedDocumentAndTitle.Split("::", 2, StringSplitOptions.TrimEntries);
        var expectedDoc = parts[0];
        var expectedTitlePart = parts.Length > 1 ? parts[1] : string.Empty;

        return string.Equals(chunk.Document, expectedDoc, StringComparison.OrdinalIgnoreCase) &&
            (string.IsNullOrEmpty(expectedTitlePart) ||
             chunk.Title.Contains(expectedTitlePart, StringComparison.OrdinalIgnoreCase));
    }
}
