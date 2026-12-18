using System.Text.RegularExpressions;

namespace ArjenRuokaApuri.Api.Rag;

/// <summary>
/// Pilkkoo Markdown-dokumentin otsikkopolkujen ja enimmäiskoon mukaan säilyttäen alkuperäisen tekstin.
/// </summary>
public static partial class MarkdownChunker
{
    [GeneratedRegex(@"^(#{1,6})\s+(.+?)\s*#*\s*$")]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"\n\s*\n")]
    private static partial Regex ParagraphBreakRegex();

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex SentenceBoundaryRegex();

    public static IReadOnlyList<RagChunk> ChunkMarkdown(
        string document,
        string text,
        int maxChars = 800,
        int overlapChars = 200,
        string owner = "Arjen ruoka-apuri -harjoitusprojekti",
        string readers = "Paikalliset käyttäjät (2 hengen kotitalous)")
    {
        if (string.IsNullOrWhiteSpace(document))
        {
            throw new ArgumentException("Dokumentin nimi ei saa olla tyhjä.", nameof(document));
        }

        if (maxChars <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxChars), "maxChars täytyy olla positiivinen.");
        }

        if (overlapChars < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(overlapChars), "overlapChars ei voi olla negatiivinen.");
        }

        if (maxChars <= overlapChars)
        {
            throw new ArgumentOutOfRangeException(nameof(maxChars), "maxChars täytyy olla suurempi kuin overlapChars.");
        }

        var normalized = (text ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal);
        var chunks = new List<RagChunk>();

        foreach (var (title, body) in ExtractSections(document, normalized))
        {
            var paragraphs = SplitParagraphs(body);
            foreach (var passage in PackParagraphs(paragraphs, maxChars, overlapChars))
            {
                chunks.Add(new RagChunk(
                    ChunkId: $"{document}#{chunks.Count}",
                    Document: document,
                    Title: title,
                    Text: passage,
                    Owner: owner,
                    Readers: readers));
            }
        }

        return chunks;
    }

    private static IEnumerable<(string Title, string Body)> ExtractSections(string document, string text)
    {
        var path = new List<(int Level, string Heading)>();
        var bodyLines = new List<string>();

        string CurrentTitle() =>
            path.Count > 0 ? string.Join(" > ", path.Select(p => p.Heading)) : document;

        foreach (var line in text.Split('\n'))
        {
            var match = HeadingRegex().Match(line);
            if (!match.Success)
            {
                bodyLines.Add(line);
                continue;
            }

            var pendingBody = string.Join('\n', bodyLines).Trim();
            if (!string.IsNullOrWhiteSpace(pendingBody))
            {
                yield return (CurrentTitle(), pendingBody);
            }

            bodyLines.Clear();
            var level = match.Groups[1].Value.Length;
            var heading = match.Groups[2].Value.Trim();
            path = path.Where(p => p.Level < level).ToList();
            path.Add((level, heading));
        }

        var trailingBody = string.Join('\n', bodyLines).Trim();
        if (!string.IsNullOrWhiteSpace(trailingBody))
        {
            yield return (CurrentTitle(), trailingBody);
        }
    }

    private static List<string> SplitParagraphs(string body) =>
        ParagraphBreakRegex()
            .Split(body)
            .Select(p => p.Trim())
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToList();

    private static IEnumerable<string> PackParagraphs(
        List<string> paragraphs,
        int maxChars,
        int overlapChars)
    {
        var current = new List<string>();

        static int PackedLength(IReadOnlyList<string> parts) =>
            parts.Sum(p => p.Length) + 2 * Math.Max(parts.Count - 1, 0);

        foreach (var piece in paragraphs.SelectMany(p => SplitLongParagraph(p, maxChars)))
        {
            if (current.Count > 0 && PackedLength([.. current, piece]) > maxChars)
            {
                yield return string.Join("\n\n", current);
                var tail = current[^1];
                current = tail.Length <= overlapChars && PackedLength([tail, piece]) <= maxChars
                    ? [tail]
                    : [];
            }

            current.Add(piece);
        }

        if (current.Count > 0)
        {
            yield return string.Join("\n\n", current);
        }
    }

    private static IEnumerable<string> SplitLongParagraph(string paragraph, int maxChars)
    {
        if (paragraph.Length <= maxChars)
        {
            yield return paragraph;
            yield break;
        }

        var piece = string.Empty;
        foreach (var rawSentence in SentenceBoundaryRegex().Split(paragraph))
        {
            var sentence = rawSentence.Trim();
            if (string.IsNullOrEmpty(sentence))
            {
                continue;
            }

            while (sentence.Length > maxChars)
            {
                if (!string.IsNullOrEmpty(piece))
                {
                    yield return piece;
                    piece = string.Empty;
                }

                yield return sentence[..maxChars];
                sentence = sentence[maxChars..];
            }

            if (!string.IsNullOrEmpty(piece) && piece.Length + 1 + sentence.Length > maxChars)
            {
                yield return piece;
                piece = sentence;
            }
            else
            {
                piece = string.IsNullOrEmpty(piece) ? sentence : $"{piece} {sentence}";
            }
        }

        if (!string.IsNullOrEmpty(piece))
        {
            yield return piece;
        }
    }
}
