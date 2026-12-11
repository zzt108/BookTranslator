using System.IO.Compression;
using System.Net;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

/// <summary>Writes the source book of the project with a given title and authors: one chapter, one chunk.</summary>
[Binding]
public sealed class SourceBookSteps(RunContext context)
{
    [Given("the source file is named {}")]
    public void GivenSourceFileName(TextArg name) =>
        context.Project = context.Project with
        {
            SourceFile = name.Value ?? throw new ArgumentException("The source file name cannot be (null).", nameof(name))
        };

    [Given("a source EPUB titled {} by the authors {}")]
    public void GivenSourceEpub(TextArg title, ListArg authors)
    {
        Directory.CreateDirectory(context.Paths.SourceFolder);
        using var zip = ZipFile.Open(context.Paths.Source(context.Project.SourceFile), ZipArchiveMode.Create);
        Add(zip, "META-INF/container.xml",
            "<container><rootfiles><rootfile full-path=\"OEBPS/content.opf\"/></rootfiles></container>");
        var creators = string.Concat(authors.Items.Select(a => $"<dc:creator>{WebUtility.HtmlEncode(a)}</dc:creator>"));
        Add(zip, "OEBPS/content.opf",
            $"""
            <package xmlns:dc="http://purl.org/dc/elements/1.1/"><metadata><dc:title>{WebUtility.HtmlEncode(title.Value)}</dc:title>{creators}</metadata>
            <manifest><item id="c1" href="c1.xhtml"/></manifest><spine><itemref idref="c1"/></spine></package>
            """);
        Add(zip, "OEBPS/c1.xhtml", "<html><body><p>Source 1.</p></body></html>");
    }

    [Given("a source PDF titled {} by the author {}")]
    public void GivenSourcePdf(TextArg title, TextArg author)
    {
        var file = context.Project.SourceFile;
        if (file == RunContext.DefaultSourceFile)
            context.Project = context.Project with { SourceFile = "book.pdf" };
        else if (!file.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"A source PDF cannot be written to \"{file}\": name it *.pdf.");
        Directory.CreateDirectory(context.Paths.SourceFolder);
        var builder = new PdfDocumentBuilder();
        builder.DocumentInformation.Title = title.Value;
        if (author.Value is not null) builder.DocumentInformation.Author = author.Value;
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(PageSize.A4).AddText("Source 1.", 12, new PdfPoint(25, 700), font);
        File.WriteAllBytes(context.Paths.Source(context.Project.SourceFile), builder.Build());
    }

    [Given("a source TXT holding {}")]
    public void GivenSourceTxt(LinesArg text) => File.WriteAllText(SourcePath(".txt"), text.Value);

    [Given("a source Markdown holding {}")]
    public void GivenSourceMarkdown(LinesArg text) => File.WriteAllText(SourcePath(".md"), text.Value);

    /// <summary>Where the source of the project goes; the default file name takes the wanted extension.</summary>
    private string SourcePath(string extension)
    {
        var file = context.Project.SourceFile;
        if (file == RunContext.DefaultSourceFile)
            context.Project = context.Project with { SourceFile = "book" + extension };
        else if (!file.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"This source cannot be written to \"{file}\": name it *{extension}.");
        Directory.CreateDirectory(context.Paths.SourceFolder);
        return context.Paths.Source(context.Project.SourceFile);
    }

    private static void Add(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
        writer.Write(content);
    }
}
