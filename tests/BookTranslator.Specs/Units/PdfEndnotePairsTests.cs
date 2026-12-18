using BookTranslator.Core.Books;
using NUnit.Framework;

namespace BookTranslator.Specs.Units;

/// <summary>
/// Unit checks of the endnote pre-scan (<see cref="PdfFootnoteMarks.PreScan"/>, spec 3.5) on hand-made lines. They cover
/// example 5 of <c>Reading.PdfEndnoteGroups</c> (the end-to-end scenarios need the wiring of T8).
/// </summary>
[TestFixture]
public sealed class PdfEndnotePairsTests
{
    private const double Pitch = 14;

    /// <summary>
    /// A body line <paramref name="row"/> pitches below the top; <c>^</c> before a digit makes it a small raised mark,
    /// <c>^12</c> stands for the two-digit mark 12.
    /// </summary>
    private static PdfLine Body(string text, double row)
    {
        double baseline = 760 - row * Pitch;
        var words = new List<PdfWord>();
        double left = 25;
        foreach (var part in text.Split(' '))
        {
            var letters = new List<PdfLetterInfo>();
            var plain = new System.Text.StringBuilder();
            bool raised = false;
            foreach (char c in part)
            {
                if (c == '^')
                {
                    raised = true;
                    continue;
                }
                raised &= char.IsAsciiDigit(c);
                letters.Add(new PdfLetterInfo(c, raised ? 6 : 12, "F", false, false, left, raised ? baseline + 5 : baseline));
                plain.Append(c);
            }
            words.Add(new PdfWord(plain.ToString(), letters, left, left + 6 * plain.Length, baseline));
            left += 6 * plain.Length + 4;
        }
        var visible = string.Join(' ', words.Select(w => w.Text));
        return new PdfLine(visible, words, 12, "F", false, false, 25, left, baseline + 8.4, baseline, baseline);
    }

    /// <summary>A note line of size 8 at x = 60 (its label digits are small, so they would count as marks).</summary>
    private static PdfLine Note(string text, double row)
    {
        double baseline = 760 - row * Pitch;
        var letters = text.Select(c => new PdfLetterInfo(c, 8, "F", false, false, 60, baseline)).ToList();
        var word = new PdfWord(text, letters, 60, 260, baseline);
        return new PdfLine(text, [word], 8, "F", false, false, 60, 260, baseline + 5.6, baseline, baseline);
    }

    /// <summary>A page of body text: it makes size 12 the body size and 14 the line pitch of the book.</summary>
    private static PdfLine[] BodyPage() =>
        Enumerable.Range(0, 30).Select(i => Body("Lorem ipsum dolor sit amet consectetur adipiscing elit", i)).ToArray();

    private sealed record Book(List<List<PdfLine>> Pages, List<PdfEndnoteRun> Runs, List<PdfEndnoteGroup> Groups);

    /// <summary>The book of a body page and <paramref name="pages"/> (page index 1 on), its runs and its groups.</summary>
    private static Book Read(IReadOnlyList<IReadOnlyList<PdfNote>> pageNotes, params PdfLine[][] pages)
    {
        var all = new[] { BodyPage() }.Concat(pages).ToList();
        var layout = new PdfBookLayout(all.Select((lines, i) => new PdfPageLayout(i + 1, 595, 842, lines)).ToList());
        var metrics = new PdfBookMetrics(layout);
        var lists = all.Select(p => p.ToList()).ToList();
        var headings = PdfHeadings.Find(lists, metrics.BodySize, metrics.SizeJitter);
        var runs = PdfEndnotes.FindRuns(lists, all.Select(_ => 595.0).ToList(), metrics, headings, TextRules.Spaced);
        return new Book(lists, runs, PdfFootnoteMarks.PreScan(lists, pageNotes, metrics, runs));
    }

    private static Book Read(params PdfLine[][] pages) => Read([], pages);

    private static List<string> Numbers(Book book) =>
        book.Groups.Select(g => string.Join(" ", g.Marks.Select(m => m.Number))).ToList();

    // ---- T6: groups and the pre-scan ----

    [Test]
    public void AFlipInTheMarkOrderDoesNotSplitAGroup()
    {
        // Reading.PdfEndnoteGroups example 5: marks 1 2 3 5 4 6 stay one group
        var book = Read([Body("one^1 two^2 three^3", 0), Body("five^5 four^4 six^6", 1)]);

        Numbers(book).Should().Equal("1 2 3 5 4 6");
    }

    [Test]
    public void AGroupStartsAtASmallNumberAfterALargeOne()
    {
        var book = Read([Body("a^1 b^2 c^3", 0), Body("d^14 e^16 f^15 g^3", 1), Body("h^1 i^2", 2), Body("j^2 k^3", 3)]);

        Numbers(book).Should().Equal("1 2 3 14 16 15 3", "1 2 2 3");
    }

