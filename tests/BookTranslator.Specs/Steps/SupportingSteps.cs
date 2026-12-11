using System.Security;
using System.Security.Cryptography;
using System.Text;
using BookTranslator.Core;
using BookTranslator.Core.Projects;
using BookTranslator.Core.StringTables;
using BookTranslator.Core.StringTables.Rdr2;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class SupportingSteps(TempFolder temp, RunContext context)
{
    private string? _refusal;
    private TranslationProject? _openedPage;

    private FileProjectStore Store => new(() => temp.File("projects"), new RecordingFolderRecycler(temp.File("bin")));

    private TranslationProject Stored => Store.Load(context.Project.Slug)!;

    internal static string Table(IEnumerable<string> entries) => "<StringTable>" + string.Concat(entries
        .Select(e => e.Split('=', 2))
        .Select(e => $"<String id=\"{e[0]}\">{SecurityElement.Escape(e[1])}</String>")) + "</StringTable>";

    private static IEnumerable<string> Numbered(ListArg texts) => texts.Items.Select((text, i) => $"0x{i + 1}={text}");

    private void SaveProject()
    {
        if (Store.Load(context.Project.Slug) is null) Store.Save(context.Project);
    }

    private void Add(string file, string language, string content)
    {
        SaveProject();
        try
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
            context.Project = Store
                .AddSupportingAsync(context.Project.Slug, file, language, stream, CancellationToken.None)
                .GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException) { _refusal = ex.Message; }
    }

    private SupportingSource Named(string file) => Stored.SupportingSources.Single(s => s.File == file);

    [Given("the primary source is named {}")]
    public void GivenPrimaryName(TextArg name)
    {
        File.Move(context.Paths.Source(context.Project.SourceFile), context.Paths.Source(name.Value!));
        context.Project = context.Project with { SourceFile = name.Value! };
    }

    [Given("a book project")]
    public void GivenBookProject()
    {
        context.Project = context.Project with { SourceFile = RunContext.DefaultSourceFile };
        context.Paths = new ProjectPaths(temp.File("projects", context.Project.Slug));
    }

    [Given("the supporting source {} in {} with the entries {}")]
    [When("the supporting source {} in {} is added with the entries {}")]
    public void WhenAdded(TextArg file, TextArg language, ListArg entries) =>
        Add(file.Value!, language.Value!, Table(entries.Items));

    [Given("the supporting source {} in {} with the texts {}")]
    [When("the supporting source {} in {} is added with the texts {}")]
    public void WhenAddedTexts(TextArg file, TextArg language, ListArg texts) =>
        Add(file.Value!, language.Value!, Table(Numbered(texts)));

    [When("a copy of the primary source is added as {} in {}")]
    public void WhenCopyAdded(TextArg file, TextArg language)
    {
        SaveProject();
        Add(file.Value!, language.Value!, File.ReadAllText(context.Paths.Source(context.Project.SourceFile)));
    }

    [When("the supporting file {} holding {} is added in {}")]
    public void WhenRawAdded(TextArg file, TextArg content, TextArg language) =>
        Add(file.Value!, language.Value!, content.Value!);

    [When("the supporting source {} is moved {word} in the list")]
    public void WhenMoved(TextArg file, string direction) =>
        context.Project = Store.MoveSupporting(context.Project.Slug, Named(file.Value!).Sha256, direction == "up");

    [When("the supporting source {} is removed")]
    public void WhenRemoved(TextArg file) =>
        context.Project = Store.RemoveSupporting(context.Project.Slug, Named(file.Value!).Sha256);

    [Given("the settings page of the project is open")]
    public void GivenPageOpen()
    {
        SaveProject();
        _openedPage = Stored;
    }

    [When("the open settings page is saved")]
    public void WhenPageSaved() => Store.SaveSettings(_openedPage! with { ChunkWords = 200 });

    [Then("the supporting sources are {}")]
    public void ThenSources(ListArg sources)
    {
        _refusal.Should().BeNull();
        Stored.SupportingSources.Select(s => $"{s.Language}: {s.File}").Should().Equal(sources.Items);
        Stored.SupportingSources.Should().OnlyContain(s => File.Exists(context.Paths.Supporting(s)));
    }

    [Then("the supporting source is refused with {}")]
    public void ThenRefused(TextArg reason) => _refusal.Should().Contain(reason.Value);

    [Then("{int} supporting file(s) is/are stored")]
    public void ThenFiles(int count)
    {
        var folder = Path.Combine(context.Paths.SourceFolder, "supporting");
        var files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories) : [];
        files.Should().HaveCount(count);
        var incoming = temp.File("projects", ".incoming");
        if (Directory.Exists(incoming)) Directory.EnumerateFileSystemEntries(incoming).Should().BeEmpty();
    }

    [Then("the stored project has the hash of its primary source")]
    public void ThenPrimaryHash()
    {
        using var source = File.OpenRead(context.Paths.Source(context.Project.SourceFile));
        Stored.SourceSha256.Should().Be(Convert.ToHexStringLower(SHA256.HashData(source)));
    }

    [Given("a project file without a list of supporting sources")]
    public void GivenOldProjectFile()
    {
        Directory.CreateDirectory(context.Paths.Root);
        File.WriteAllText(context.Paths.ProjectJson,
            """{ "slug": "book", "title": "Book", "sourceFile": "English Translation.xml" }""");
    }

    [Then("the stored project has no supporting sources")]
    public void ThenNoSources() => Stored.SupportingSources.Should().BeEmpty();

    private static StringTableDocument Document(ListArg entries) => new(
        entries.Items.Select(e => e.Split('=', 2)).Select(e => new StringUnit(e[0], e[1])).ToList(), null);

    private StringTableDocument? _primary;
    private SupportingTexts? _paired;

    [When("the primary entries {} are paired with the supporting entries {}")]
    public void WhenPaired(ListArg primary, ListArg supporting)
    {
        _primary = Document(primary);
        _paired = SupportingTexts.Build(_primary, [Document(supporting)], new Rdr2StringTableFormat().Tokens);
    }

    [Then("the supporting text of the first primary text is {}")]
    public void ThenPaired(TextArg text) =>
        _paired!.For(_primary!.Units[0].Text).Should().Equal(text.Value);

    [Given("the supporting file {} is deleted")]
    public void GivenSupportingDeleted(TextArg file) => File.Delete(context.Paths.Supporting(Named(file.Value!)));

    [Then("the model was never asked for {}")]
    public void ThenNeverAsked(TextArg text) =>
        context.Llm.Calls.Select(call => call[call.Count - 1].Content).Should()
            .NotContain(content => content.Contains(text.Value!));

    [Given("the project is translated from {}")]
    public void GivenFrom(TextArg language) => context.Project = context.Project with { From = language.Value! };

    /// <summary>Replaces the primary entries of the project a Background made.</summary>
    [Given("the project has the entries {}")]
    public void GivenPrimaryEntries(ListArg entries) =>
        File.WriteAllText(context.Paths.Source(context.Project.SourceFile), Table(entries.Items));

    [Then("the model was asked for {} {int} time(s)")]
    public void ThenAskedFor(TextArg text, int times) => context.Llm.Calls
        .Count(call => call[call.Count - 1].Content.Contains(text.Value!)).Should().Be(times);
}
