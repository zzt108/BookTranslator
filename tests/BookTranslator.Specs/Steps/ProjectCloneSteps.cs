using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Projects;
using BookTranslator.Core.Translation;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

/// <summary>The profiles a scenario has, for the steps that choose one.</summary>
public sealed class ScenarioProfiles
{
    public List<ModelProfile> All { get; } = [];
}

/// <summary>Cloning a project: the setup of the original, the clone itself, and byte-for-byte comparisons.</summary>
[Binding]
public sealed class ProjectCloneSteps(TempFolder temp, FakeProjectJobs jobs, Refusal refusal, ScenarioProfiles profiles)
{
    private readonly List<FileStream> _locks = [];
    private TranslationProject? _clone;

    private FileProjectStore Store => TestStores.Projects(temp);

    private ProjectService Service =>
        new(Store, new FakeProfileStore(() => profiles.All), jobs, NullLogger<ProjectService>.Instance);

    private ProjectPaths PathsOf(TextArg slug) => Store.PathsFor(slug.Value!);

    private TranslationProject Project(TextArg slug) => Store.Load(slug.Value!)!;

    [AfterScenario]
    public void ReleaseLocks()
    {
        foreach (var held in _locks) held.Dispose();
    }

    [Given("the profile {} named {}")]
    public void GivenProfile(TextArg id, TextArg name) => profiles.All.Add(new ModelProfile(
        id.Value!, name.Value!, new ModelRef(null, null, "model.gguf"), new ServerSettings(0, null, 4096, true, null),
        new RequestSettings(0.3, true, PromptStrategyKind.ChatTranslator), BuiltIn: false));

    [Given("the project {} translates from {} to {}")]
    public void GivenLanguages(TextArg slug, TextArg from, TextArg to) =>
        Store.Save(Project(slug) with { From = from.Value!, To = to.Value! });

    [Given("the project {} has {int} words per chunk and {int} pages per chapter")]
    public void GivenChunking(TextArg slug, int words, int pages) =>
        Store.Save(Project(slug) with { ChunkWords = words, PdfPagesPerChapter = pages });

    [Given("the project {} has the translated title {} and the authors {}")]
    public void GivenMetadata(TextArg slug, TextArg translatedTitle, ListArg authors) =>
        Store.Save(Project(slug) with { TranslatedTitle = translatedTitle.Value, Authors = authors.Items });

    [Given("the project {} was created on {}")]
    public void GivenCreatedOn(TextArg slug, TextArg date) =>
        Store.Save(Project(slug) with { CreatedAt = ParseDate(date) });

    [Given("the project {} has the glossary {}")]
    public void GivenGlossary(TextArg slug, LinesArg text) =>
        File.WriteAllText(PathsOf(slug).Glossary, text.Value);

    [Given("the project {} has the supporting source {} in {}")]
    public void GivenSupporting(TextArg slug, TextArg file, TextArg language)
    {
        var bytes = Encoding.UTF8.GetBytes("supporting " + file.Value);
        var source = new SupportingSource(file.Value!, language.Value!, Convert.ToHexStringLower(SHA256.HashData(bytes)));
        var target = PathsOf(slug).Supporting(source);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllBytes(target, bytes);
        Store.Save(Project(slug) with { SupportingSources = [source] });
    }

    [Given("the project {} has a trial of the profile {} with the chunks {}")]
    public void GivenTrial(TextArg slug, TextArg profileId, ListArg numbers)
    {
        var chunks = new ChunkStore(PathsOf(slug).Trial(profileId.Value!));
        foreach (var number in numbers.Items)
            chunks.Write(new ChunkId(int.Parse(number, CultureInfo.InvariantCulture), 1), "Trial " + number);
    }

    [Given("the project {} has a run")]
    public void GivenRun(TextArg slug)
    {
        var paths = PathsOf(slug);
        new ChunkStore(paths.Chunks).Write(new ChunkId(1, 1), "Chunk 1");
        File.WriteAllText(paths.RunJson, "{}");
        File.WriteAllText(paths.AcceptedJson, "{}");
        Directory.CreateDirectory(paths.Output);
        File.WriteAllText(paths.OutputFile("book", "epub"), "output");
        Directory.CreateDirectory(paths.Archive);
        File.WriteAllText(Path.Combine(paths.Archive, "old.epub"), "archived");
    }

