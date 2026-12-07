using System.IO.Compression;
using BookTranslator.Core.Books;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class ReadingSteps(TempFolder temp, RunContext context)
{
    private readonly List<(string Id, string Href, string File, string Text)> _items = [];
    private readonly List<string> _spine = [];
    private readonly List<string> _pageLines = [];
    private IReadOnlyList<string> _paragraphs = [];
    private Book? _book;

    [When("the XHTML {} is split into paragraphs")]
    public void WhenXhtmlIsSplit(TextArg html) => _paragraphs = BookReader.HtmlToParagraphs(html.Value!);

    [Given("a PDF page with the lines:")]
    public void GivenPageLines(DataTable table) =>
        _pageLines.AddRange(table.Rows.Select(r => Cell(r, "line")));

    [When("the page is split into paragraphs")]
    public void WhenPageIsSplit() => _paragraphs = BookReader.PdfTextToParagraphs(string.Join('\n', _pageLines));

    [Then("the paragraphs are {}")]
    public void ThenParagraphsAre(ListArg expected) => _paragraphs.Should().Equal(expected.Items);

    [Given("an EPUB with the manifest items:")]
    public void GivenManifestItems(DataTable table) =>
        _items.AddRange(table.Rows.Select(r => (Cell(r, "id"), Cell(r, "href"), Cell(r, "file"), Cell(r, "text"))));

    [Given("the EPUB spine is {}")]
    public void GivenSpine(ListArg ids) => _spine.AddRange(ids.Items);

    [When("the EPUB is read")]
    public void WhenEpubIsRead()
    {
        var path = temp.File("book.epub");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            Add(zip, "META-INF/container.xml",
                "<container><rootfiles><rootfile full-path=\"OEBPS/content.opf\"/></rootfiles></container>");
            var manifest = string.Concat(_items.Select(i => $"<item id=\"{i.Id}\" href=\"{i.Href}\"/>"));
            var spine = string.Concat(_spine.Select(id => $"<itemref idref=\"{id}\"/>"));
            Add(zip, "OEBPS/content.opf",
                $"<package><metadata><title>T</title></metadata><manifest>{manifest}</manifest><spine>{spine}</spine></package>");
            foreach (var item in _items) Add(zip, "OEBPS/" + item.File, $"<html><body><p>{item.Text}</p></body></html>");
        }
        _book = BookReader.Read(path, pdfPagesPerChapter: 15);
    }

    [When("the source book is read")]
    public void WhenSourceBookIsRead() =>
        _book = BookReader.Read(context.Paths.Source(context.Project.SourceFile), pdfPagesPerChapter: 15);

    [Then("the book title is {}")]
    public void ThenBookTitleIs(TextArg expected) => _book!.Title.Should().Be(expected.Value);

    [Then("the chapters are {}")]
    public void ThenChaptersAre(ListArg expected) =>
        _book!.Chapters.Select(c => string.Join("\n", c.Paragraphs)).Should().Equal(expected.Items);

    private static string Cell(DataTableRow row, string column) => new ArgumentTransformations().ToText(row[column]).Value!;

    private static void Add(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
        writer.Write(content);
    }
}
