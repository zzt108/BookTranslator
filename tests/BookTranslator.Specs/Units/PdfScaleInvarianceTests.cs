using BookTranslator.Core.Books;
using NUnit.Framework;

namespace BookTranslator.Specs.Units;

/// <summary>
/// The PDF layout rules scale with the book (spec 3.3, 3.5–3.7): the same page, with all its geometry scaled to a body
/// size of 9, 12 or 16 pt, gives the same headings, marks, steady edge and indent. Each page is drawn in units of a
/// 12 pt body and multiplied by <c>body / 12</c>.
/// </summary>
[TestFixture]
public sealed class PdfScaleInvarianceTests
{
    private const double Unit = 12;

    /// <summary>A line of one-letter-per-character words; <c>^</c> before a digit makes it a 6-unit digit at
    /// <paramref name="markShift"/> units above the baseline (negative: below).</summary>
    private static PdfLine Line(double k, string text, double size, double left, double baseline, double markShift = 5)
    {
        var words = new List<PdfWord>();
        double x = left * k;
        foreach (var part in text.Split(' '))
        {
            var letters = new List<PdfLetterInfo>();
            var plain = new System.Text.StringBuilder();
            for (int i = 0; i < part.Length; i++)
            {
                bool mark = part[i] == '^';
                if (mark) i++;
                letters.Add(new PdfLetterInfo(part[i], (mark ? 6 : size) * k, "F", false, false, x,
                    (mark ? baseline + markShift : baseline) * k));
                plain.Append(part[i]);
            }
            double width = 6 * k * plain.Length;
            words.Add(new PdfWord(plain.ToString(), letters, x, x + width, baseline * k));
            x += width + 4 * k;
        }
        return new PdfLine(string.Join(' ', words.Select(w => w.Text)), words, size * k, "F", false, false, left * k, x,
            (baseline + size) * k, (baseline - 2) * k, baseline * k);
    }

    private static List<PdfLine> BodyLines(double k, int count, double top = 700) =>
        Enumerable.Range(0, count).Select(i => Line(k, "body text of the page.", Unit, 25, top - 14 * i)).ToList();

    private static PdfBookLayout Layout(params List<PdfLine>[] pages) =>
        new(pages.Select((lines, i) => new PdfPageLayout(i + 1, 595, 842, lines)).ToList());

    [TestCase(9)]
    [TestCase(12)]
    [TestCase(16)]
    public void TheBodySizeAndLinePitchScale(double body)
    {
        double k = body / Unit;
        var metrics = new PdfBookMetrics(Layout(BodyLines(k, 5)));

        metrics.BodySize.Should().BeApproximately(body, 1e-9);
        metrics.LinePitch.Should().BeApproximately(14 * k, 1e-9);
    }

    [TestCase(9)]
    [TestCase(12)]
    [TestCase(16)]
    public void HeadingLevelsDoNotDependOnTheBodySize(double body)
    {
        double k = body / Unit;
        // 24 units on two pages; 18 units on two pages and 17 units on one: one unit apart, one level
        var pages = new[] { 24.0, 24, 18, 18, 17 }
            .Select(size => BodyLines(k, 4).Prepend(Line(k, "Heading", size, 25, 760)).ToList()).ToList();
        var metrics = new PdfBookMetrics(Layout(pages.ToArray()));

        var headings = PdfHeadings.Find(pages, metrics.BodySize, metrics.SizeJitter);

        headings.LevelOf(pages[0][0]).Should().Be(1);
        headings.LevelOf(pages[2][0]).Should().Be(2);
        headings.LevelOf(pages[4][0]).Should().Be(2);
        headings.BodyHeadingLevel.Should().Be(3);
    }

    [TestCase(9)]
    [TestCase(12)]
    [TestCase(16)]
    public void RaisedAndBaselineMarksDoNotDependOnTheBodySize(double body)
    {
        double k = body / Unit;
        // a raised mark, and an OCR mark that sits a little below the baseline (0.4 units)
        var lines = new List<PdfLine>
        {
            Line(k, "Jung wrote^1 that", Unit, 25, 700),
            Line(k, "Zweifelsgedanken ^3, beeinflussen", Unit, 25, 686, markShift: -0.4)
        };
        lines.AddRange(BodyLines(k, 3, 672));
        var metrics = new PdfBookMetrics(Layout(lines));
        var linked = new HashSet<string>();

        PdfFootnoteMarks.Link(lines, [new PdfNote(1, "1", 1, "Letter."), new PdfNote(1, "3", 1, "Satan.")], metrics,
            linked);

        lines[0].Text.Should().Be($"Jung wrote{SourceBlock.ReferenceSlot} that");
        lines[1].Text.Should().Be($"Zweifelsgedanken {SourceBlock.ReferenceSlot}, beeinflussen");
        linked.Should().BeEquivalentTo(new[] { "p1:1:1", "p1:3:1" });
    }

    [TestCase(9)]
    [TestCase(12)]
    [TestCase(16)]
    public void TheSteadyEdgeAndTheIndentDoNotDependOnTheBodySize(double body)
    {
        double k = body / Unit;
        // the line after the indent stands 1.8 units off the edge: still at the edge
        var lines = new List<PdfLine>
        {
            Line(k, "A full line of text.", Unit, 25, 700),
            Line(k, "It ends here.", Unit, 25, 686),
            Line(k, "Da der Satz beginnt", Unit, 25 + 24, 672),
            Line(k, "und weitergeht", Unit, 25 + 1.8, 658),
            Line(k, "bis zum Ende.", Unit, 25, 644)
        };
        var metrics = new PdfBookMetrics(Layout(lines));

        metrics.SteadyLeft(1).Should().BeApproximately(25 * k, 1e-9);
        PdfIndents.StartsParagraph(lines[2], lines[3], metrics.SteadyLeft(1), metrics.BodySize).Should().BeTrue();
        PdfIndents.StartsParagraph(lines[3], lines[4], metrics.SteadyLeft(1), metrics.BodySize).Should().BeFalse();
    }
}
