using BookTranslator.Core.Engine;
using BookTranslator.Core.Languages;
using BookTranslator.Core.Projects;
using BookTranslator.Core.StringTables;

namespace BookTranslator.Core.Translation;

/// <summary>One request's worth of source text. Oversized: a single piece longer than the chunk size, kept whole.</summary>
public sealed record SourceChunk(ChunkId Id, string Text, int Words, bool IsOversized);

/// <summary>
/// What a translator needs for one chunk. <paramref name="Previous"/> is the translated chunk before it.
/// <paramref name="OnRetry"/> gets each retry, <paramref name="OnNote"/> anything else worth a log line,
/// <paramref name="OnRejected"/> each string table answer refused or salvaged for its numbering.
/// </summary>
public sealed record ChunkJob(
    SourceChunk Chunk, string? Previous, string From, string To, string? Glossary, ModelProfile Profile,
    ILlmClient Llm, RetryPolicy Retry, Action<int, Exception> OnRetry, Action<string> OnNote,
    Action<RejectedAnswer>? OnRejected = null)
{
    /// <summary>The languages of the user: which supporting text may be kept untranslated.</summary>
    public UserLanguages Reader { get; init; } = UserLanguages.Empty;
}

public sealed record ChunkTranslation(string Text, string? Warning, int CompletionTokens, double? TokensPerSecond,
                                      int Requests);

/// <summary>An edited translation as it is to be stored, with what is worth a look in it.</summary>
public sealed record ChunkCheck(string Text, string? Warning);

public interface IChunkTranslator
{
    Task<ChunkTranslation> TranslateAsync(ChunkJob job, CancellationToken ct);
}

/// <summary>A project's source file, cut into chunks, and everything that depends on the kind of the file.</summary>
public interface ITranslationSource
{
    /// <summary>The book title; the file stem for a string table.</summary>
    string Title { get; }

    bool ProposesTitle { get; }

    IReadOnlyList<SourceChunk> Chunks { get; }

    /// <summary>The hash of the chunk layout of a book, or of the batch plan of a string table.</summary>
    string? LayoutHash { get; }

    IChunkTranslator Translator { get; }

    /// <summary>Checks an edited translation; throws <see cref="InvalidOperationException"/> when it is refused.</summary>
    ChunkCheck CheckEdit(SourceChunk chunk, string text);

    bool HasOutput(ProjectPaths paths);

    /// <summary>Writes the output from the chunks in <paramref name="store"/>; null when there is nothing to write.</summary>
    OutputFiles? WriteOutput(TranslationProject project, ProjectPaths paths, ChunkStore store);
}

/// <summary>
/// <paramref name="NotDeleted"/> names old output files that could not be deleted (open or read-only).
/// <paramref name="PathNote"/> says why the full path of the output is over <see cref="Books.OutputName.MaxFullPath"/>;
/// null when it is not.
/// </summary>
public sealed record OutputFiles(IReadOnlyList<string> Files, IReadOnlyList<string> NotDeleted, string? PathNote = null);

public static class TranslationSources
{
    public static ITranslationSource Load(TranslationProject project, ProjectPaths paths) =>
        IsStringTable(project.SourceFile) ? StringTableSource.Load(project, paths) : BookSource.Load(project, paths);

    public static bool IsStringTable(string sourceFile) =>
        Path.GetExtension(sourceFile).Equals(".xml", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Stored chunks of a started run are mapped back by cutting the source again, so they are only touched while the
    /// cut is still the one the run started with. A run that recorded no layout always passes.
    /// </summary>
    public static void EnsureSameLayout(ITranslationSource source, ProjectPaths paths)
    {
        if (source.LayoutHash is { } hash && RunManifest.Load(paths)?.Fingerprint.SourceLayout is { } was && was != hash)
            throw new InvalidOperationException(
                "The chunks of the source changed since the run started; restore the previous settings or reset the run.");
    }

    /// <summary>Checks an edited translation of a chunk of the full run, stores it and updates its warning.</summary>
    public static ChunkCheck SaveEdit(ITranslationSource source, ProjectPaths paths, ChunkId id, string text)
    {
        var check = source.CheckEdit(source.Chunks.Single(c => c.Id == id), text);
        Store(paths, id, check);
        return check;
    }

    /// <summary>Replaces one line of a stored chunk by an edit and stores the chunk and its warning.</summary>
    public static ChunkCheck SaveLine(ITranslationSource source, ProjectPaths paths, ChunkId id, int line, string text)
    {
        var repairer = source as ILineRepairer
                       ?? throw new InvalidOperationException("Only a string table can be edited line by line.");
        var check = repairer.CheckLine(source.Chunks.Single(c => c.Id == id), new ChunkStore(paths.Chunks).Read(id),
            RunManifest.Load(paths)?.Warnings.GetValueOrDefault(id.ToString()), line, text);
        Store(paths, id, check);
        return check;
    }

    private static void Store(ProjectPaths paths, ChunkId id, ChunkCheck check)
    {
        new ChunkStore(paths.Chunks).Write(id, check.Text);
        if (RunManifest.Load(paths) is not { } run) return;
        if (check.Warning is null) run.Warnings.Remove(id.ToString());
        else run.Warnings[id.ToString()] = check.Warning;
        run.Save(paths);
    }

    /// <summary>
    /// The <see cref="ITranslationSource.LayoutHash"/> to compare with the stored run's. A book is read only when the
    /// run recorded a layout; null when there is nothing to compare, a missing book file included.
    /// </summary>
    public static string? LayoutHashOf(TranslationProject project, ProjectPaths paths)
    {
        if (!IsStringTable(project.SourceFile)
            && (RunManifest.Load(paths)?.Fingerprint.SourceLayout is null || !File.Exists(paths.Source(project.SourceFile))))
            return null;
        return Load(project, paths).LayoutHash;
    }
}
