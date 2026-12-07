using System.Globalization;
using System.Text.RegularExpressions;
using Reqnroll;

namespace SpecCatalog
{
    /// <summary>A text cell: <c>"..."</c> gives the inner text (edge whitespace kept), <c>(null)</c> gives null.</summary>
    public sealed record TextArg(string? Value);

    /// <summary>A book title cell: a text cell, <c>(n characters)</c> for a title of n times "x", or
    /// <c>(n characters, emoji at i)</c> for the same with a two-unit emoji at UTF-16 index i (0-based).</summary>
    public sealed record TitleArg(string? Value);

    /// <summary>
    /// Owns the text-to-value parsing of step arguments. Anything unrecognised throws, so a cell that lost
    /// its quotes fails loudly instead of passing silently. Add one transformation per value type the
    /// project's steps need (dates, colours, ...); keep them in this class.
    /// </summary>
    [Binding]
    public sealed class ArgumentTransformations
    {
        private const string NullToken = "(null)";

        [StepArgumentTransformation]
        public TextArg ToText(string raw)
        {
            if (raw == NullToken)
            {
                return new TextArg(null);
            }

            if (raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"')
            {
                return new TextArg(raw[1..^1]);
            }

            throw new FormatException(
                $"Text argument must be a double-quoted string or {NullToken}, but was <{raw}>.");
        }

        [StepArgumentTransformation]
        public TitleArg ToTitle(string raw)
        {
            var generated = Regex.Match(raw, @"^\((\d+) characters(?:, emoji at (\d+))?\)$");
            if (!generated.Success)
            {
                return new TitleArg(ToText(raw).Value);
            }

            var title = new string('x', Number(generated.Groups[1]));
            if (generated.Groups[2].Success)
            {
                var at = Number(generated.Groups[2]);
                title = title[..at] + "\U0001F4D6" + title[(at + 2)..];
            }

            return new TitleArg(title);
        }

        private static int Number(Group group) => int.Parse(group.Value, CultureInfo.InvariantCulture);
    }
}