    [Test]
    public void AOneRightAfterAOneStartsAGroup()
    {
        var book = Read([Body("a^1 b^1", 0), Body("c^1 d^2 e^3", 1)]);

        Numbers(book).Should().Equal("1", "1", "1 2 3");
    }

    [Test]
    public void ADuplicateNumberInAGroupIsMarked()
    {
        var book = Read([Body("a^1 b^2 c^2 d^3", 0)]);

        book.Groups.Should().ContainSingle().Which.Marks.Select(m => m.Duplicate)
            .Should().Equal(false, false, true, false);
    }

    [Test]
    public void TheMarksAreReadInReadingOrder()
    {
        // the layout analysis emitted the lines bottom-up
        var book = Read([Body("c^3 here", 2), Body("b^2 here", 1), Body("a^1 here", 0)]);

        Numbers(book).Should().Equal("1 2 3");
        book.Groups[0].Marks.Select(m => (m.Line, m.Row)).Should().Equal((2, 0), (1, 1), (0, 2));
    }

    [Test]
    public void TheMarksOfPageNotesAreLeftOut()
    {
        IReadOnlyList<PdfNote>[] notes = [[], [new PdfNote(2, "1", 1, "A page note.")]];
        var book = Read(notes, [Body("a^1 b^7 c^8", 0)]);

        Numbers(book).Should().Equal("7 8");
    }

    [Test]
    public void TheLinesInsideACandidateRunAreLeftOut()
    {
        // the small labels of the notes (and a nested mark in a note) would restart the group
        var nested = Note("2 Two, see 1 above.", 4.8);
        var book = Read([Body("a^1 b^2 c^3", 0), Note("1 One.", 4), nested, Note("3 Three.", 5.6)]);

        book.Runs.Should().ContainSingle();
        Numbers(book).Should().Equal("1 2 3");
    }

    [Test]
    public void OnlyDigitMarksAreCounted()
    {
        var book = Read([Body("a word* and† more^1", 0)]);

        Numbers(book).Should().Equal("1");
    }

    // ---- T7: pairing ----

    /// <summary>Body lines with raised marks <paramref name="from"/>…<paramref name="to"/>, three to a line.</summary>
    private static IEnumerable<PdfLine> Marks(int from, int to, double row = 0) =>
        Enumerable.Range(from, to - from + 1).Chunk(3)
            .Select((c, i) => Body(string.Join(" ", c.Select(n => $"w^{n}")), row + i));

    /// <summary>Note lines <paramref name="from"/>…<paramref name="to"/>, one pitch apart from <paramref name="row"/>.</summary>
    private static IEnumerable<PdfLine> Run(int from, int to, double row) =>
        Enumerable.Range(from, to - from + 1).Select(n => Note($"{n} Note {n}.", row + (n - from) * 0.8));

    /// <summary>The accepted pairs as <c>group&gt;run: linked numbers</c>.</summary>
    private static List<string> Accepted(Book book) =>
        PdfEndnotePairs.Pair(book.Groups, book.Runs).Where(p => p.Accepted)
            .Select(p => $"g{book.Groups.IndexOf(p.Group)}>r{book.Runs.IndexOf(p.Run)}: "
                         + string.Join(" ", p.Links().Select(l => l.Mark.Number == l.Note.Number ? $"{l.Note.Number}" : "?")))
            .ToList();

    [Test]
    public void EachMarkLinksToItsOwnChaptersNote()
    {
        // Reading.PdfEndnoteGroups example 1: chapters of 2 and 3 notes (a fall to 1 restarts the group), next to a
        // 5-note chapter (D2)
        var book = Read(
            [.. Marks(1, 5)], [.. Marks(1, 2)], [.. Marks(1, 3)],
            [Body("Notes", 0), .. Run(1, 5, 2), Body("Chapter two", 7), .. Run(1, 2, 8),
             Body("Chapter three", 11), .. Run(1, 3, 12)]);

        book.Runs.Should().HaveCount(3);
        Accepted(book).Should().Equal("g0>r0: 1 2 3 4 5", "g1>r1: 1 2", "g2>r2: 1 2 3");
    }

    [Test]
    public void TwoGroupsOfTheSameSizeEachPairWithTheirNearestRun()
    {
        // Reading.PdfEndnoteGroups example 2
        var book = Read([.. Marks(1, 6)], [.. Run(1, 6, 0)], [.. Marks(1, 6)], [.. Run(1, 6, 0)]);

        Accepted(book).Should().Equal("g0>r0: 1 2 3 4 5 6", "g1>r1: 1 2 3 4 5 6");
    }

    [Test]
    public void ARunOnTheSamePageAfterTheLastMarkPairs()
    {
        var book = Read([.. Marks(1, 6), .. Run(1, 6, 4)]);

        Accepted(book).Should().Equal("g0>r0: 1 2 3 4 5 6");
    }

