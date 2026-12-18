using System.Text.RegularExpressions;

namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Lukee lähdeaineistoluettelon (docs/corpus.md) ja tarkistaa lähdetiedostojen olemassaolon sekä luvat.
/// </summary>
public static partial class CorpusCatalogLoader
{
    [GeneratedRegex(@"\[[^\]]+\]\(([^)]+)\)")]
    private static partial Regex MarkdownLinkRegex();

    public static IReadOnlyList<RagCorpusDocument> LoadFromCorpusFile(string corpusMarkdownPath)
    {
        var fullCorpusPath = Path.GetFullPath(corpusMarkdownPath);
        if (!File.Exists(fullCorpusPath))
        {
            throw new FileNotFoundException("Lähdeaineistoluetteloa ei löytynyt.", fullCorpusPath);
        }

        var corpusDirectory = Path.GetDirectoryName(fullCorpusPath)
            ?? throw new InvalidOperationException("Lähdeaineistoluettelon hakemistoa ei voitu määrittää.");
        var normalizedBaseDir = Path.GetFullPath(corpusDirectory).TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        var documents = new List<RagCorpusDocument>();
        foreach (var rawLine in File.ReadLines(fullCorpusPath))
        {
            var line = rawLine.Trim();
            if (!line.StartsWith('|'))
            {
                continue;
            }

            var cells = line.Trim('|')
                .Split('|')
                .Select(c => c.Trim())
                .ToArray();

            // Lähdetaulukossa on 6 saraketta; ohitetaan otsikko-, erotin- ja arviointirivit
            if (cells.Length < 6)
            {
                continue;
            }

            var linkMatch = MarkdownLinkRegex().Match(cells[1]);
            if (!linkMatch.Success)
            {
                continue;
            }

            var relativeTarget = linkMatch.Groups[1].Value.Trim();
            var resolvedPath = Path.GetFullPath(Path.Combine(corpusDirectory, relativeTarget));
            if (!resolvedPath.StartsWith(normalizedBaseDir, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Lähdepolku osoittaa hyväksytyn hakemiston ulkopuolelle: {relativeTarget}");
            }

            if (!File.Exists(resolvedPath))
            {
                throw new FileNotFoundException($"Lähdeluetteloon merkittyä tiedostoa ei löytynyt: {relativeTarget}", resolvedPath);
            }

            var owner = cells[2];
            var allowExternal = cells[3].StartsWith("Kyllä", StringComparison.OrdinalIgnoreCase);
            var readers = cells[5];

            documents.Add(new RagCorpusDocument(
                Document: Path.GetFileName(resolvedPath),
                FilePath: resolvedPath,
                Owner: owner,
                Readers: readers,
                AllowExternalEmbedding: allowExternal));
        }

        if (documents.Count == 0)
        {
            throw new InvalidOperationException("Lähdeaineistoluettelosta ei löytynyt yhtään hyväksyttyä lähdetiedostoa.");
        }

        return documents;
    }
}
