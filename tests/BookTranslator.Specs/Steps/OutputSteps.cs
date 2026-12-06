using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using BookTranslator.Core.Books;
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
    private string _name = "";
    private string _markdown = "";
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

    [Then("the output name is {}")]
    public void ThenNameIs(TextArg name) => _name.Should().Be(name.Value);

    [Then("the output name consists of {} and the translated title")]
    public void ThenNameIsPrefixAndTitle(TextArg prefix) => _name.Should().Be(prefix.Value + _longTitle);

    [When("the output is rebuilt")]
    public void WhenOutputRebuilt()
    {
        var files = OutputBuilder.Write(
            ChunkedBook.Load(context.Project, context.Paths), context.Project, context.Paths);
        _files = files;
        context.LastOutput = files;
        _path = files!.Epub;
        _markdown = files.Markdown;
    }

    /// <summary>The name of the EPUB written last, without the folder and the extension.</summary>
    [Then("the output EPUB is named {}")]
    public void ThenEpubNamed(TextArg name)
    {
        context.LastOutput.Should().NotBeNull("no output was written");
        Path.GetFileNameWithoutExtension(context.LastOutput!.Epub).Should().Be(name.Value);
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
        File.ReadAllText(_markdown).ReplaceLineEndings("\n").Should().StartWith($"# {title.Value}\n");

    private IEnumerable<XElement> Opf() => XDocument.Parse(Entry("OEBPS/content.opf")).Descendants();

    private string Entry(string name)
    {
        using var zip = ZipFile.OpenRead(_path);
        using var reader = new StreamReader(zip.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }
}
