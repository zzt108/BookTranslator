using System.Globalization;
using System.Text.RegularExpressions;
using Reqnroll;

namespace BookTranslator.Specs.Steps;

/// <summary>A list of quoted texts: <c>"a", "b"</c>, or <c>(none)</c> for an empty list. <c>\n</c> is a line break, <c>\r</c> a carriage return.</summary>
public sealed record ListArg(IReadOnlyList<string> Items);

/// <summary>A <see cref="ListArg"/> cell that may also be <c>(null)</c>: no list at all.</summary>
public sealed record OptionalListArg(IReadOnlyList<string>? Items);

/// <summary>A quoted text in which <c>\n</c> is a line break and <c>\r</c> a carriage return.</summary>
public sealed record LinesArg(string Value);

/// <summary>Chunk sizes in words per paragraph: <c>[300, 300], [300]</c>, or <c>(none)</c>.</summary>
public sealed record ChunksArg(IReadOnlyList<IReadOnlyList<int>> Chunks);

[Binding]
public sealed class BookArgumentTransformations
{
    private const string None = "(none)";

    [StepArgumentTransformation]
    public ListArg ToList(string raw)
    {
        if (raw == None) return new ListArg([]);
        if (!Regex.IsMatch(raw, "^\"[^\"]*\"(, \"[^\"]*\")*$"))
            throw new FormatException($"List argument must be quoted texts or {None}, but was <{raw}>.");
        return new ListArg(Regex.Matches(raw, "\"([^\"]*)\"").Select(m => Unescape(m.Groups[1].Value)).ToList());
    }

    [StepArgumentTransformation]
    public OptionalListArg ToOptionalList(string raw) =>
        new(raw == "(null)" ? null : ToList(raw).Items);

    [StepArgumentTransformation]
    public LinesArg ToLines(string raw)
    {
        if (raw.Length < 2 || raw[0] != '"' || raw[^1] != '"')
            throw new FormatException($"Text argument must be double-quoted, but was <{raw}>.");
        return new LinesArg(Unescape(raw[1..^1]));
    }

    [StepArgumentTransformation]
    public ChunksArg ToChunks(string raw)
    {
        if (raw == None) return new ChunksArg([]);
        if (!Regex.IsMatch(raw, @"^\[\d+(, \d+)*\](, \[\d+(, \d+)*\])*$"))
            throw new FormatException($"Chunk argument must look like [300, 300], [300], but was <{raw}>.");
        return new ChunksArg(Regex.Matches(raw, @"\[([^\]]*)\]")
            .Select(m => (IReadOnlyList<int>)m.Groups[1].Value.Split(", ")
                .Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToList())
            .ToList());
    }

    private static string Unescape(string text) => text.Replace("\\r", "\r").Replace("\\n", "\n").Replace("\\u0001", "\u0001")
        .Replace("\\u00A0", "\u00A0").Replace("\\u0022", "\"");
}
