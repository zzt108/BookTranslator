using BookTranslator.Core.Books;
using NUnit.Framework;

namespace BookTranslator.Specs.Units;

/// <summary>Unit checks of the heading levels of <see cref="PdfHeadings"/> (spec 3.5) on hand-made lines.</summary>
[TestFixture]
public sealed class PdfHeadingsTests
{
    private const double Body = 10;

    private static PdfLine Line(string text, double size)
    {
        var letters = text.Select(c => new PdfLetterInfo(c, size, "F", false, false, 25, 700)).ToList();
        return new PdfLine(text, [new PdfWord(text, letters, 25, 300, 700)], size, "F", false, false, 25, 300, 710, 700,
            700);
    }

    /// <summary>The levels of the given sizes, one page per entry (a size list is the heading sizes of that page).</summary>
    private static PdfHeadings Find(params double[][] sizesPerPage) => FindWithJitter(0, sizesPerPage);

    private static PdfHeadings FindWithJitter(double sizeJitter, params double[][] sizesPerPage) =>
        PdfHeadings.Find(sizesPerPage.Select(sizes => sizes.Select(s => Line("H", s)).Append(Line("body", Body)).ToList())
            .ToList(), Body, sizeJitter);

    private static int Level(PdfHeadings headings, double size) => headings.LevelOf(Line("H", size));

    [Test]
    public void TheLargestSizeOnTwoPagesIsLevelOneThenLevelTwo()
    {
        var headings = Find([20], [20, 14], [14], [14]);   // H3

        Level(headings, 20).Should().Be(1);
        Level(headings, 14).Should().Be(2);
    }

    [Test]
    public void SizesWithinATenthOfTheBodySizeAreOneLevel()
    {
        var headings = Find([17], [18]);   // H4: 1 pt apart at a 10 pt body

        Level(headings, 17).Should().Be(1);
        Level(headings, 18).Should().Be(1);
    }

    [Test]
    public void SizesFurtherApartThanATenthOfTheBodySizeAreTwoLevelsWithoutJitter()
    {
        var headings = Find([17], [18.5]);

        Level(headings, 18.5).Should().Be(1);
        Level(headings, 17).Should().Be(2);
    }

    [Test]
    public void TheBooksSizeJitterWidensTheCluster()
    {
        var headings = FindWithJitter(1.5, [17], [18.5]);   // an OCR book whose body letters wobble by 1.5 pt

        Level(headings, 17).Should().Be(1);
        Level(headings, 18.5).Should().Be(1);
    }

    [Test]
    public void ASizeOnOnePageOnlyIsTheLowestLevel()
    {
        var headings = Find([59, 18], [18], [18], [18], [18]);   // H6

        Level(headings, 18).Should().Be(1);
        Level(headings, 59).Should().Be(2);
    }

    [Test]
    public void WithoutAnySizeOnTwoPagesTheSizesAreLevelsFromTheLargestDown()
    {
        var headings = Find([20], [14]);

        Level(headings, 20).Should().Be(1);
        Level(headings, 14).Should().Be(2);
    }

    [Test]
    public void ASizeOnTwoPagesIsAboveASizeOnOnePage()
    {
        var headings = Find([18], [14], [14]);   // H8

        Level(headings, 14).Should().Be(1);
        Level(headings, 18).Should().Be(2);
    }

    [Test]
    public void ABodySizeHeadingIsBelowTheLowestSizeLevel()
    {
        Find([20], [20], [14], [14]).BodyHeadingLevel.Should().Be(3);
        Find().BodyHeadingLevel.Should().Be(0);
    }

    [Test]
    public void ALineWithoutGeometryHasNoLevel()
    {
        Level(Find([20], [20]), 0).Should().Be(0);
        Find([20], [20]).LevelOf(PdfLine.Plain("Heading")).Should().Be(0);
    }
}
