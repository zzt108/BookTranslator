using BookTranslator.Core.Books;
using BookTranslator.Specs.Steps;
using NUnit.Framework;
using Reqnroll;
using UglyToad.PdfPig;

namespace BookTranslator.Specs.Units;

/// <summary>The optional <c>bold</c> column of the "source PDF with the lines" step gives a bold line (todo T2).</summary>
[TestFixture]
public sealed class PdfStepsBoldTests
{
    [Test]
    public void ABoldRowGivesABoldLineAndTheOthersStayRegular()
    {
        using var temp = new TempFolder();
        var context = new RunContext(temp);
        var table = new DataTable("page", "line", "bold");
        table.AddRow("1", "\"A bold line of text.\"", "true");
        table.AddRow("1", "\"A regular line of text.\"", "");
        table.AddRow("1", "\"Another regular line.\"", "false");
        new PdfSteps(context).GivenLines(table);

        using var doc = PdfDocument.Open(context.Paths.Source(context.Project.SourceFile));
        var lines = PdfLayoutReader.Read(doc).Pages[0].Lines;

        lines.Select(l => (l.Text, l.Bold)).Should().Equal(
            ("A bold line of text.", true), ("A regular line of text.", false), ("Another regular line.", false));
    }

    [Test]
    public void TheReaderGivesTheGlyphBoxOfEveryLetter()
    {
        using var temp = new TempFolder();
        var context = new RunContext(temp);
        var table = new DataTable("page", "line");
        table.AddRow("1", "\"Plain text.\"");
        new PdfSteps(context).GivenLines(table);

        using var doc = PdfDocument.Open(context.Paths.Source(context.Project.SourceFile));
        var letters = PdfLayoutReader.Read(doc).Pages[0].Lines.SelectMany(l => l.Words).SelectMany(w => w.Letters)
            .Where(l => l.Value != ' ').ToList();

        // the letters of this text have no descenders, so their boxes stand on the baseline (Helvetica metrics)
        letters.Should().NotBeEmpty().And.OnlyContain(l => l.GlyphHeight > 0 && l.GlyphHeight < l.Size);
        letters.Should().OnlyContain(l => Math.Abs(l.GlyphRise) < 0.1 * l.Size);
    }
}
