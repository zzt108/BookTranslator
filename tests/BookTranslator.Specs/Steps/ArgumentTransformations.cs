using Reqnroll;

namespace SpecCatalog
{
    /// <summary>A text cell: <c>"..."</c> gives the inner text (edge whitespace kept), <c>(null)</c> gives null.</summary>
    public sealed record TextArg(string? Value);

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
    }
}
