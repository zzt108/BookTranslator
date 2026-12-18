using BookTranslator.Core.Books;
using NUnit.Framework;

namespace BookTranslator.Specs.Units;

/// <summary>Unit checks of <see cref="PdfFootnoteMarks"/> and the note links of the PDF reader (spec 3.6).</summary>
[TestFixture]
public sealed class PdfFootnoteMarksTests
{
    private const double Pitch = 14;

    private static PdfLetterInfo Letter(char c, double size, double baseline) => new(c, size, "F", false, false, 25, baseline);

    /// <summary>A line <paramref name="row"/> pitches below the top; <c>^</c> before a digit makes it raised and small.</summary>
    private static PdfLine Line(string text, double row, double size = 12)
    {
        double baseline = 760 - row * Pitch;
        var words = new List<PdfWord>();
        double left = 25;
        foreach (var part in text.Split(' '))
        {
            var letters = new List<PdfLetterInfo>();
            var plain = new System.Text.StringBuilder();
            for (int i = 0; i < part.Length; i++)
            {
                bool raised = part[i] == '^';
                if (raised) i++;
                letters.Add(Letter(part[i], raised ? 6 : size, raised ? baseline + 5 : baseline));
                plain.Append(part[i]);
            }
            words.Add(new PdfWord(plain.ToString(), letters, left, left + 6 * plain.Length, baseline));
            left += 6 * plain.Length + 4;
        }
        var visible = string.Join(' ', words.Select(w => w.Text));
        return new PdfLine(visible, words, size, "F", false, false, 25, left, baseline + size * 0.7, baseline, baseline);
    }

    private static PdfBookLayout Layout(params PdfLine[][] pages) =>
        new(pages.Select((lines, i) => new PdfPageLayout(i + 1, 595, 842, lines)).ToList());

    [Test]
    public void ARaisedDigitRunInAWordBecomesASlot()
    {
        var lines = new List<PdfLine> { Line("Jung wrote^1^2 that", 0), Line("it was late.", 1) };
        var metrics = new PdfBookMetrics(Layout(lines.ToArray()));
        var linked = new HashSet<string>();

        PdfFootnoteMarks.Link(lines, [new PdfNote(1, "12", 1, "Letter.")], metrics, linked);

        lines[0].Text.Should().Be($"Jung wrote{SourceBlock.ReferenceSlot} that");
        lines[0].References.Should().Equal("p1:12:1");
        linked.Should().Equal("p1:12:1");
    }

    [Test]
    public void ARaisedDigitWithoutANoteStaysAsPrinted()
    {
        var lines = new List<PdfLine> { Line("x^2 grows", 0), Line("fast.", 1) };
        var metrics = new PdfBookMetrics(Layout(lines.ToArray()));

        PdfFootnoteMarks.Link(lines, [new PdfNote(1, "1", 1, "Other.")], metrics, new HashSet<string>());

        lines[0].Text.Should().Be("x2 grows");
        lines[0].References.Should().BeEmpty();
    }

    [Test]
    public void TheReaderCountsTheLinkedNotesAndKeepsTheOthersLoose()
    {
        var layout = Layout(
            [Line("A mark^1 here.", 0), Line("A second paragraph follows", 1),
             Line("on the same page.", 2), Line("1. Linked.", 4, 8), Line("2. Loose.", 4.7, 8)],
            [Line("The second page starts anew.", 0), Line("And ends.", 1)]);

        var text = PdfBookReader.Paragraphs(layout, TextRules.Spaced);

        text.Notes.Select(n => n.Key).Should().Equal("p1:1:1", "p1:2:1");
        text.Linked.Should().Be(1);
        text.Blocks.Select(b => string.Join(",", b.LooseNotes)).Should().Equal("", "p1:2:1", "");
        text.Blocks[0].References.Should().Equal("p1:1:1");
    }
}
