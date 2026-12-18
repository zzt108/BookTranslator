using BookTranslator.Core.Books;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace BookTranslator.Specs.Units;

/// <summary>Unit checks of the PDF line model reading that need no PDF file (spec 3.2, "Fallback").</summary>
[TestFixture]
public sealed class PdfLayoutReaderTests
{
    private static PdfPageLayout Plain(int number, params string[] lines) =>
        new(number, 0, 0, lines.Select(PdfLine.Plain).ToList());

    [Test]
    public void APageWhoseAnalysisThrowsIsReadAsPlainText()
    {
        var page = PdfLayoutReader.ReadPage(3, () => throw new InvalidOperationException("boom"),
            () => Plain(3, "Plain one.", "Plain two."), NullLogger.Instance);

        page.Number.Should().Be(3);
        page.Lines.Select(l => l.Text).Should().Equal("Plain one.", "Plain two.");
        page.Lines.Should().OnlyContain(l => !l.HasGeometry);
    }

    [Test]
    public void APageWithoutAnalysedLinesIsReadAsPlainText()
    {
        var page = PdfLayoutReader.ReadPage(1, () => Plain(1), () => Plain(1, "Only plain."), NullLogger.Instance);

        page.Lines.Select(l => l.Text).Should().Equal("Only plain.");
    }

    [Test]
    public void AnAnalysedPageIsKept()
    {
        var analysed = Plain(2, "Analysed.");

        PdfLayoutReader.ReadPage(2, () => analysed, () => throw new InvalidOperationException("not needed"),
            NullLogger.Instance).Should().BeSameAs(analysed);
    }

    private static PdfWord Word(string text, double left, double baseline, double size)
    {
        var letters = text.Select((c, k) => new PdfLetterInfo(c, size, "F", false, false, left + k * size / 2, baseline))
            .ToList();
        return new PdfWord(text, letters, left, left + text.Length * size / 2, baseline);
    }

    [Test]
    public void WordsOnTwoBaselinesSplitIntoTwoRowsTopFirst()
    {
        var words = new[] { Word("low1", 0, 90, 12), Word("top1", 10, 100, 12), Word("low2", 50, 90, 12),
            Word("top2", 60, 100, 12) };

        var rows = PdfLayoutReader.SplitRows(words);

        rows.Select(r => r.ToArray()).Should().BeEquivalentTo(new[] { new[] { 1, 3 }, new[] { 0, 2 } },
            o => o.WithStrictOrdering());
    }

    [Test]
    public void ARaisedMarkBetweenTwoRowsJoinsTheNearerBaseline()
    {
        var words = new[] { Word("top", 0, 100, 12), Word("1", 30, 98, 6), Word("low", 0, 90, 12) };

        var rows = PdfLayoutReader.SplitRows(words);

        rows.Select(r => r.ToArray()).Should().BeEquivalentTo(new[] { new[] { 0, 1 }, new[] { 2 } },
            o => o.WithStrictOrdering());
    }

    [Test]
    public void WordsOnOneBaselineAreNotSplit()
    {
        var words = new[] { Word("one", 0, 100, 12), Word("two", 30, 99, 12), Word("1", 60, 104, 6) };

        PdfLayoutReader.SplitRows(words).Select(r => r.ToArray()).Should().BeEquivalentTo(new[] { new[] { 0, 1, 2 } });
    }
}
