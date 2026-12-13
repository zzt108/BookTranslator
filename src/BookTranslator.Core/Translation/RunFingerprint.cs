using System.Security.Cryptography;
using System.Text;
using BookTranslator.Core.Books;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Translation;

/// <summary>
/// The settings that change the translated text. GPU placement and context size are left out on purpose:
/// they change speed, not the translation.
/// </summary>
public sealed record RunFingerprint(
    string ModelFile, PromptStrategyKind Prompt, double Temperature, bool DisableThinking,
    string From, string To, int ChunkWords, int PdfPagesPerChapter, string GlossarySha256, string? SourceLayout = null,
    int? PdfReader = null)
{
    public static RunFingerprint Create(TranslationProject project, ModelProfile profile, string? glossary,
                                        string? sourceLayout) => new(
        profile.Model.File ?? Path.GetFileName(profile.Model.LocalPath) ?? "",
        profile.Request.Prompt, profile.Request.Temperature, profile.Request.DisableThinking,
        project.From, project.To, project.ChunkWords, project.PdfPagesPerChapter,
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes((glossary ?? "").Replace("\r\n", "\n").Trim()))),
        sourceLayout, PdfBookReader.PdfReaderVersionFor(project.SourceFile));

    /// <summary>Names of the fields that differ.</summary>
    public IReadOnlyList<string> Diff(RunFingerprint current)
    {
        var changed = new List<string>();
        if (ModelFile != current.ModelFile) changed.Add(nameof(ModelFile));
        if (Prompt != current.Prompt) changed.Add(nameof(Prompt));
        if (Temperature != current.Temperature) changed.Add(nameof(Temperature));
        if (DisableThinking != current.DisableThinking) changed.Add(nameof(DisableThinking));
        if (From != current.From) changed.Add(nameof(From));
        if (To != current.To) changed.Add(nameof(To));
        if (ChunkWords != current.ChunkWords) changed.Add(nameof(ChunkWords));
        if (PdfPagesPerChapter != current.PdfPagesPerChapter) changed.Add(nameof(PdfPagesPerChapter));
        if (GlossarySha256 != current.GlossarySha256) changed.Add(nameof(GlossarySha256));
        // A run written before books recorded a layout has none; that is no change.
        if (SourceLayout is not null && current.SourceLayout is not null && SourceLayout != current.SourceLayout)
            changed.Add(nameof(SourceLayout));
        if (ReadByOtherPdfReader(current.PdfReader)) changed.Add(nameof(PdfReader));
        return changed;
    }

    /// <summary>
    /// Whether this stored run was read by another PDF reader than <paramref name="current"/> (null: the source is not a
    /// PDF). A stored run without the field was read by the first version.
    /// </summary>
    public bool ReadByOtherPdfReader(int? current) => current is { } now && (PdfReader ?? 1) != now;
}
