using System.Security.Cryptography;
using System.Text;
using BookTranslator.Core.Books;

namespace BookTranslator.Core.StringTables;

/// <summary><paramref name="Words"/> counts no tokens. Oversized: a single text longer than the chunk size.</summary>
public sealed record StringBatch(IReadOnlyList<string> Texts, int Words, bool IsOversized);

/// <summary>Which texts go to the model, and together with which.</summary>
public static class StringBatcher
{
    public const int MaxStrings = 40;

    /// <summary>Distinct texts with a letter, in the order they first occur, cut by words and by count.</summary>
    public static IReadOnlyList<StringBatch> Plan(
        IReadOnlyList<StringUnit> units, TokenRules rules, int maxWords, TextRules textRules)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxWords);
        var batches = new List<StringBatch>();
        var current = new List<string>();
        int words = 0;

        void Close()
        {
            if (current.Count == 0) return;
            batches.Add(new StringBatch(current, words, words > maxWords));
            current = [];
            words = 0;
        }

        foreach (var text in units.Select(u => u.Text).Distinct(StringComparer.Ordinal))
        {
            if (!TokenCheck.HasLetter(rules, text)) continue;
            int count = TokenCheck.CountWords(rules, text, textRules);
            if (current.Count == MaxStrings || words + count > maxWords) Close();
            current.Add(text);
            words += count;
        }
        Close();
        return batches;
    }

    /// <summary>The same hash means every stored batch still belongs to the same texts.</summary>
    public static string Hash(IReadOnlyList<StringBatch> batches)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var batch in batches)
            hash.AppendData(Encoding.UTF8.GetBytes(NumberedLines.Format(batch.Texts) + "\n\n"));
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