    [Test]
    public void ARunBeforeTheLastMarkOfTheGroupIsNotTaken()
    {
        // a numbered list 1-6 in the middle of the chapter, the real notes later
        var book = Read([.. Marks(1, 3)], [.. Run(1, 6, 0)], [.. Marks(4, 6)], [.. Run(1, 6, 0)]);

        Accepted(book).Should().Equal("g0>r1: 1 2 3 4 5 6");
    }

    [Test]
    public void ARunThatDoesNotFitIsSkippedAndTheGroupTakesTheNextOne()
    {
        var book = Read([.. Marks(1, 6)], [.. Run(1, 3, 0)], [Body("Chapter", 0), .. Run(1, 6, 2)]);

        Accepted(book).Should().Equal("g0>r1: 1 2 3 4 5 6");
    }

    [Test]
    public void ARunNotFittingAGroupIsNotUsedUpForTheNextGroup()
    {
        var book = Read([.. Marks(1, 10)], [.. Marks(1, 6)], [.. Run(1, 6, 0)]);

        var pairs = PdfEndnotePairs.Pair(book.Groups, book.Runs);

        pairs.Select(p => (book.Groups.IndexOf(p.Group), p.MarkFit, p.NoteFit, p.Accepted))
            .Should().Equal((0, 0.6, 1.0, false), (1, 1.0, 1.0, true));
    }

    [Test]
    public void ALostLabelLeavesItsMarkPrintedAndTheOthersLink()
    {
        // Reading.PdfEndnoteGroups example 3: label 4 lost; a clear gap after note 3 makes note 3 trusted (D4)
        var book = Read([.. Marks(1, 6)],
            [Note("1 One.", 0), Note("2 Two.", 0.8), Note("3 Three.", 1.6), Note("5 Five.", 3.6), Note("6 Six.", 4.4)]);

        Accepted(book).Should().Equal("g0>r0: 1 2 3 5 6");
    }

    [Test]
    public void AFitUnderEightyPercentLeavesEverythingAsText()
    {
        // Reading.PdfEndnoteGroups example 4: 3 of 5 marks have a note; 5 of 8 notes have a mark
        var fewNotes = Read([.. Marks(1, 5)], [.. Run(1, 3, 0)]);
        var fewMarks = Read([.. Marks(1, 5)], [.. Run(1, 8, 0)]);

        var pairs = PdfEndnotePairs.Pair(fewNotes.Groups, fewNotes.Runs)
            .Concat(PdfEndnotePairs.Pair(fewMarks.Groups, fewMarks.Runs)).ToList();

        pairs.Select(p => (p.MarkFit, p.NoteFit, p.Accepted)).Should().Equal((0.6, 1.0, false), (1.0, 0.625, false));
        pairs.SelectMany(p => p.Links()).Should().BeEmpty();
    }

    [Test]
    public void ASmallPairInABookWithoutALargeOneStaysText()
    {
        // Reading.PdfEndnoteGroups example 6: one raised 1 and a numbered list 1, 2 later (under 80% as well) ...
        var one = Read([Body("w^1 here.", 0)], [Body("1 First item", 0), Body("2 Second item", 1)]);
        one.Runs.Should().ContainSingle();
        Accepted(one).Should().BeEmpty();

        // ... and the shape the size rule alone protects: two raised digits and a list 1, 2 that fit 100% (D2)
        var two = Read([Body("w^1 w^2 here.", 0)], [Body("1 First item", 0), Body("2 Second item", 1)]);
        PdfEndnotePairs.Pair(two.Groups, two.Runs).Should().ContainSingle()
            .Which.Should().Match<PdfEndnotePair>(p => p.MarkFit == 1 && p.NoteFit == 1 && !p.Accepted);
    }

    [Test]
    public void OneNoteChaptersNextToALargeChapterLink()
    {
        // Reading.PdfEndnoteGroups example 7
        var book = Read([.. Marks(1, 5)], [Body("w^1 here.", 0)], [Body("w^1 here.", 0)],
            [.. Run(1, 5, 0), Body("Chapter two", 5), Note("1 One of two.", 6), Body("Chapter three", 8),
             Note("1 One of three.", 9)]);

        Accepted(book).Should().Equal("g0>r0: 1 2 3 4 5", "g1>r1: 1", "g2>r2: 1");
    }

    [Test]
    public void ASmallPairFarFromThePreviousAcceptedRunStaysText()
    {
        var book = Read([.. Marks(1, 5)], [.. Run(1, 5, 0)], [Body("w^1 w^2 here.", 0)], BodyPage(), BodyPage(),
            [.. Run(1, 2, 0)]);

        Accepted(book).Should().Equal("g0>r0: 1 2 3 4 5");
    }
}
