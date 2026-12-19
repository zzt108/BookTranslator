using BookTranslator.Core.Books;
using NUnit.Framework;

namespace BookTranslator.Specs.Units;

/// <summary>
/// Unit checks of the endnote label runs (<see cref="PdfEndnotes"/>) on hand-made lines: spec 3.3 steps 3 and 4. They
/// cover examples 3, 4, 5 of <c>Reading.PdfEndnotes</c> and 1, 2, 4, 5, 6 of <c>Reading.PdfEndnoteEnd</c> (the
/// end-to-end scenarios need the wiring of T8).
/// </summary>
[TestFixture]
public sealed class PdfEndnotesTests
{
    private const double Pitch = 14;
    private const double LabelLeft = 60;
    private const double TextLeft = 75;

    /// <summary>A line <paramref name="row"/> body pitches below the top; fractions make gaps.</summary>
    private static PdfLine Line(string text, double row, double size = 12, double left = 25, bool bold = false,
                                double width = 200)
    {
        double baseline = 760 - row * Pitch;
        var letters = text.Select(c => new PdfLetterInfo(c, size, "F", bold, false, left, baseline)).ToList();
        var word = new PdfWord(text, letters, left, left + width, baseline);
        return new PdfLine(text, [word], size, "F", bold, false, left, left + width, baseline + size * 0.7, baseline,
            baseline);
    }

    /// <summary>A note line of size 8 at the label edge (or another edge).</summary>
    private static PdfLine Note(string text, double row, double left = LabelLeft, bool bold = false) =>
        Line(text, row, 8, left, bold);

    /// <summary>A page of body text: it makes size 12 the body size and 14 the line pitch of the book.</summary>
    private static PdfLine[] BodyPage() =>
        Enumerable.Range(0, 30).Select(i => Line("Lorem ipsum dolor sit amet consectetur adipiscing elit", i)).ToArray();

    private static List<PdfEndnoteRun> Runs(params PdfLine[][] pages)
    {
        var all = new[] { BodyPage() }.Concat(pages).ToList();
        var layout = new PdfBookLayout(all.Select((lines, i) => new PdfPageLayout(i + 1, 595, 842, lines)).ToList());
        var metrics = new PdfBookMetrics(layout);
        var lists = all.Select(p => p.ToList()).ToList();
        var headings = PdfHeadings.Find(lists, metrics.BodySize, metrics.SizeJitter);
        return PdfEndnotes.FindRuns(lists, all.Select(_ => 595.0).ToList(), metrics, headings, TextRules.Spaced);
    }

    private static List<string> Texts(PdfEndnoteRun run) => run.Notes.Select(n => $"{n.Number} {n.Text}").ToList();

    // ---- T4: Reading.PdfEndnotes examples 3, 4, 5 and the run end ----

    [Test]
    public void ALabelColumnSplitFromItsTextsIsRejoinedAndTheNotesKeepTheirTexts()
    {
        // the layout analysis emitted the three bare numbers first, then the three texts (Wallace p. 194)
        var runs = Runs([Line("Body text above the notes.", 0), Line("More body text.", 1),
                         Note("1", 4), Note("2", 5), Note("3", 6),
                         Note("First note text", 4, TextLeft), Note("Second note text", 5, TextLeft),
                         Note("Third note text", 6, TextLeft)]);

        runs.Should().ContainSingle();
        Texts(runs[0]).Should().Equal("1 First note text", "2 Second note text", "3 Third note text");
    }

    [Test]
    public void LabelLinesListedBeforeTheirTextsAreReadInColumnOrder()
    {
        // a two-line note 1 and a one-line note 2, all numbers first, then all texts in a jumbled list order
        var runs = Runs([Line("Body text.", 0),
                         Note("1", 4), Note("2", 5.8),
                         Note("tail of the first note", 4.8, TextLeft), Note("second note", 5.8, TextLeft),
                         Note("first note", 4, TextLeft)]);

        Texts(runs.Should().ContainSingle().Subject).Should().Equal("1 first note tail of the first note",
            "2 second note");
    }

    [Test]
    public void ABareNumberWithNoTextOnItsBaselineIsNoLabel()
    {
        Runs([Line("Body text.", 0), Note("1", 4), Note("2", 5), Note("3", 6)]).Should().BeEmpty();

        var runs = Runs([Line("Body text.", 0), Note("1 First.", 4), Note("2 Second.", 4.8), Note("3", 7)]);
        Texts(runs.Should().ContainSingle().Subject).Should().Equal("1 First.", "2 Second.");
    }

    [Test]
    public void ABoldNumberedHeadingIsNoLabelAndEndsTheRun()
    {
        // Dream Yoga: label and text share one edge, only boldness and size tell "2 THE PRACTICE" from a note
        var runs = Runs([Line("Body text.", 0), Note("1 First note.", 4, 25),
                         Line("2 THE PRACTICE OF THE NIGHT", 5, 8, 25, bold: true)]);

        Texts(runs.Should().ContainSingle().Subject).Should().Equal("1 First note.");
    }

