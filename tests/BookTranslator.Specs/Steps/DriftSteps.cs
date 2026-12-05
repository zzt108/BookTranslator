using System.Globalization;
using BookTranslator.Core.Translation;
using Reqnroll;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class DriftSteps(RunContext context)
{
    private IReadOnlyList<string> _drift = [];

    [Given("a run was started with these settings")]
    public void GivenStarted() => new RunManifest
    {
        Fingerprint = RunFingerprint.Create(context.Project, context.Profile, context.Glossary),
        Glossary = context.Glossary,
    }.Save(context.Paths);

    [Given("a chunk file {string} exists")]
    public void GivenChunkFile(string name)
    {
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
    public void WhenCompared() => _drift = RunManifest.Drift(
        context.Paths, RunFingerprint.Create(context.Project, context.Profile, context.Glossary));

    [When("the previous settings are restored")]
    public void WhenRestored()
    {
        var restored = RunRestore.From(RunManifest.Load(context.Paths)!, context.Project, [context.Profile]);
        restored.Unrestored.Should().BeEmpty();
        context.Project = restored.Project;
        context.Glossary = restored.Glossary;
    }

    [Then("the changed settings are {}")]
    public void ThenDriftIs(ListArg fields) => _drift.Should().Equal(fields.Items);

    [When("the run is reset at {string}")]
    public void WhenReset(string time) =>
        RunManifest.Reset(context.Paths, DateTimeOffset.Parse(time, CultureInfo.InvariantCulture));

    [Then("the file {string} exists in the project")]
    public void ThenFileExists(string path) => File.Exists(Path.Combine(context.Paths.Root, path)).Should().BeTrue();

    [Then("the project has no chunks and no run manifest")]
    public void ThenNoChunks()
    {
        Directory.Exists(context.Paths.Chunks).Should().BeFalse();
        File.Exists(context.Paths.RunJson).Should().BeFalse();
    }
}
