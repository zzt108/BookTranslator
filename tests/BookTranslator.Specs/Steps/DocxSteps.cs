using System.IO.Compression;
using System.Security;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

/// <summary>Writes a DOCX source part by part: the body as WordprocessingML, styles and core properties.</summary>
[Binding]
public sealed class DocxSteps(RunContext context)
{
    private const string Namespaces =
        "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\" "
        + "xmlns:mc=\"http://schemas.openxmlformats.org/markup-compatibility/2006\"";

    private readonly List<string> _styles = [];

    [Given("a source DOCX with the body {}")]
    public void GivenBody(TextArg body) =>
        Write("word/document.xml", $"<w:document {Namespaces}><w:body>{body.Value}</w:body></w:document>");

    [Given("the DOCX footnotes {}")]
    public void GivenFootnotes(TextArg notes) =>
        Write("word/footnotes.xml", $"<w:footnotes {Namespaces}>{notes.Value}</w:footnotes>");

    [Given("the DOCX endnotes {}")]
    public void GivenEndnotes(TextArg notes) =>
        Write("word/endnotes.xml", $"<w:endnotes {Namespaces}>{notes.Value}</w:endnotes>");

    [Given("a DOCX style {} named {}")]
    public void GivenStyleNamed(TextArg id, TextArg name) => AddStyle(id.Value!, name.Value!, "");

    [Given("a DOCX style {} with outline level {int}")]
    public void GivenStyleWithOutline(TextArg id, int level) =>
        AddStyle(id.Value!, id.Value!, $"<w:pPr><w:outlineLvl w:val=\"{level}\"/></w:pPr>");

    [Given("a DOCX style {} based on {}")]
    public void GivenStyleBasedOn(TextArg id, TextArg parent) =>
        AddStyle(id.Value!, id.Value!, $"<w:basedOn w:val=\"{parent.Value}\"/>");

    [Given("a source DOCX titled {} by the author {}")]
    public void GivenCoreProperties(TextArg title, TextArg author)
    {
        GivenBody(new TextArg("<w:p><w:r><w:t>Source 1.</w:t></w:r></w:p>"));
        var creator = author.Value is null ? "" : $"<dc:creator>{SecurityElement.Escape(author.Value)}</dc:creator>";
        Write("docProps/core.xml",
            $"<coreProperties xmlns:dc=\"http://purl.org/dc/elements/1.1/\"><dc:title>{SecurityElement.Escape(title.Value)}</dc:title>{creator}</coreProperties>");
    }

    private void AddStyle(string id, string name, string properties)
    {
        _styles.Add($"<w:style w:styleId=\"{id}\"><w:name w:val=\"{name}\"/>{properties}</w:style>");
        Write("word/styles.xml", $"<w:styles {Namespaces}>{string.Concat(_styles)}</w:styles>");
    }

    private void Write(string part, string content)
    {
        var file = context.Project.SourceFile;
        if (file == RunContext.DefaultSourceFile) context.Project = context.Project with { SourceFile = "book.docx" };
        Directory.CreateDirectory(context.Paths.SourceFolder);
        using var zip = ZipFile.Open(context.Paths.Source(context.Project.SourceFile), ZipArchiveMode.Update);
        zip.GetEntry(part)?.Delete();
        using var writer = new StreamWriter(zip.CreateEntry(part).Open());
        writer.Write(content);
    }
}