    [Test]
    public void ARunNeedsALabelOneToStart()
    {
        Runs([Line("Body text.", 0), Note("2 Not a start.", 4), Note("3 Not a start either.", 4.8)])
            .Should().BeEmpty();
    }

    [Test]
    public void TheNextLabelIsOneToThreeAboveTheLastOne()
    {
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("3 Three.", 4.8), Note("6 Six.", 5.6),
                         Note("7 Seven.", 6.4)]);

        runs.Should().ContainSingle().Which.Notes.Select(n => n.Number).Should().Equal(1, 3, 6, 7);
    }

    [Test]
    public void ALabelFarAboveTheLastOneIsOnlyTextOfTheNote()
    {
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("2 Two.", 4.8), Note("9 not a label", 5.6)]);

        Texts(runs.Should().ContainSingle().Subject).Should().Equal("1 One.", "2 Two. 9 not a label");
    }

    [Test]
    public void ARunEndsAtTheFirstLineThatIsNeitherALabelNorAContinuation()
    {
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("2 Two.", 4.8), Line("Body again.", 7),
                         Note("1 Next chapter one.", 10), Note("2 Next chapter two.", 10.8)]);

        runs.Should().HaveCount(2);
        Texts(runs[0]).Should().Equal("1 One.", "2 Two.");
        Texts(runs[1]).Should().Equal("1 Next chapter one.", "2 Next chapter two.");
    }

    [Test]
    public void ARunContinuesOnTheNextPageWithTheNextLabel()
    {
        var runs = Runs(
            [Line("Body text.", 0), Note("1 One.", 4), Note("2 Two.", 4.8), Note("3 Three.", 5.6)],
            [Note("4 Four.", 0), Note("5 Five.", 0.8)]);

        runs.Should().ContainSingle().Which.Notes.Select(n => n.Number).Should().Equal(1, 2, 3, 4, 5);
    }

    [Test]
    public void ARunEndsOnAPageThatStartsWithBodyText()
    {
        var runs = Runs(
            [Line("Body text.", 0), Note("1 One.", 4), Note("2 Two.", 4.8)],
            [Line("A body paragraph.", 0), Note("3 Three.", 4)]);

        runs.Should().ContainSingle().Which.Notes.Select(n => n.Number).Should().Equal(1, 2);
    }

    [Test]
    public void TheLabelEdgeIsMeasuredPerPage()
    {
        var runs = Runs(
            [Line("Body text.", 0), Note("1 One.", 4), Note("2 Two.", 4.8), Note("3 Three.", 5.6)],
            [Note("4 Four.", 0, 80), Note("5 Five.", 0.8, 80), Note("6 Six.", 1.6, 80)]);

        runs.Should().ContainSingle().Which.Notes.Select(n => n.Number).Should().Equal(1, 2, 3, 4, 5, 6);
    }

    [Test]
    public void ANumberedLineAwayFromTheLabelEdgeIsNoLabel()
    {
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("2 Two.", 4.8), Note("3 Three.", 5.6),
                         Note("4 indented, so no label", 6.4, TextLeft)]);

        Texts(runs.Should().ContainSingle().Subject).Last().Should().Be("3 Three. 4 indented, so no label");
    }

    // ---- T5: note extent, Reading.PdfEndnoteEnd examples 1, 2, 4, 5, 6 ----

    [Test]
    public void ABodySizeBoldSubHeadingAfterTheLastNoteIsNotPartOfIt()
    {
        var heading = Line("Notes to chapter two", 6.4, 12, TextLeft, bold: true);
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4, TextLeft), Note("2 Two.", 4.8, TextLeft), heading]);

        var run = runs.Should().ContainSingle().Subject;
        Texts(run).Should().Equal("1 One.", "2 Two.");
        run.Contains(1, 3).Should().BeFalse("line 3 of the page is the heading");
        run.Notes.SelectMany(n => n.Lines).Should().HaveCount(2);
    }

    [Test]
    public void AContinuationLineStartingWithANumberAtTheContinuationEdgeIsPartOfTheNote()
    {
        // labels at 60, texts at 75: "420. this passage" is at the text edge, and 420 is no next label
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("continued here", 4.8, TextLeft),
                         Note("420. this passage", 5.6, TextLeft), Note("2 Two.", 6.4)]);

        Texts(runs.Should().ContainSingle().Subject).Should().Equal("1 One. continued here 420. this passage", "2 Two.");
    }

    [Test]
    public void AStrayOneGlyphLineInsideANoteJoinsItWithoutAddingText()
    {
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("goes on", 4.8, TextLeft),
                         Note(".", 5.6, LabelLeft), Note("and ends.", 6.4, TextLeft)]);

        var run = runs.Should().ContainSingle().Subject;
        Texts(run).Should().Equal("1 One. goes on and ends.");
        run.Notes[0].Lines.Should().HaveCount(4);
    }

    [Test]
    public void ALineOnTheBaselineOfTheNoteLineToItsRightIsPartOfThatLine()
    {
        // manual check F1 (Wallace p. 196): an accent glyph split "37 Satipatthana.. Sutta." into two layout lines
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("goes on", 4.8, TextLeft), Note("2 Two", 5.6),
                         Note("Sutta.", 5.6, 130), Note("3 Three.", 6.4)]);

        var run = runs.Should().ContainSingle().Subject;
        Texts(run).Should().Equal("1 One. goes on", "2 Two Sutta.", "3 Three.");
    }

    [Test]
    public void AnIndentedParagraphInsideANoteContinuesIt()
    {
        // manual check F2 (Dream Yoga): labels and text on one edge, a new paragraph of the note starts 15 pt in
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("goes on", 4.8, LabelLeft),
                         Note("A new paragraph", 5.6, TextLeft), Note("and ends.", 6.4, LabelLeft), Note("2 Two.", 7.2)]);

        var run = runs.Should().ContainSingle().Subject;
        Texts(run).Should().Equal("1 One. goes on A new paragraph and ends.", "2 Two.");
    }

    [Test]
    public void AnIndentedLineAfterAClearGapOrAWideIndentEndsTheNote()
    {
        var gap = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("goes on", 4.8, LabelLeft),
                        Note("after a gap", 7, TextLeft)]);
        Texts(gap.Should().ContainSingle().Subject).Should().Equal("1 One. goes on");

        var wide = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("goes on", 4.8, LabelLeft),
                         Note("far in", 5.6, LabelLeft + 60)]);
        Texts(wide.Should().ContainSingle().Subject).Should().Equal("1 One. goes on");
    }

    [Test]
    public void ANoteIsCutAtAClearGapAndByASizeFarFromTheLabelSize()
    {
        var jitterOk = Runs([Line("Body text.", 0), Note("1 One.", 4), Line("same size, little jitter", 4.8, 8.3, LabelLeft)]);
        Texts(jitterOk.Should().ContainSingle().Subject).Should().Equal("1 One. same size, little jitter");

        var gap = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("after a gap", 6.5)]);
        Texts(gap.Should().ContainSingle().Subject).Should().Equal("1 One.");

        var size = Runs([Line("Body text.", 0), Note("1 One.", 4), Line("body size line", 4.8, 12, LabelLeft)]);
        Texts(size.Should().ContainSingle().Subject).Should().Equal("1 One.");
    }

    [Test]
    public void ACentredLineEndsTheNote()
    {
        var centred = Line("* * *", 5.6, 8, 247.5, width: 100);
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4, TextLeft), Note("goes on.", 4.8, TextLeft), centred]);

        Texts(runs.Should().ContainSingle().Subject).Should().Equal("1 One. goes on.");
    }

    [Test]
    public void AFullWidthIndentedLineIsNoCentredLine()
    {
        // manual check F2: a first-line indent of 15 pt on a full-width line leaves equal margins on both sides
        var full = Line("a full width paragraph start", 5.6, 8, 75, width: 445);
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("goes on", 4.8, LabelLeft), full,
                         Note("2 Two.", 6.4)]);

        Texts(runs.Should().ContainSingle().Subject).Should().Equal(
            "1 One. goes on a full width paragraph start", "2 Two.");
    }

    [Test]
    public void ABoldBodySizeLineWithANumberAfterAGapEndsTheRunAndIsNoLabel()
    {
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("2 Two.", 4.8),
                         Line("3 NEXT CHAPTER", 7, 12, LabelLeft, bold: true)]);

        runs.Should().ContainSingle().Which.Notes.Select(n => n.Number).Should().Equal(1, 2);
    }

    [Test]
    public void ANoteBeforeALabelGapIsNotLinkableWithoutAClearVerticalGap()
    {
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("2 Two and the text of lost 3.", 4.8),
                         Note("4 Four.", 5.6)]);

        var notes = runs.Should().ContainSingle().Subject.Notes;
        notes.Select(n => n.Number).Should().Equal(1, 2, 4);
        notes.Select(n => n.Linkable).Should().Equal(true, false, true);
    }

    [Test]
    public void ANoteBeforeALabelGapIsLinkableAfterAClearVerticalGap()
    {
        var runs = Runs([Line("Body text.", 0), Note("1 One.", 4), Note("2 Two.", 4.8), Note("4 Four.", 7)]);

        runs.Should().ContainSingle().Which.Notes.Select(n => n.Linkable).Should().Equal(true, true, true);
    }
}
