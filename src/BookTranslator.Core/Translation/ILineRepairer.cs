namespace BookTranslator.Core.Translation;

/// <summary>
/// KeptBefore: the line is its source and already kept its source text with a warning, in a run or a fix, and there is
/// no supporting source to try. A given-up line is not marked so: it stays open until accepted.
/// </summary>
public sealed record SuspectLine(ChunkId Chunk, int Line, string Reason, string Source, string Translation,
                                 bool KeptBefore, bool Accepted)
{
    /// <summary>A repair asks for it.</summary>
    public bool Open => !KeptBefore && !Accepted;
}

/// <summary>A line that a supporting source translated, from the stored warning of its chunk.</summary>
public sealed record TranslatedViaLine(ChunkId Chunk, int Line, string Language, string File,
                                       string Source, string Translation);

/// <summary>
/// A chunk after its open lines were handled again. <paramref name="Asked"/> counts every handled line, one without a
/// request too; <paramref name="Failed"/> those still not translated: they kept a source or a supporting text.
/// </summary>
public sealed record ChunkRepair(string Text, string? Warning, int Asked, int Failed);

/// <summary>What a repair did: the chunks it wrote, the lines it handled, those still not translated.</summary>
public sealed record RepairResult(int Chunks, int Lines, int Failed);

/// <summary>A source whose stored translations can be checked and fixed line by line.</summary>
public interface ILineRepairer
{
    /// <param name="warnings">The chunk warnings of <c>run.json</c>, chunk id to warning text.</param>
    IReadOnlyList<SuspectLine> FindSuspects(ChunkStore store, IReadOnlyDictionary<string, string> warnings);

    /// <summary>The lines whose stored warning says a supporting source translated them, in chunk and line order.</summary>
    IReadOnlyList<TranslatedViaLine> FindTranslatedVia(ChunkStore store, IReadOnlyDictionary<string, string> warnings);

    /// <summary>
    /// Asks the open suspect lines of the stored chunk, each alone; the other lines stay as they are.
    /// <paramref name="warning"/> is the chunk's warning, and the result carries the one to replace it.
    /// </summary>
    Task<ChunkRepair> RepairAsync(ChunkJob job, string stored, string? warning, CancellationToken ct);

    /// <summary>
    /// The stored chunk with one line replaced by an edit of the user. Only the warning of that line changes. Throws
    /// <see cref="InvalidOperationException"/> when the line cannot be stored.
    /// </summary>
    ChunkCheck CheckLine(SourceChunk chunk, string stored, string? warning, int line, string text);
}
