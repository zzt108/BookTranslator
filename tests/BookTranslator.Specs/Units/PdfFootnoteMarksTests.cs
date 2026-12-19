using BookTranslator.Core.Books;
using NUnit.Framework;

namespace BookTranslator.Specs.Units;

/// <summary>Unit checks of <see cref="PdfFootnoteMarks"/> and the note links of the PDF reader (spec 3.6).</summary>
[TestFixture]
public sealed class PdfFootnoteMarksTests
{
    private const double Pitch = 14;

    private static PdfLetterInfo Letter(char c, double size, double baseline) => new(c, size, "F", false, false, 25, baseline);

    /// <summary>
    /// A line <paramref name="row"/> pitches below the top; <c>^</c> before a digit makes it small and raised by
    /// <paramref name="rise"/> points.
    /// </summary>
    private static PdfLine Line(string text, double row, double size = 12, double rise = 5)
    {
        double baseline = 760 - row * Pitch;
        var words = new List<PdfWord>();
        double left = 25;
        foreach (var part in text.Split(' '))
        {
            var letters = new List<PdfLetterInfo>();
            var plain = new System.Text.StringBuilder();
            for (int i = 0; i < part.Length; i++)
            {
                bool raised = part[i] == '^';
                if (raised) i++;
                letters.Add(Letter(part[i], raised ? 6 : size, raised ? baseline + rise : baseline));
                plain.Append(part[i]);
            }
            words.Add(new PdfWord(plain.ToString(), letters, left, left + 6 * plain.Length, baseline));
            left += 6 * plain.Length + 4;
        }
        var visible = string.Join(' ', words.Select(w => w.Text));
        return new PdfLine(visible, words, size, "F", false, false, 25, left, baseline + size * 0.7, baseline, baseline);
    }

    private static PdfBookLayout Layout(params PdfLine[][] pages) =>
        new(pages.Select((lines, i) => new PdfPageLayout(i + 1, 595, 842, lines)).ToList());

    [Test]
    public void ARaisedDigitAfterALigatureLetterBecomesASlot()
    {
        // "fi" is one letter in the PDF, so the word has 3 characters but 2 letters: "fi" + a raised 1
        double baseline = 760;
        var letters = new List<PdfLetterInfo>
        {
            new('f', 12, "F", false, false, 25, baseline, "fi"),
            Letter('1', 6, baseline + 5),
        };
        var word = new PdfWord("fi1", letters, 25, 40, baseline);
        var line = new PdfLine("fi1", [word], 12, "F", false, false, 25, 40, baseline + 8, baseline, baseline);
        var lines = new List<PdfLine> { line, Line("it was late.", 1) };
        var metrics = new PdfBookMetrics(Layout(lines.ToArray()));
        var linked = new HashSet<string>();

        PdfFootnoteMarks.Link(lines, [new PdfNote(1, "1", 1, "Note.")], metrics, linked);

        lines[0].Text.Should().Be($"fi{SourceBlock.ReferenceSlot}");
        lines[0].References.Should().Equal("p1:1:1");
    }

    [Test]
    public void ARaisedDigitRunInAWordBecomesASlot()
    {
        var lines = new List<PdfLine> { Line("Jung wrote^1^2 that", 0), Line("it was late.", 1) };
        var metrics = new PdfBookMetrics(Layout(lines.ToArray()));
        var linked = new HashSet<string>();

        PdfFootnoteMarks.Link(lines, [new PdfNote(1, "12", 1, "Letter.")], metrics, linked);

        lines[0].Text.Should().Be($"Jung wrote{SourceBlock.ReferenceSlot} that");
        lines[0].References.Should().Equal("p1:12:1");
        linked.Should().Equal("p1:12:1");
    }

    [Test]
    public void AnOcrMarkRaisedByLessThanAPointIsAMark()
    {
        // Antwort auf Hiob p10: the OCR layer raises the 4.8 pt mark of "novit 1" by about 1 pt only
        var lines = new List<PdfLine> { Line("si eum novit ^1 so", 0, rise: 0.95), Line("it was.", 1) };
        var metrics = new PdfBookMetrics(Layout(lines.ToArray()));
        var linked = new HashSet<string>();

        PdfFootnoteMarks.Link(lines, [new PdfNote(1, "1", 1, "Cap. V.")], metrics, linked);

        lines[0].Text.Should().Be($"si eum novit {SourceBlock.ReferenceSlot} so");
        linked.Should().Equal("p1:1:1");
    }

