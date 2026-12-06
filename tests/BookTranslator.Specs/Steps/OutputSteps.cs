using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using BookTranslator.Core.Books;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class OutputSteps(TempFolder temp)
{
    private readonly List<Chapter> _chapters = [];
    private string _path = "";
    private string _code = "";

    [Given("a chapter with the paragraph {}")]
    public void GivenChapter(TextArg paragraph) => _chapters.Add(new Chapter([paragraph.Value!]));

    [When("the EPUB is written")]
    public void WhenEpubIsWritten()
    {
        _path = temp.File("out.epub");
        EpubWriter.Write(_path, "Title", "hu", _chapters);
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

    private string Entry(string name)
    {
        using var zip = ZipFile.OpenRead(_path);
        using var reader = new StreamReader(zip.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }
}
