using System.Text;
using BookTranslator.Core.Books;

namespace BookTranslator.Core.StringTables;

/// <summary>A failure makes a translation unusable; a warning is only worth a look.</summary>
public sealed record TokenFindings(string? Failure, string? Warning);

/// <summary>What a format's <see cref="TokenRules"/> mean for a text and its translation.</summary>
public static class TokenCheck
{
    public static bool HasLetter(TokenRules rules, string text) =>
        rules.Token.Replace(text, "").EnumerateRunes().Any(Rune.IsLetter);

    public static int CountWords(TokenRules rules, string text, TextRules textRules) =>
        textRules.CountWords(rules.Token.Replace(text, " "));

    /// <summary>The order of tokens may change; their number may not.</summary>
    public static TokenFindings Check(TokenRules rules, string source, string translation)
    {
        IEnumerable<string> Tokens(string text, bool structural) => rules.Token.Matches(text)
            .Select(m => m.Value)
            .Where(t => rules.IsStructural(t) == structural)
            .Order(StringComparer.Ordinal);

        bool Same(bool structural) => Tokens(source, structural).SequenceEqual(Tokens(translation, structural));

        return new TokenFindings(
            Same(structural: true) ? null : "structural tokens differ",
            Same(structural: false) ? null : "format tokens differ");
    }
}