    [Test]
    public void ASmallDigitOnTheBaselineIsAMarkWhenThePageHasThatNote()
    {
        // spec 3.6: the OCR layer of Antwort auf Hiob p22 leaves note 3 on the baseline
        var lines = new List<PdfLine> { Line("Zweifelsgedanken ^3, beeinflussen", 0, rise: 0), Line("it was.", 1) };
        var metrics = new PdfBookMetrics(Layout(lines.ToArray()));

        PdfFootnoteMarks.Link(lines, [new PdfNote(1, "3", 1, "Satan.")], metrics, new HashSet<string>());

        lines[0].Text.Should().Be($"Zweifelsgedanken {SourceBlock.ReferenceSlot}, beeinflussen");
    }

    [Test]
    public void ASmallDigitOnTheBaselineWithoutANoteStaysAsPrinted()
    {
        var lines = new List<PdfLine> { Line("Zweifelsgedanken ^3, beeinflussen", 0, rise: 0), Line("it was.", 1) };
        var metrics = new PdfBookMetrics(Layout(lines.ToArray()));

        PdfFootnoteMarks.Link(lines, [], metrics, new HashSet<string>());

        lines[0].Text.Should().Be("Zweifelsgedanken 3, beeinflussen");
    }

    [Test]
    public void ARaisedDigitWithoutANoteStaysAsPrinted()
    {
        var lines = new List<PdfLine> { Line("x^2 grows", 0), Line("fast.", 1) };
        var metrics = new PdfBookMetrics(Layout(lines.ToArray()));

        PdfFootnoteMarks.Link(lines, [new PdfNote(1, "1", 1, "Other.")], metrics, new HashSet<string>());

        lines[0].Text.Should().Be("x2 grows");
        lines[0].References.Should().BeEmpty();
    }

    [Test]
    public void TheReaderCountsTheLinkedNotesAndKeepsTheOthersLoose()
    {
        var layout = Layout(
            [Line("A mark^1 here.", 0), Line("A second paragraph follows", 1),
             Line("on the same page.", 2), Line("1. Linked.", 4, 8), Line("2. Loose.", 4.7, 8)],
            [Line("The second page starts anew.", 0), Line("And ends.", 1)]);

        var text = PdfBookReader.Paragraphs(layout, TextRules.Spaced);

        text.Notes.Select(n => n.Key).Should().Equal("p1:1:1", "p1:2:1");
        text.Linked.Should().Be(1);
        text.Blocks.Select(b => string.Join(",", b.LooseNotes)).Should().Equal("", "p1:2:1", "");
        text.Blocks[0].References.Should().Equal("p1:1:1");
    }

    /// <summary>
    /// A body-size line of one word (<paramref name="text"/>); a letter whose index is in <paramref name="superior"/>
    /// gets a raised, low glyph box of a font-drawn superior figure (rise 0.26, height 0.44 of the size).
    /// </summary>
    private static PdfLine SuperiorLine(string text, params int[] superior)
    {
        const double size = 12, baseline = 760;
        var letters = text.Select((c, i) => superior.Contains(i)
            ? new PdfLetterInfo(c, size, "F", false, false, 25 + 6 * i, baseline, null, 0.26 * size, 0.44 * size)
            : new PdfLetterInfo(c, size, "F", false, false, 25 + 6 * i, baseline, null, 0, 0.7 * size))
            .ToList();
        var word = new PdfWord(text, letters, 25, 25 + 6 * text.Length, baseline);
        return new PdfLine(text, [word], size, "F", false, false, 25, 25 + 6 * text.Length, baseline + 8.4, baseline,
            baseline);
    }

