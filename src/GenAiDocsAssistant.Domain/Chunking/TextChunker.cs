using System.Text;
using System.Text.RegularExpressions;
using GenAiDocsAssistant.Domain.Errors;

namespace GenAiDocsAssistant.Domain.Chunking;

/// <summary>
/// Pure domain service: splits text into chunks of at most <see cref="ChunkingOptions.MaxChars"/>,
/// packing whole paragraphs first, then sentences/lines, then words, with a word-aligned overlap.
/// It lives in the Domain because it is a deterministic business rule about what a "chunk" is (no IO).
/// </summary>
public sealed partial class TextChunker
{
    private readonly ChunkingOptions _options;

    public TextChunker(ChunkingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.MaxChars < 20)
        {
            throw new DomainException("Chunk size must be at least 20 characters.");
        }

        if (options.OverlapChars < 0 || options.OverlapChars >= options.MaxChars)
        {
            throw new DomainException("Chunk overlap must be between 0 and the chunk size (exclusive).");
        }

        _options = options;
    }

    public IReadOnlyList<string> Split(string text)
    {
        var units = ToUnits(text ?? string.Empty);
        var chunks = new List<string>();
        var current = new StringBuilder();
        var max = _options.MaxChars;

        foreach (var (unit, startsParagraph) in units)
        {
            var separator = current.Length == 0 ? string.Empty : startsParagraph ? "\n\n" : " ";
            if (current.Length + separator.Length + unit.Length <= max)
            {
                current.Append(separator).Append(unit);
                continue;
            }

            if (current.Length > 0)
            {
                var flushed = current.ToString();
                chunks.Add(flushed);
                current.Clear();
                // The overlap is shortened so that "tail + separator + unit" never exceeds the chunk size.
                var gap = startsParagraph ? "\n\n" : " ";
                var tail = OverlapTail(flushed, Math.Min(_options.OverlapChars, max - unit.Length - gap.Length));
                if (tail.Length > 0)
                {
                    current.Append(tail).Append(gap);
                }
            }

            current.Append(unit);
        }

        if (current.Length > 0)
        {
            chunks.Add(current.ToString());
        }

        return chunks;
    }

    private List<(string Text, bool StartsParagraph)> ToUnits(string text)
    {
        var units = new List<(string, bool)>();
        var paragraphs = ParagraphBreak().Split(text.Replace("\r\n", "\n", StringComparison.Ordinal));
        foreach (var paragraph in paragraphs.Select(p => p.Trim()).Where(p => p.Length > 0))
        {
            var pieces = paragraph.Length <= _options.MaxChars
                ? [paragraph]
                : SentenceOrLineBreak().Split(paragraph).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();

            var first = true;
            foreach (var piece in pieces.SelectMany(HardSplit))
            {
                units.Add((piece, first));
                first = false;
            }
        }

        return units;
    }

    private IEnumerable<string> HardSplit(string piece)
    {
        while (piece.Length > _options.MaxChars)
        {
            var cut = piece.LastIndexOf(' ', _options.MaxChars - 1);
            if (cut <= 0)
            {
                cut = _options.MaxChars;
            }

            yield return piece[..cut].TrimEnd();
            piece = piece[cut..].TrimStart();
        }

        if (piece.Length > 0)
        {
            yield return piece;
        }
    }

    private static string OverlapTail(string text, int length)
    {
        length = Math.Min(length, text.Length / 2);
        if (length <= 0)
        {
            return string.Empty;
        }

        var tail = text[^length..];
        var firstSpace = tail.IndexOf(' ');
        return firstSpace < 0 ? string.Empty : tail[(firstSpace + 1)..].Trim();
    }

    [GeneratedRegex(@"\n\s*\n")]
    private static partial Regex ParagraphBreak();

    [GeneratedRegex(@"(?<=[.!?])\s+|\n")]
    private static partial Regex SentenceOrLineBreak();
}
