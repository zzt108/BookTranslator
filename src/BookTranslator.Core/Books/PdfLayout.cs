namespace BookTranslator.Core.Books;

// The line model of a PDF page. Plain immutable records, no PdfPig types: the classifier code and its tests do not
// need a PDF. Coordinates are PDF points, y grows upwards (Top > Bottom).

/// <summary>One letter: its size, font, style, left edge and baseline.</summary>
public sealed record PdfLetterInfo(char Value, double Size, string Font, bool Bold, bool Italic, double Left,
                                   double Baseline);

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
