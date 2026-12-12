using System.Globalization;
using BookTranslator.Core.Books;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Translation;

/// <summary>Settings as a started run had them. <see cref="Unrestored"/> names what could not be brought back.</summary>
public sealed record RestoredSettings(TranslationProject Project, string Glossary, IReadOnlyList<string> Unrestored);

public static class RunRestore
{
    /// <param name="layoutOf">The source layout the app computes now for the given settings.</param>
    public static RestoredSettings From(RunManifest run, TranslationProject project, IReadOnlyList<ModelProfile> profiles,
                                        Func<TranslationProject, string?> layoutOf)
    {
        var was = run.Fingerprint;
        var restored = project.WithLanguages(was.From, was.To) with
        {
            ChunkWords = was.ChunkWords,
            PdfPagesPerChapter = was.PdfPagesPerChapter,
        };

        // the new fingerprint is the receiver, so the PDF reader check never fires: a profile match must not depend on it
        bool Matches(ModelProfile p) =>
            RunFingerprint.Create(restored, p, run.Glossary, was.SourceLayout).Diff(was).Count == 0;

        var profile = profiles.FirstOrDefault(p => p.Id == project.ProfileId && Matches(p))
                      ?? profiles.FirstOrDefault(Matches);
        var unrestored = new List<string>();
        if (profile is null)
            unrestored.Add(string.Create(CultureInfo.InvariantCulture,
                $"No profile uses {was.ModelFile} with temperature {was.Temperature} any more."));
        bool otherReader = BookReader.PdfReaderVersionFor(restored.SourceFile) is { } version
                           && (was.PdfReader ?? 1) != version;
        if (otherReader || was.SourceLayout is { } layout && layoutOf(restored) is { } now && now != layout)
            unrestored.Add("The chunks of the source changed (new app version); reset the run.");
        return new RestoredSettings(
            profile is null ? restored : restored with { ProfileId = profile.Id },
            run.Glossary ?? "",
            unrestored);
    }
}
