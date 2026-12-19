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
                    (mark ? baseline + markShift : baseline) * k, null, mark ? 1.5 * k : 0, mark ? 2.6 * k : 0));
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
    public void WhichShortLinesGetALevelDoesNotDependOnTheBodySize(double body)
    {
        double k = body / Unit;
        // a lone short line, one in 11 units (within the size wobble), one beside a line 4.3 units lower, one in
        // 7-unit small print, and two short lines in a row (a table)
        var lines = BodyLines(k, 3, 760);
        lines.AddRange([
            Line(k, "A New Section", Unit, 25, 714),
            Line(k, "body text of the page.", Unit, 25, 700),
            Line(k, "Slightly Small", 11, 25, 686),
            Line(k, "body text of the page.", Unit, 25, 672),
            Line(k, "science.", Unit, 25, 658),
            Line(k, "Los Angeles Times", Unit, 280, 653.7),
            Line(k, "body text of the page.", Unit, 25, 640),
            Line(k, "Q175.C246", 7, 25, 626),
            Line(k, "body text of the page.", Unit, 25, 612),
            Line(k, "YIN", Unit, 25, 598),
            Line(k, "FEMININE", Unit, 25, 584),
            Line(k, "body text of the page.", Unit, 25, 570)
        ]);
        var metrics = new PdfBookMetrics(Layout(lines));
        bool IsShort(PdfLine l) => l.Text.Length < 18 && !l.Text.EndsWith('.');
        bool HasLevel(string text) => PdfBodyHeadings.HasLevel(lines, lines.FindIndex(l => l.Text == text), IsShort, metrics);

        HasLevel("A New Section").Should().BeTrue();
        HasLevel("Slightly Small").Should().BeTrue();
        HasLevel("Los Angeles Times").Should().BeFalse();
        HasLevel("Q175.C246").Should().BeFalse();
        HasLevel("YIN").Should().BeFalse();
        HasLevel("FEMININE").Should().BeFalse();
    }

    [TestCase(9)]
    [TestCase(12)]
    [TestCase(16)]
    public void TheRowsOfATitleAreReadTopDownAtAnyBodySize(double body)
    {
        double k = body / Unit;
        // the layout analysis gave the last row second; two words of the first row came as two lines, right one first
        var title = new List<PdfLine>
        {
            Line(k, "CAPRA", 35, 220, 500),
            Line(k, "Thought", 35, 120, 332.6),
            Line(k, "FRITJOF", 35, 80, 500.4),
            Line(k, "The Influence of", 35, 56, 427.5),
            Line(k, "Cartesian-Newtonian", 35, 24, 375.8)
        };
        var metrics = new PdfBookMetrics(Layout(BodyLines(k, 5)));

        PdfLineRows.InReadingOrder(title, l => l, metrics.LinePitch).Select(l => l.Text).Should()
            .Equal("FRITJOF", "CAPRA", "The Influence of", "Cartesian-Newtonian", "Thought");
    }

    [TestCase(9)]
    [TestCase(12)]
    [TestCase(16)]
    public void ARunningHeaderMatchesInAboutTheSameSizeAtAnyBodySize(double body)
    {
        double k = body / Unit;
        // a 16-unit chapter title, then the same words as a 10-unit running header on the next two pages
        var pages = new[] { 16.0, 10, 10 }
            .Select(size => BodyLines(k, 4, 700).Prepend(Line(k, "PREFACE", size, 25, 760)).ToList()).ToList();
        var metrics = new PdfBookMetrics(Layout(pages.ToArray()));

        PdfPageZones.Clean(pages, metrics);

        pages.Select(p => p[0].Text).Should().Equal("PREFACE", "body text of the page.", "body text of the page.");
    }

    [TestCase(9)]
    [TestCase(12)]
    [TestCase(16)]
    public void ASequencePageNumberUnderATightHeadGoesAtAnyBodySize(double body)
    {
        double k = body / Unit;
        // a head and a page number 1.468 line pitches above the body: no clear gap, so only the sequence finds the number
        var pages = new[] { "11", "12", "13" }
            .Select(number => BodyLines(k, 3, 700).Append(Line(k, $"the page of {"ABC"[int.Parse(number) - 11]} ends.", Unit, 25, 700 - 42 * 1))
                .Prepend(Line(k, number, Unit, 25, 700 + 14 * 1.468))
                .Prepend(Line(k, "PREFACE", Unit, 25, 700 + 14 * 2.468)).ToList()).ToList();
        var metrics = new PdfBookMetrics(Layout(pages.ToArray()));

        PdfPageZones.Clean(pages, metrics);

        pages.Select(p => p.Count).Should().Equal(4, 4, 4);
        pages.SelectMany(p => p).Select(l => l.Text).Should().NotContain(t => t == "PREFACE" || t == "11" || t == "12" || t == "13");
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
