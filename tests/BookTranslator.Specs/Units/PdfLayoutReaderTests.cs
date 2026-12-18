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
}
