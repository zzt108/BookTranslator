using BookTranslator.Core.Books;
using NUnit.Framework;

namespace BookTranslator.Specs.Units;

/// <summary>Unit checks of <see cref="PdfFootnotes"/> on a hand-made layout (spec 3.4 step 3, 3.6).</summary>
[TestFixture]
public sealed class PdfFootnotesTests
{
    private const double Pitch = 14;

    /// <summary>A line <paramref name="row"/> body pitches below the top; fractions make gaps.</summary>
    private static PdfLine Line(string text, double row, double size = 12, double left = 25)
    {
        double baseline = 760 - row * Pitch;
        var letters = text.Select(c => new PdfLetterInfo(c, size, "F", false, false, left, baseline)).ToList();
        var word = new PdfWord(text, letters, left, left + 200, baseline);
        return new PdfLine(text, [word], size, "F", false, false, left, left + 200, baseline + size * 0.7, baseline,
            baseline);
    }

    private static PdfLine Body(string text, double row) => Line(text, row);

    private static PdfLine Note(string text, double row) => Line(text, row, 8);

    private static (List<string> Notes, List<string> Bodies) Split(params PdfLine[][] pages)
    {
        var layout = new PdfBookLayout(pages.Select((lines, i) => new PdfPageLayout(i + 1, 595, 842, lines)).ToList());
        var lists = pages.Select(p => p.ToList()).ToList();
        var notes = PdfFootnotes.SplitNotes(lists, Enumerable.Range(1, pages.Length).ToList(),
            new PdfBookMetrics(layout), TextRules.Spaced);
        return (notes.Select(n => $"{n.Key} {n.Text}").ToList(),
                lists.Select(p => string.Join(" | ", p.Select(l => l.Text))).ToList());
    }

    [Test]
    public void TheLinesOfANoteAreJoined()
    {
        var (notes, bodies) = Split([Body("The prophet saw it", 0), Body("in a vision.", 1),
                                     Note("1. Sach. 4,", 3), Note("10.", 3.7)]);

        notes.Should().Equal("p1:1:1 Sach. 4, 10.");
        bodies.Should().Equal("The prophet saw it | in a vision.");
    }

    [Test]
    public void EachLabelLineStartsANoteCountedPerLabel()
    {
        var (notes, _) = Split([Body("The body text of the page", 0), Body("is longer than its notes.", 1),
                                Note("1. First.", 3), Note("* Star.", 3.7), Note("1. Second.", 4.4)]);

        notes.Should().Equal("p1:1:1 First.", "p1:*:1 Star.", "p1:1:2 Second.");
    }

    [Test]
    public void AnUnlabelledBlockContinuesAHyphenatedNote()
    {
        var (notes, bodies) = Split(
            [Body("The body text of page one", 0), Body("ends here.", 1), Note("* The trans-", 3)],
            [Body("The body text of page two", 0), Body("ends there.", 1), Note("lation of it.", 3)]);

        notes.Should().Equal("p1:*:1 The translation of it.");
        bodies.Should().Equal("The body text of page one | ends here.", "The body text of page two | ends there.");
    }

    [Test]
    public void AnUnlabelledBlockAfterACompleteNoteStaysText()
    {
        var (notes, bodies) = Split(
            [Body("Text", 0), Body("more.", 1), Note("1. Complete.", 3)],
            [Body("Page two", 0), Body("text.", 1), Note("Fig. 3", 3)]);

        notes.Should().Equal("p1:1:1 Complete.");
        bodies.Should().Equal("Text | more.", "Page two | text. | Fig. 3");
    }

    [Test]
    public void ABlockWithABodySizeLineIsNoFootnote()
    {
        var (notes, bodies) = Split([Body("Text", 0), Body("more", 1), Body("again.", 2), Note("1. Small.", 4),
                                     Body("Big.", 4.7)]);

        notes.Should().BeEmpty();
        bodies.Should().Equal("Text | more | again. | 1. Small. | Big.");
    }

    [Test]
    public void ARaisedMarkLineIsAttachedToTheLineItOverlaps()
    {
        var mark = Line("1", 0.6, 6, left: 80) with { Top = 760 - 0.6 * Pitch + 6, Bottom = 760 - 0.6 * Pitch };
        var lines = new List<PdfLine> { mark, Body("Jung wrote that", 1), Body("it was late.", 2) };
        var layout = new PdfBookLayout([new PdfPageLayout(1, 595, 842, lines)]);

        var detached = PdfFootnotes.DetachMarks(lines, new PdfBookMetrics(layout));

        detached.Select(l => l.Text).Should().Equal("Jung wrote that", "it was late.");
        detached[0].Marks.Should().Equal(new PdfMark("1", 80));
    }

    [Test]
    public void ARaisedLabelAtTheStartOfALineIsNoMark()
    {
        var label = Line("1", 0.6, 6, left: 20) with { Top = 760 - 0.6 * Pitch + 6, Bottom = 760 - 0.6 * Pitch };
        var lines = new List<PdfLine> { label, Body("Jung wrote that", 1) };
        var layout = new PdfBookLayout([new PdfPageLayout(1, 595, 842, lines)]);

        PdfFootnotes.DetachMarks(lines, new PdfBookMetrics(layout)).Select(l => l.Text).Should().Equal("1", "Jung wrote that");
    }
}
