using System.Globalization;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Translation;

/// <summary>Settings as a started run had them. <see cref="Unrestored"/> names what could not be brought back.</summary>
public sealed record RestoredSettings(TranslationProject Project, string Glossary, IReadOnlyList<string> Unrestored);

public static class RunRestore
{
    public static RestoredSettings From(RunManifest run, TranslationProject project, IReadOnlyList<ModelProfile> profiles)
    {
        var was = run.Fingerprint;
        var restored = project with
        {
            From = was.From,
            To = was.To,
            ChunkWords = was.ChunkWords,
            PdfPagesPerChapter = was.PdfPagesPerChapter,
        };

        bool Matches(ModelProfile p) =>
            RunFingerprint.Create(restored, p, run.Glossary).Diff(was).Count == 0;

        var profile = profiles.FirstOrDefault(p => p.Id == project.ProfileId && Matches(p))
                      ?? profiles.FirstOrDefault(Matches);
        return new RestoredSettings(
            profile is null ? restored : restored with { ProfileId = profile.Id },
            run.Glossary ?? "",
            profile is null
                ? [string.Create(CultureInfo.InvariantCulture,
                    $"No profile uses {was.ModelFile} with temperature {was.Temperature} any more.")]
                : []);
    }
}