    /// <summary>The "a file is open" step shares reads, which does not stop a copy; this lock does.</summary>
    [Given("a trial file of the project {} is locked")]
    public void GivenTrialLocked(TextArg slug)
    {
        var file = Directory.EnumerateFiles(PathsOf(slug).Trials, "*", SearchOption.AllDirectories).First();
        _locks.Add(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None));
    }

    [Given("the project {} was cloned with the profile {} and the title {}")]
    public async Task GivenCloned(TextArg slug, TextArg profileId, TextArg title) =>
        await Service.CloneAsync(slug.Value!, profileId.Value!, title.Value);

    [When("the project {} is cloned with the profile {} and the title {}")]
    public async Task WhenCloned(TextArg slug, TextArg profileId, TextArg title) =>
        await refusal.AttemptAsync(async () => _clone = await Service.CloneAsync(slug.Value!, profileId.Value!, title.Value),
            typeof(InvalidOperationException), typeof(IOException));

    [Then("the project {} offers the clone title {} for the profile {}")]
    public void ThenOffered(TextArg slug, TextArg title, TextArg profileId) =>
        Service.DefaultCloneTitle(slug.Value!, profileId.Value!).Should().Be(title.Value);

    [Then("the title {} is taken")]
    public void ThenTaken(TextArg title) => Service.IsTitleTaken(title.Value).Should().BeTrue();

    [Then("the title {} is not taken")]
    public void ThenNotTaken(TextArg title) => Service.IsTitleTaken(title.Value).Should().BeFalse();

    [Then("the clone is the project {}")]
    public void ThenCloneIs(TextArg slug) => _clone!.Slug.Should().Be(slug.Value);

    [Then("there is no clone")]
    public void ThenNoClone()
    {
        refusal.Last.Should().NotBeNull();
        _clone.Should().BeNull();
    }

    [Then("the project {} has the profile {} and the title {}")]
    public void ThenProfileAndTitle(TextArg slug, TextArg profileId, TextArg title)
    {
        Project(slug).ProfileId.Should().Be(profileId.Value);
        Project(slug).Title.Should().Be(title.Value);
    }

    [Then("the project {} has the settings of the project {}")]
    public void ThenSameSettings(TextArg slug, TextArg original)
    {
        var clone = Project(slug);
        var source = Project(original);
        clone.SourceFile.Should().Be(source.SourceFile);
        clone.SourceSha256.Should().Be(source.SourceSha256).And.NotBeNull();
        clone.From.Should().Be(source.From);
        clone.To.Should().Be(source.To);
        clone.ChunkWords.Should().Be(source.ChunkWords);
        clone.PdfPagesPerChapter.Should().Be(source.PdfPagesPerChapter);
        clone.TranslatedTitle.Should().Be(source.TranslatedTitle);
        clone.Authors.Should().Equal(source.Authors ?? []);
        clone.SupportingSources.Should().Equal(source.SupportingSources);
    }

    [Then("the project {} has the translated title {} and the authors {}")]
    public void ThenMetadata(TextArg slug, TextArg translatedTitle, ListArg authors)
    {
        Project(slug).TranslatedTitle.Should().Be(translatedTitle.Value);
        (Project(slug).Authors ?? []).Should().Equal(authors.Items);
    }

    [Then("the project {} has no supporting sources")]
    public void ThenNoSupporting(TextArg slug) => Project(slug).SupportingSources.Should().BeEmpty();

    [Then("the project {} was created after {}")]
    public void ThenCreatedAfter(TextArg slug, TextArg date) =>
        Project(slug).CreatedAt.Should().BeAfter(ParseDate(date));

    [Then("the glossary of the project {} reads {}")]
    public void ThenGlossary(TextArg slug, LinesArg text) =>
        File.ReadAllText(PathsOf(slug).Glossary).Should().Be(text.Value);

    [Then("the project {} has no glossary")]
    public void ThenNoGlossary(TextArg slug) => File.Exists(PathsOf(slug).Glossary).Should().BeFalse();

    [Then("the project {} has no file or folder {}")]
    public void ThenHasNo(TextArg slug, TextArg path)
    {
        var full = Path.Combine(PathsOf(slug).Root, path.Value!);
        (File.Exists(full) || Directory.Exists(full)).Should().BeFalse();
    }

    [Then("the project {} has the trial chunks {} of the profile {}")]
    public void ThenTrialChunks(TextArg slug, ListArg numbers, TextArg profileId)
    {
        var folder = PathsOf(slug).Trial(profileId.Value!);
        Directory.EnumerateFiles(folder).Select(Path.GetFileName).Order()
            .Should().Equal(numbers.Items.Select(n => new ChunkId(int.Parse(n, CultureInfo.InvariantCulture), 1).FileName).Order());
    }

    [Then("the project {} has no trials")]
    public void ThenNoTrials(TextArg slug) => Directory.Exists(PathsOf(slug).Trials).Should().BeFalse();

    /// <summary>The folder <paramref name="folder"/> ("source" or "trials") holds the same files, byte for byte.</summary>
    [Then("the project {} holds the same files under {} as the project {}")]
    public void ThenSameFiles(TextArg slug, TextArg folder, TextArg original)
    {
        var copy = Files(Path.Combine(PathsOf(slug).Root, folder.Value!));
        var source = Files(Path.Combine(PathsOf(original).Root, folder.Value!));
        source.Should().NotBeEmpty();
        copy.Keys.Should().BeEquivalentTo(source.Keys);
        foreach (var (name, bytes) in source) copy[name].Should().Equal(bytes, name);
    }

    [Then("no folder was added to the projects")]
    public void ThenNoFolderAdded() =>
        Directory.EnumerateDirectories(temp.File("projects")).Select(Path.GetFileName)
            .Where(name => name is not null && !name.StartsWith('.')).Should().OnlyContain(name => Store.Load(name!) != null);

    private static Dictionary<string, byte[]> Files(string root) =>
        Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .ToDictionary(file => Path.GetRelativePath(root, file), File.ReadAllBytes)
            : [];

    private static DateTimeOffset ParseDate(TextArg date) =>
        new(DateTime.ParseExact(date.Value!, "yyyy-MM-dd", CultureInfo.InvariantCulture), TimeSpan.Zero);
}
