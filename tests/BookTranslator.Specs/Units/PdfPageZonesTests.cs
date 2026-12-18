using BookTranslator.Core.Books;
using NUnit.Framework;

namespace BookTranslator.Specs.Units;

/// <summary>Unit checks of <see cref="PdfPageZones"/> on a hand-made layout (spec 3.4 steps 1–2).</summary>
[TestFixture]
public sealed class PdfPageZonesTests
{
    private const double Pitch = 14;

    /// <summary>A 12 pt line; <paramref name="row"/> counts body pitches down from the top, fractions make gaps.</summary>
    private static PdfLine Line(string text, double row, double size = 12)
    {
        double baseline = 760 - row * Pitch;
        var letters = text.Select(c => new PdfLetterInfo(c, size, "F", false, false, 25, baseline)).ToList();
        var word = new PdfWord(text, letters, 25, 300, baseline);
        return new PdfLine(text, [word], size, "F", false, false, 25, 300, baseline + size * 0.7, baseline, baseline);
    }

    private static List<string> Clean(params PdfLine[][] pages)
    {
        var layout = new PdfBookLayout(pages.Select((lines, i) => new PdfPageLayout(i + 1, 595, 842, lines)).ToList());
        var lists = pages.Select(p => p.ToList()).ToList();
        PdfPageZones.Clean(lists, new PdfBookMetrics(layout));
        return lists.Select(p => string.Join(" | ", p.Select(l => l.Text))).ToList();
    }

    [Test]
    public void TwoHeaderLinesAboveAGapAreBothDropped()
    {
        PdfLine[] Page(string body) =>
            [Line("CRISIS", 0, 10), Line("Part One", 1, 10), Line("Body", 3), Line("more text", 4), Line(body, 5)];

        Clean(Page("First page."), Page("Second page."))
            .Should().Equal("Body | more text | First page.", "Body | more text | Second page.");
    }

    [Test]
    public void MoreThanTwoLinesAboveTheFirstGapAreNoZone()
    {
        // three lines above the gap: only the first line is the top zone
        PdfLine[] Page(string body) =>
            [Line("CRISIS", 0), Line("Part One", 1), Line("Repeated", 2), Line(body, 4), Line("end.", 5)];

        Clean(Page("First page."), Page("Second page."))
            .Should().Equal("Part One | Repeated | First page.", "Part One | Repeated | Second page.");
    }

    [Test]
    public void PositionDecidesNotTheExtractedOrder()
    {
        // the page number is extracted first but stands at the bottom, below a gap
        Clean([Line("58", 6), Line("Text on the page", 0), Line("ends here.", 1), Line("and here.", 2)])
            .Should().Equal("Text on the page | ends here. | and here.");
    }
}
