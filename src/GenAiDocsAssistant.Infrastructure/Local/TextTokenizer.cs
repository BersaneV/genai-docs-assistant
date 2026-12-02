using System.Text.RegularExpressions;

namespace GenAiDocsAssistant.Infrastructure.Local;

/// <summary>Lowercasing, stop-word removal and a tiny suffix stemmer; shared by the hashing embedder and the extractive answerer.</summary>
internal static partial class TextTokenizer
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "a", "an", "and", "are", "as", "at", "be", "been", "but", "by", "can", "do", "does", "for", "from",
        "had", "has", "have", "how", "if", "in", "into", "is", "it", "its", "may", "of", "on", "or", "should",
        "so", "than", "that", "the", "their", "them", "then", "there", "these", "they", "this", "to", "was",
        "we", "were", "what", "when", "where", "which", "who", "why", "will", "with", "would", "you", "your",
    };

    public static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        foreach (Match m in Word().Matches(text.ToLowerInvariant()))
        {
            var token = m.Value;
            if (token.Length < 2 || StopWords.Contains(token))
            {
                continue;
            }

            tokens.Add(Stem(token));
        }

        return tokens;
    }

    private static string Stem(string t)
    {
        if (t.Length > 4 && t.EndsWith("ies", StringComparison.Ordinal))
        {
            return t[..^3] + "y";
        }

        if (t.Length > 5 && t.EndsWith("ing", StringComparison.Ordinal))
        {
            return t[..^3];
        }

        if (t.Length > 4 && t.EndsWith("ed", StringComparison.Ordinal))
        {
            return t[..^2];
        }

        if (t.Length > 3 && t.EndsWith('s') && !t.EndsWith("ss", StringComparison.Ordinal))
        {
            return t[..^1];
        }

        return t;
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();
}