    private static List<PdfLine> Linked(PdfLine first, string label, out HashSet<string> linked)
    {
        var lines = new List<PdfLine> { first, Line("it was late.", 1) };
        var metrics = new PdfBookMetrics(Layout(lines.ToArray()));
        linked = [];
        PdfFootnoteMarks.Link(lines, [new PdfNote(1, label, 1, "Note.")], metrics, linked);
        return lines;
    }

    [Test]
    public void ASuperiorFigureAtBodySizeInsideAWordIsAMark()
    {
        var lines = Linked(SuperiorLine("ever.27", 5, 6), "27", out var linked);

        lines[0].Text.Should().Be($"ever.{SourceBlock.ReferenceSlot}");
        linked.Should().Equal("p1:27:1");
    }

    [Test]
    public void ABodySizeDigitOnTheBaselineIsNoMark()
    {
        var lines = Linked(SuperiorLine("ever.27"), "27", out var linked);

        lines[0].Text.Should().Be("ever.27");
        linked.Should().BeEmpty();
    }

    [Test]
    public void ASuperiorFigureRightAfterANumberIsAMarkAndTheNumberStays()
    {
        var lines = Linked(SuperiorLine("p.106", 4), "6", out var linked);

        lines[0].Text.Should().Be($"p.10{SourceBlock.ReferenceSlot}");
        linked.Should().Equal("p1:6:1");
    }

    [Test]
    public void ASuperscriptDigitCharacterIsNeverAMark()
    {
        // U+2076 is a digit sign of its own, not an ASCII digit, whatever its glyph box looks like
        var lines = Linked(SuperiorLine("ever.\u2076", 5), "6", out var linked);

        lines[0].Text.Should().Be("ever.\u2076");
        linked.Should().BeEmpty();
    }

    [Test]
    public void ALetterWithoutGlyphGeometryIsNeverASuperiorFigure()
    {
        var letter = new PdfLetterInfo('2', 12, "F", false, false, 25, 760);

        letter.IsSuperiorFigure.Should().BeFalse();
    }

    [Test]
    public void TheSuperiorFigureThresholdsSitInTheGapOfTheMeasuredBook()
    {
        // Schluetter: mark digits rise 0.24-0.28 and are 0.41-0.46 high; other digits rise <= 0 and are >= 0.66 high
        PdfLetterInfo Digit(double rise, double height) =>
            new('2', 10, "F", false, false, 25, 760, null, rise * 10, height * 10);

        Digit(0.24, 0.46).IsSuperiorFigure.Should().BeTrue();
        Digit(0.28, 0.41).IsSuperiorFigure.Should().BeTrue();
        Digit(0.00, 0.70).IsSuperiorFigure.Should().BeFalse();
        Digit(0.14, 0.46).IsSuperiorFigure.Should().BeFalse();
        Digit(0.26, 0.66).IsSuperiorFigure.Should().BeFalse();
    }

    [Test]
    public void TheSuperiorFigureLimitsThemselvesCount()
    {
        const double size = 10;
        PdfLetterInfo Digit(double rise, double height) => new('2', size, "F", false, false, 25, 760, null, rise, height);
        double minRise = PdfLetterInfo.SuperiorRiseRatio * size, maxHeight = PdfLetterInfo.SuperiorHeightRatio * size;

        Digit(minRise, maxHeight).IsSuperiorFigure.Should().BeTrue();
        Digit(minRise - 0.01, maxHeight).IsSuperiorFigure.Should().BeFalse();
        Digit(minRise, maxHeight + 0.01).IsSuperiorFigure.Should().BeFalse();
    }

    [Test]
    public void OnlyASingleAsciiDigitWithAKnownSizeCanBeASuperiorFigure()
    {
        PdfLetterInfo Raised(char value, double size = 10, string? chars = null) =>
            new(value, size, "F", false, false, 25, 760, chars, 2.5, 4.4);

        Raised('2').IsSuperiorFigure.Should().BeTrue();
        Raised('a').IsSuperiorFigure.Should().BeFalse();
        Raised('2', size: 0).IsSuperiorFigure.Should().BeFalse();
        Raised('1', chars: "12").IsSuperiorFigure.Should().BeFalse();
    }
}
