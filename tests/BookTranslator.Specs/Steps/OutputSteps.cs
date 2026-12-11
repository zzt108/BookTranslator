using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using BookTranslator.Core.Books;
using BookTranslator.Core.Projects;
using BookTranslator.Core.Translation;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class OutputSteps(TempFolder temp, RunContext context)
{
    private readonly List<Chapter> _chapters = [];
    private string _path = "";
    private string _code = "";
    private string? _longTitle;
    private string _folder = "";
    private int _limit;
    private string _name = "";
    private OutputFiles? _files;
    private FileStream? _open;

    /// <summary>The handle must be gone before the scenario's temporary folder is deleted.</summary>
    [AfterScenario]
    public void CloseOpenFile() => _open?.Dispose();

    [Given("the output folder holds the files {}")]
    public void GivenOutputFiles(ListArg names)
    {
        Directory.CreateDirectory(context.Paths.Output);
        foreach (var name in names.Items) File.WriteAllText(Path.Combine(context.Paths.Output, name), "old");
    }

    /// <summary>
    /// Holds the file with <see cref="FileShare.None"/>. This relies on Windows file sharing: on a system where an
    /// open file can still be deleted, the cleanup would delete it and the scenario would fail.
    /// </summary>
    [Given("the file {} in the output folder is open in another program")]
    public void GivenFileOpen(TextArg name) =>
        _open = new FileStream(Path.Combine(context.Paths.Output, name.Value!), FileMode.Open, FileAccess.Read, FileShare.None);

    [Then("the output folder holds exactly the files {}")]
    public void ThenFolderHolds(ListArg names) =>
        Directory.GetFiles(context.Paths.Output).Select(Path.GetFileName).Should().BeEquivalentTo(names.Items);

    [Then("no old file is reported as not deleted")]
    public void ThenNothingNotDeleted() => _files!.NotDeleted.Should().BeEmpty();

    [Then("the old file {} is reported as not deleted")]
    public void ThenReportedNotDeleted(TextArg name) => _files!.NotDeleted.Should().Equal(name.Value);

    [Given("a chapter with the paragraph {}")]
    public void GivenChapter(TextArg paragraph) => _chapters.Add(new Chapter([paragraph.Value!]));

    [Given("a chapter with the paragraphs {}")]
    public void GivenChapterOf(ListArg paragraphs) => _chapters.Add(new Chapter([.. paragraphs.Items]));

    private string _markdown = "";

    [When("the Markdown is rendered")]
    public void WhenMarkdownRendered() => _markdown = MarkdownWriter.ToMarkdown("Title", _chapters);

    [Then("the Markdown contains {}")]
    public void ThenMarkdownContains(TextArg expected) => _markdown.Should().Contain(expected.Value);

    [Then("chapter {int} is XML with unique ids")]
    public void ThenUniqueIds(int number) =>
        XDocument.Parse(Entry($"OEBPS/ch{number:D3}.xhtml")).Descendants().Attributes("id").Select(a => a.Value)
            .Should().OnlyHaveUniqueItems();

    /// <summary>The level is the depth of the entry in the nested list.</summary>
    [Then("the EPUB table of contents is:")]
    public void ThenEpubToc(DataTable table) =>
        XDocument.Parse(Entry("OEBPS/nav.xhtml")).Descendants().Where(e => e.Name.LocalName == "a")
            .Select(a => $"{a.Value} | {a.Ancestors().Count(e => e.Name.LocalName == "li")} | {a.Attribute("href")!.Value}")
            .Should().Equal(table.Rows.Select(r => $"{Cell(r["label"])} | {r["level"]} | {Cell(r["link"])}"));

    private static string Cell(string raw) => new ArgumentTransformations().ToText(raw).Value!;

    [When("the EPUB is written")]
    public void WhenEpubIsWritten()
    {
        _path = temp.File("out.epub");
        EpubWriter.Write(_path, "Title", "hu", [], _chapters);
    }

    [Then("the first zip entry is {} stored uncompressed")]
    public void ThenFirstEntryStored(TextArg name)
    {
        // Local file header: compression method at offset 8, name length at 26, name at 30.
        var bytes = File.ReadAllBytes(_path);
        BitConverter.ToUInt16(bytes, 8).Should().Be(0, "the method must be 'stored'");
        Encoding.ASCII.GetString(bytes, 30, BitConverter.ToUInt16(bytes, 26)).Should().Be(name.Value);
    }

    [Then("chapter {int} contains {}")]
    public void ThenChapterContains(int number, TextArg expected) =>
        Entry($"OEBPS/ch{number:D3}.xhtml").Should().Contain(expected.Value);

    [Then("the spine has {int} items and the table of contents has {int} entries")]
    public void ThenSpineAndNav(int spineItems, int navEntries)
    {
        XDocument.Parse(Entry("OEBPS/content.opf")).Descendants().Count(e => e.Name.LocalName == "itemref")
            .Should().Be(spineItems);
        XDocument.Parse(Entry("OEBPS/nav.xhtml")).Descendants().Count(e => e.Name.LocalName == "li")
            .Should().Be(navEntries);
    }

    [When("the language code of {} is looked up")]
    public void WhenCodeLookedUp(TextArg language) => _code = LanguageCodes.For(language.Value!);

    [Then("the language code is {}")]
    public void ThenCodeIs(TextArg code) => _code.Should().Be(code.Value);

    [Then("every offered language has a language code")]
    public void ThenEveryLanguageHasCode() =>
        LanguageCodes.Names.Should().OnlyContain(n => LanguageCodes.For(n) != LanguageCodes.Undetermined);

    [When("the output name is built for the language {} with the translated title {} and the original title {}")]
    public void WhenNameBuilt(TextArg code, TextArg translated, TextArg original) =>
        _name = OutputName.Stem(code.Value!, translated.Value, original.Value!);

    [Given("a translated title of {int} characters in one word")]
    public void GivenTitleOfCharacters(int length) => _longTitle = new string('a', length);

    [Given("a translated title of {int} words")]
    public void GivenTitleOfWords(int words) => _longTitle = string.Join(' ', Enumerable.Repeat("alpha", words));

    [When("the output name is built for the language {} with that translated title and the original title {}")]
    public void WhenNameBuiltForLongTitle(TextArg code, TextArg original) =>
        _name = OutputName.Stem(code.Value!, _longTitle, original.Value!);

    /// <summary>A made-up folder of the given length (drive letter, then padding); it need not exist.</summary>
    [Given("an output folder of {int} characters")]
    public void GivenFolderOfCharacters(int length) => _folder = "C:/" + new string('x', length - 3);

    [When("the name limit for an output folder of {int} characters is looked up")]
    public void WhenLimitLookedUp(int length)
    {
        GivenFolderOfCharacters(length);
        _limit = OutputName.MaxLengthFor(_folder);
    }

    [Then("the name limit is {int}")]
    public void ThenLimitIs(int limit) => _limit.Should().Be(limit);

    [When("the output name is built in that folder for the language {} with the translated title {} and the original title {}")]
    public void WhenNameBuiltInFolder(TextArg code, TextArg translated, TextArg original) =>
        _name = OutputName.Stem(code.Value!, translated.Value, original.Value!, maxLength: OutputName.MaxLengthFor(_folder));

    [When("the output name is built in that folder for the language {} with that translated title and the original title {}")]
    public void WhenLongNameBuiltInFolder(TextArg code, TextArg original) =>
        _name = OutputName.Stem(code.Value!, _longTitle, original.Value!, maxLength: OutputName.MaxLengthFor(_folder));

    /// <summary>
    /// Nests the project folder under the scenario's temporary folder, in one padding folder, until its output
    /// folder is exactly this long. Must come before the steps that write into the project.
    /// </summary>
    [Given("the project's output folder is {int} characters long")]
    public void GivenProjectOutputFolderLength(int length)
    {
        var outputName = Path.GetFileName(context.Paths.Output);
        var padding = length - outputName.Length - 1 - temp.Path.Length - 1;
        padding.Should().BeGreaterThan(0, "the temporary folder is already longer than the wanted output folder");
        var root = Path.Combine(temp.Path, new string('x', padding));
        Directory.CreateDirectory(root);
        context.Paths = new ProjectPaths(root);
        context.Paths.Output.Length.Should().Be(length);
    }

    [Given("the project has that translated title")]
    public void GivenProjectHasLongTitle() => context.Project = context.Project with { TranslatedTitle = _longTitle };

    [Given("the output folder holds an old EPUB and Markdown whose names have {int} characters")]
    public void GivenOldFilesOfLength(int length)
    {
        Directory.CreateDirectory(context.Paths.Output);
        var stem = "hu - " + new string('x', length - 5);
        foreach (var extension in new[] { "epub", "md" })
            File.WriteAllText(context.Paths.OutputFile(stem, extension), "old");
    }

    [Then("the output folder holds only the EPUB and Markdown just written")]
    public void ThenFolderHoldsOnlyNew() =>
        Directory.GetFiles(context.Paths.Output).Should().BeEquivalentTo([_files!.Epub(), _files!.Markdown()]);

    /// <summary>The temporary name is the Markdown name plus a literal ".tmp", not the production constant.</summary>
    [Then("the full path of the temporary Markdown file is {int} characters")]
    public void ThenTempPathIs(int length) =>
        Path.GetFullPath(_files!.Markdown() + ".tmp").Length.Should().Be(length);

    [Then("no path warning is reported")]
    public void ThenNoPathNote() => _files!.PathNote.Should().BeNull();

    [Then("a path warning of {int} characters is reported")]
    public void ThenPathNote(int length) =>
        _files!.PathNote.Should().Contain("too long").And.Contain(length.ToString());

    [Then("the output EPUB and Markdown exist")]
    public void ThenFilesExist()
    {
        File.Exists(_files!.Epub()).Should().BeTrue();
        File.Exists(_files!.Markdown()).Should().BeTrue();
    }

    [Then("the output name is {}")]
    public void ThenNameIs(TextArg name) => _name.Should().Be(name.Value);

    [Then("the output name consists of {} and the translated title")]
    public void ThenNameIsPrefixAndTitle(TextArg prefix) => _name.Should().Be(prefix.Value + _longTitle);

    [Then("rebuilding the output is refused with {}")]
    public void ThenRebuildRefused(TextArg reason) =>
        FluentActions.Invoking(WhenOutputRebuilt).Should().Throw<InvalidOperationException>()
            .WithMessage($"*{reason.Value}*");

    [Then("rebuilding the output is not refused")]
    public void ThenRebuildWorks() => FluentActions.Invoking(WhenOutputRebuilt).Should().NotThrow();

    [Given("the output is rebuilt")]
    [When("the output is rebuilt")]
    public void WhenOutputRebuilt()
    {
        var files = TranslationSources.Load(context.Project, context.Paths)
            .WriteOutput(context.Project, context.Paths, new ChunkStore(context.Paths.Chunks));
        _files = files;
        context.LastOutput = files;
    }

    /// <summary>The name of the EPUB written last, without the folder and the extension.</summary>
    [Then("the output EPUB is named {}")]
    public void ThenEpubNamed(TextArg name)
    {
        context.LastOutput.Should().NotBeNull("no output was written");
        Path.GetFileNameWithoutExtension(context.LastOutput!.Epub()).Should().Be(name.Value);
    }

    [Then("the EPUB title is {}")]
    public void ThenEpubTitle(TextArg title) =>
        Opf().Single(e => e.Name.LocalName == "title").Value.Should().Be(title.Value);

    [Then("the EPUB navigation title is {}")]
    public void ThenNavTitle(TextArg title) =>
        XDocument.Parse(Entry("OEBPS/nav.xhtml")).Descendants().Single(e => e.Name.LocalName == "h1")
            .Value.Should().Be(title.Value);

    [Then("the EPUB authors are {}")]
    public void ThenEpubAuthors(ListArg authors) =>
        Opf().Where(e => e.Name.LocalName == "creator").Select(e => e.Value).Should().Equal(authors.Items);

    [Then("the Markdown heading is {}")]
    public void ThenMarkdownHeading(TextArg title) =>
        File.ReadAllText(context.LastOutput!.Markdown()).ReplaceLineEndings("\n").Should().StartWith($"# {title.Value}\n");

    private IEnumerable<XElement> Opf() => XDocument.Parse(Entry("OEBPS/content.opf")).Descendants();

    private string Entry(string name)
    {
        // The output written last (rebuild or metadata save); otherwise the EPUB written directly.
        using var zip = ZipFile.OpenRead(context.LastOutput?.Epub() ?? _path);
        using var reader = new StreamReader(zip.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }
}
