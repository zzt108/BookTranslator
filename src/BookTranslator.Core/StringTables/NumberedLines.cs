using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using BookTranslator.Core.Translation;

namespace BookTranslator.Core.StringTables;

/// <summary>The numbered lines of a batch are not what was asked for; the message says what is wrong.</summary>
public sealed class NumberedLinesException(string message) : BadAnswerException(message);

/// <summary><paramref name="Texts"/> has one entry per asked line; null means: ask this string alone.</summary>
public sealed record SalvagedLines(IReadOnlyList<string?> Texts, string Reason);

/// <summary>A batch as the model sees it: one <c>[n] text</c> line per string.</summary>
public static partial class NumberedLines
{
    [GeneratedRegex(@"^\s*\[(\d{1,9})\](.*)$")]
    private static partial Regex Line();

    // A prefix that lost its ']': whatever follows the number cannot be trusted.
    [GeneratedRegex(@"^\s*\[([0-9]{1,9})(?![0-9\]])")]
    private static partial Regex Unclosed();

    public static string Format(IReadOnlyList<string> texts) =>
        string.Join('\n', texts.Select((text, i) => text.AsSpan().IndexOfAny('\r', '\n') < 0
            ? $"[{i + 1}] {text}"
            : throw new ArgumentException("A numbered line cannot hold a line break.", nameof(texts))));

    /// <summary>The trimmed texts of exactly <c>[1]</c> to <c>[count]</c>, each once and in order.</summary>
    public static IReadOnlyList<string> Parse(string response, int count)
    {
        var lines = SplitLines(response);
        if (lines.Count == 0) throw new EmptyResponseException();

        var parsed = lines.Select((l, i) => Line().Match(l) is { Success: true } m
                ? (Number: int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), Text: m.Groups[2].Value.Trim())
                : throw new NumberedLinesException($"unnumbered line {i + 1} of {lines.Count}: \"{Excerpt(l)}\""))
            .ToList();

        var seen = new HashSet<int>();
        foreach (var (number, _) in parsed)
        {
            if (number < 1 || number > count) throw new NumberedLinesException($"extra {number}");
            if (!seen.Add(number)) throw new NumberedLinesException($"duplicate {number}");
        }
        for (int n = 1; n <= count; n++)
            if (!seen.Contains(n)) throw new NumberedLinesException($"missing {n}");
        for (int i = 0; i < parsed.Count; i++)
        {
            if (parsed[i].Number != i + 1) throw new NumberedLinesException("wrong order");
            if (parsed[i].Text.Length == 0) throw new NumberedLinesException($"empty text for {i + 1}");
            // A control character could not be written into the XML.
            if (!IsXmlText(parsed[i].Text)) throw new NumberedLinesException($"invalid character in {i + 1}");
        }
        return parsed.Select(p => p.Text).ToList();
    }

    /// <summary>
    /// The good lines of an answer that failed <see cref="Parse"/>, or null when it cannot be salvaged: only an answer
    /// with every line at its place, under its own number, closed or not, is salvaged.
    /// </summary>
    public static SalvagedLines? Salvage(string response, int count)
    {
        var lines = SplitLines(response);
        if (lines.Count != count) return null;

        var texts = new string?[count];
        var failures = new List<string>();
        for (int i = 0; i < count; i++)
        {
            int number = i + 1;
            if (Line().Match(lines[i]) is { Success: true } closed)
            {
                if (!IsNumber(closed.Groups[1].Value, number)) return null;
                var text = closed.Groups[2].Value.Trim();
                if (text.Length == 0) failures.Add($"empty text for {number}");
                else if (!IsXmlText(text)) failures.Add($"invalid character in {number}");
                else texts[i] = text;
            }
            else if (Unclosed().Match(lines[i]) is { Success: true } unclosed
                     && IsNumber(unclosed.Groups[1].Value, number))
                failures.Add($"unclosed prefix in {number}");
            else return null;
        }
        return failures.Count > 0 ? new SalvagedLines(texts, string.Join("; ", failures)) : null;
    }

    private static List<string> SplitLines(string response) =>
        ResponseCleaner.StripThinking(response).Split('\n')
            .Select(l => l.TrimEnd('\r'))
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

    private static bool IsNumber(string digits, int expected) =>
        int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number == expected;

    /// <summary>The start of a refused line, on one line, for the log.</summary>
    private static string Excerpt(string line)
    {
        const int max = 60;
        var clean = string.Create(line.Trim().Length, line.Trim(), static (span, source) =>
        {
            for (int i = 0; i < source.Length; i++) span[i] = char.IsControl(source[i]) ? '?' : source[i];
        });
        return clean.Length > max ? clean[..max] + "…" : clean;
    }

    private static bool IsXmlText(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (XmlConvert.IsXmlChar(text[i])) continue;
            if (i + 1 < text.Length && XmlConvert.IsXmlSurrogatePair(text[i + 1], text[i])) { i++; continue; }
            return false;
        }
        return true;
    }
}
