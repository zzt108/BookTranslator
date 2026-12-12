using BookTranslator.Core.Engine;
using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Translation;

/// <summary>
/// The settings a project's run was started with: what changed since, putting them back, and starting over. The
/// caller makes sure that no job of the project runs.
/// </summary>
public sealed class RunSettings(IProjectStore projects, IProfileStore profiles)
{
    /// <summary>Settings changed since the project's run started; empty when there is nothing to protect.</summary>
    public IReadOnlyList<string> Drift(string slug)
    {
        var project = projects.Existing(slug);
        var paths = projects.PathsFor(slug);
        // without a run there is nothing to compare, and a large string table need not be read
        if (RunManifest.Load(paths) is null) return [];
        var profile = profiles.Existing(project.ProfileId);
        var glossary = GlossaryFile.Read(paths);
        return RunManifest.Drift(paths, RunFingerprint.Create(project, profile, glossary,
            TranslationSources.LayoutHashOf(project, paths)));
    }

    /// <exception cref="SettingsDriftException">Settings changed since the project's run started.</exception>
    public void EnsureNoDrift(string slug)
    {
        if (Drift(slug) is { Count: > 0 } changed) throw new SettingsDriftException(changed);
    }

    /// <summary>Puts the run's settings back into the project. Returns what could not be restored.</summary>
    public IReadOnlyList<string> Restore(string slug)
    {
        var paths = projects.PathsFor(slug);
        var run = RunManifest.Load(paths) ?? throw new InvalidOperationException("There is no run to restore from.");
        var restored = RunRestore.From(run, projects.Existing(slug), profiles.All(),
            project => TranslationSources.LayoutHashOf(project, paths));
        projects.Save(restored.Project);
        GlossaryFile.Write(paths, restored.Glossary);
        return restored.Unrestored;
    }

    public void Reset(string slug, DateTimeOffset now) => RunManifest.Reset(projects.PathsFor(slug), now);
}
