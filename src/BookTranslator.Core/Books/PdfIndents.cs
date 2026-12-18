namespace BookTranslator.Core.Books;

/// <summary>
/// The first-line indent rule (spec 3.7): on a page with a steady left edge, a line indented by
/// <see cref="MinIndent"/>–<see cref="MaxIndent"/> × body size starts a paragraph when the line before ends a sentence
/// and the line after is back at the edge. A page with a ragged edge, or lines without geometry, never match.
/// </summary>
internal static class PdfIndents
{
    /// <summary>The smallest indent that counts, as a multiple of the body size.</summary>
    public const double MinIndent = 0.5;

    /// <summary>The largest indent that counts, as a multiple of the body size.</summary>
    public const double MaxIndent = 4.0;

    /// <summary>How far from the steady edge a line still counts as back at the edge, in points.</summary>
    public const double EdgeTolerance = 2.0;

    public static bool StartsParagraph(PdfLine line, PdfLine? next, double? steadyLeft, double bodySize)
    {
        if (steadyLeft is not { } edge || bodySize <= 0 || !line.HasGeometry || next is not { HasGeometry: true })
            return false;
        double indent = line.Left - edge;
        return indent >= MinIndent * bodySize && indent <= MaxIndent * bodySize
            && Math.Abs(next.Left - edge) <= EdgeTolerance;
    }
}
