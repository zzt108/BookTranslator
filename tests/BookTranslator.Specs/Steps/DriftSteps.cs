using System.Globalization;
using System.Text.Json.Nodes;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Projects;
using BookTranslator.Core.Translation;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class DriftSteps(RunContext context, TempFolder temp)
{
    private IReadOnlyList<string> _drift = [];
    private IReadOnlyList<string> _unrestored = [];
    private readonly List<ModelProfile> _others = [];

    [Given("a run was started with these settings")]
    public void GivenStarted() => new RunManifest
    {
        Fingerprint = Fingerprint(),
        Glossary = context.Glossary,
    }.Save(context.Paths);

    private RunFingerprint Fingerprint() => RunFingerprint.Create(context.Project, context.Profile, context.Glossary,
        TranslationSources.LayoutHashOf(context.Project, context.Paths));

    /// <summary>As a run of an app version that read or cut the source differently left it.</summary>
    [Given("the run was started with another source layout")]
    public void GivenOtherLayout() => new RunManifest
    {
        Fingerprint = Fingerprint() with { SourceLayout = "another layout" },
        Glossary = context.Glossary,
    }.Save(context.Paths);

    [Then("saving an edit of chunk {int} is refused with {}")]
    public void ThenEditRefused(int chunk, TextArg reason) =>
        FluentActions.Invoking(() => TranslationSources.SaveEdit(
                TranslationSources.Load(context.Project, context.Paths), context.Paths, new ChunkId(chunk, 1), "x"))
            .Should().Throw<InvalidOperationException>().WithMessage($"*{reason.Value}*");

    /// <summary>A run.json written before the field existed has no such property at all.</summary>
    [Given("the run file was written before the source layout was recorded")]
    public void GivenOldRunFile()
    {
        var json = JsonNode.Parse(File.ReadAllText(context.Paths.RunJson))!;
        json["fingerprint"]!.AsObject().Remove("sourceLayout").Should().BeTrue();
        File.WriteAllText(context.Paths.RunJson, json.ToJsonString());
    }

    [Given("a chunk file {} exists")]
    public void GivenChunkFile(TextArg file)
    {
        var name = file.Value!;
        Directory.CreateDirectory(context.Paths.Chunks);
        File.WriteAllText(Path.Combine(context.Paths.Chunks, name), "old");
    }

    [When("the glossary changes")]
    public void WhenGlossaryChanges() => context.Glossary = "Hogwarts = Roxfort";

    [When("the temperature changes to {double}")]
    public void WhenTemperatureChanges(double temperature) =>
        context.Profile = context.Profile with { Request = context.Profile.Request with { Temperature = temperature } };

    [When("the CPU MoE layers change to {int}")]
    public void WhenMoeChanges(int layers) =>
        context.Profile = context.Profile with { Server = context.Profile.Server with { CpuMoeLayers = layers } };

    [When("the settings are compared")]
    public void WhenCompared()
    {
        var (settings, slug) = Stored();
        _drift = settings.Drift(slug);
    }

    [When("the previous settings are restored")]
    public void WhenRestored()
    {
        var (settings, slug) = Stored();
        _unrestored = settings.Restore(slug);
        context.Project = _store!.Load(slug)!;
        context.Glossary = File.ReadAllText(context.Paths.Glossary);
    }

    private FileProjectStore? _store;

    /// <summary>
    /// Stores the scenario's project, glossary and profiles where <see cref="RunSettings"/> reads them: the project
    /// folder is the scenario's folder, so its name is the slug.
    /// </summary>
    private (RunSettings Settings, string Slug) Stored()
    {
        _store ??= new FileProjectStore(() => Path.GetDirectoryName(context.Paths.Root)!,
            new RecordingFolderRecycler(temp.File("recycle-bin")));
        var slug = Path.GetFileName(context.Paths.Root);
        // a project that still has the default profile id uses the scenario's profile
        var profileId = Profiles().Any(p => p.Id == context.Project.ProfileId) ? context.Project.ProfileId : context.Profile.Id;
        _store.Save(context.Project with { Slug = slug, ProfileId = profileId });
        if (context.Glossary is not null) File.WriteAllText(context.Paths.Glossary, context.Glossary);
        return (new RunSettings(_store, new FakeProfileStore(Profiles)), slug);
    }

    /// <summary>The new profile comes first, so only matching can bring the old one back.</summary>
    [Given("the project switches to a profile with temperature {double}")]
    public void GivenSwitched(double temperature)
    {
        var other = context.Profile with
        {
            Id = "other", Request = context.Profile.Request with { Temperature = temperature },
        };
        _others.Add(other);
        context.Project = context.Project with { ProfileId = other.Id };
    }

    [Then("the project uses a profile with temperature {double}")]
    public void ThenProfileTemperature(double temperature) =>
        Profiles().Single(p => p.Id == context.Project.ProfileId).Request.Temperature.Should().Be(temperature);

    [Then("everything could be restored")]
    public void ThenEverything() => _unrestored.Should().BeEmpty();

    [Then("the restore reports {}")]
    public void ThenReports(TextArg message) => _unrestored.Should().Equal(message.Value);

    private List<ModelProfile> Profiles() => [.. _others, context.Profile];

    [Then("the changed settings are {}")]
    public void ThenDriftIs(ListArg fields) => _drift.Should().Equal(fields.Items);

    [When("the run is reset at {}")]
    public void WhenReset(TextArg time)
    {
        var (settings, slug) = Stored();
        settings.Reset(slug, DateTimeOffset.Parse(time.Value!, CultureInfo.InvariantCulture));
    }

    [Then("the file {} exists in the project")]
    public void ThenFileExists(TextArg path) =>
        File.Exists(Path.Combine(context.Paths.Root, path.Value!)).Should().BeTrue();

    [Then("the project has no chunks and no run manifest")]
    public void ThenNoChunks()
    {
        Directory.Exists(context.Paths.Chunks).Should().BeFalse();
        File.Exists(context.Paths.RunJson).Should().BeFalse();
    }
}
