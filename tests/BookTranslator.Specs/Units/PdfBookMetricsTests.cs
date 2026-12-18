using BookTranslator.Core.Books;
using NUnit.Framework;

namespace BookTranslator.Specs.Units;

/// <summary>Unit checks of <see cref="PdfBookMetrics"/> on a hand-made layout (spec 3.3).</summary>
[TestFixture]
public sealed class PdfBookMetricsTests
{
    private static PdfLine Line(string text, double size, double left, double baseline)
    {
        var letters = text.Select(c => new PdfLetterInfo(c, size, "F", false, false, left, baseline)).ToList();
        var word = new PdfWord(text, letters, left, left + 50, baseline);
        return new PdfLine(text, [word], size, "F", false, false, left, left + 50, baseline + size, baseline - 2, baseline);
    }

    private static PdfBookLayout Layout(params PdfPageLayout[] pages) => new(pages);

    private static PdfPageLayout Page(int number, params PdfLine[] lines) => new(number, 595, 842, lines);

    [Test]
    public void JitteredSizesFormOneBodyBin()
    {
        // 10, 10.5, 11, 11 pt letters: the 11 pt bin (10.75..11.25 rounds to 11) holds the most
        var layout = Layout(Page(1,
            Line("aaaa", 10.2, 25, 700), Line("bbbb", 10.9, 25, 686), Line("cccc", 11.1, 25, 672),
            Line("dddd", 11.0, 25, 658), Line("eeee", 10.4, 25, 644)));

        new PdfBookMetrics(layout).BodySize.Should().Be(11);
    }

    [Test]
    public void TheSizeJitterIsHalfTheSpreadOfTheCentralBodyLetterSizes()
    {
        // letters of 10.2 to 11.1 pt around an 11 pt body: the central 80 % span 10.2..11.1
        var layout = Layout(Page(1,
            Line("aaaa", 10.2, 25, 700), Line("bbbb", 10.9, 25, 686), Line("cccc", 11.1, 25, 672),
            Line("dddd", 11.0, 25, 658), Line("eeee", 10.4, 25, 644), Line("HEAD", 20, 25, 620)));

        new PdfBookMetrics(layout).SizeJitter.Should().BeApproximately(0.45, 1e-9);
    }

    [Test]
    public void APdfWithOneBodySizeHasNoSizeJitter()
    {
        var layout = Layout(Page(1, Line("aaaa", 12, 25, 700), Line("bbbb", 12, 25, 686), Line("HEAD", 20, 25, 660)));

        new PdfBookMetrics(layout).SizeJitter.Should().Be(0);
    }

    [Test]
    public void LinePitchIsTheMedianBaselineDistance()
    {
        var layout = Layout(Page(1, Line("aaaa", 12, 25, 700), Line("bbbb", 12, 25, 686), Line("cccc", 12, 25, 672),
            Line("dddd", 12, 25, 640)));

        new PdfBookMetrics(layout).LinePitch.Should().Be(14);
    }

    [Test]
    public void ASteadyPageHasALeftEdge()
    {
        var layout = Layout(Page(1, Line("aaaa", 12, 25, 700), Line("bbbb", 12, 26, 686), Line("cccc", 12, 25.5, 672),
            Line("dddd", 12, 25, 658), Line("eeee", 12, 60, 644)));

        new PdfBookMetrics(layout).SteadyLeft(1).Should().BeApproximately(25, 1);
    }

    [Test]
    public void ARaggedPageHasNoLeftEdge()
    {
        var layout = Layout(Page(1, Line("aaaa", 12, 25, 700), Line("bbbb", 12, 31, 686), Line("cccc", 12, 40, 672),
            Line("dddd", 12, 28, 658), Line("eeee", 12, 47, 644)));

        new PdfBookMetrics(layout).SteadyLeft(1).Should().BeNull();
    }

    [Test]
    public void LinesWithoutGeometryAreIgnored()
    {
        var layout = Layout(Page(1, PdfLine.Plain("plain")));
        var metrics = new PdfBookMetrics(layout);

        metrics.BodySize.Should().Be(0);
        metrics.LinePitch.Should().Be(0);
        metrics.SteadyLeft(1).Should().BeNull();
    }
}
