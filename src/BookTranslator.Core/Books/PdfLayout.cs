namespace BookTranslator.Core.Books;

// The line model of a PDF page. Plain immutable records, no PdfPig types: the classifier code and its tests do not
// need a PDF. Coordinates are PDF points, y grows upwards (Top > Bottom).

/// <summary>
/// One letter: its size, font, style, left edge and baseline. <see cref="Value"/> is its first character;
/// <paramref name="Chars"/> is all of its characters when it is a ligature ("fi" as one letter), else null.
/// <paramref name="GlyphRise"/> is the glyph box's bottom above the baseline and <paramref name="GlyphHeight"/> its
/// height (PDF points); 0 means unknown.
/// </summary>
public sealed record PdfLetterInfo(char Value, double Size, string Font, bool Bold, bool Italic, double Left,
                                   double Baseline, string? Chars = null, double GlyphRise = 0, double GlyphHeight = 0)
{
    /// <summary>All characters of the letter: one, or several for a ligature.</summary>
    public string Text => Chars ?? Value.ToString();

    /// <summary>A raised mark's letters are smaller than this share of the text size around them.</summary>
    public const double MarkSizeRatio = 0.75;

    /// <summary>
    /// The letter is clearly smaller than <paramref name="textSize"/> (a body or line size): a raised mark or a note
    /// letter. A size of 0 (invisible text, spacing) is never small.
    /// </summary>
    public bool IsSmall(double textSize) => Size > 0 && Size < MarkSizeRatio * textSize;

    /// <summary>A superior figure's glyph box rises at least this share of the letter size above the baseline.</summary>
    public const double SuperiorRiseRatio = 0.15;

    /// <summary>A superior figure's glyph box is at most this share of the letter size high.</summary>
    public const double SuperiorHeightRatio = 0.55;

    /// <summary>
    /// The letter is a digit the font draws raised and small (a superior figure, spec 3.6 PR B; whatever its font size):
    /// its glyph box sits above the baseline and is low compared with the letter size. Unknown geometry (0) is never one.
    /// </summary>
    public bool IsSuperiorFigure =>
        Size > 0 && GlyphHeight > 0 && char.IsAsciiDigit(Value) && Text.Length == 1
        && GlyphRise >= SuperiorRiseRatio * Size && GlyphHeight <= SuperiorHeightRatio * Size;
}

/// <summary>A word of a line, with its letters.</summary>
public sealed record PdfWord(string Text, IReadOnlyList<PdfLetterInfo> Letters, double Left, double Right,
                             double Baseline);

/// <summary>
/// A text line. <see cref="Size"/> and <see cref="Font"/> are the dominant ones of its letters. A line read without
/// geometry (page fallback) has no words and all numbers 0.
/// </summary>
public sealed record PdfLine(string Text, IReadOnlyList<PdfWord> Words, double Size, string Font, bool Bold,
                             bool Italic, double Left, double Right, double Top, double Bottom, double Baseline)
{
    /// <summary>A line of text without geometry.</summary>
    public static PdfLine Plain(string text) => new(text, [], 0, "", false, false, 0, 0, 0, 0, 0);

    /// <summary>True when the line carries real geometry (it came from the layout analysis).</summary>
    public bool HasGeometry => Words.Count > 0;

    /// <summary>
    /// Raised marks that the layout analysis put on lines of their own and the mark step attached to this line, in
    /// order of their left edge.
    /// </summary>
    public IReadOnlyList<PdfMark> Marks { get; init; } = [];

    /// <summary>
    /// The note keys of the reference slots (<see cref="SourceBlock.ReferenceSlot"/>) in <see cref="Text"/>, in slot
    /// order; set by the mark step.
    /// </summary>
    public IReadOnlyList<string> References { get; init; } = [];
}

/// <summary>A raised footnote mark detached from its own line: its printed text and left edge.</summary>
public sealed record PdfMark(string Text, double Left);

/// <summary>A page: its 1-based number, size and lines in reading order.</summary>
public sealed record PdfPageLayout(int Number, double Width, double Height, IReadOnlyList<PdfLine> Lines);

/// <summary>All pages of a book, empty pages included (page numbers count).</summary>
public sealed record PdfBookLayout(IReadOnlyList<PdfPageLayout> Pages);
