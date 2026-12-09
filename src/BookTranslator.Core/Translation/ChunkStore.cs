using System.Globalization;

namespace BookTranslator.Core.Translation;

/// <summary>Position of a chunk in the book, both numbers starting at 1.</summary>
public readonly record struct ChunkId(int Chapter, int Index)
{
    public string FileName => string.Create(CultureInfo.InvariantCulture, $"{Chapter:D4}_{Index:D4}.txt");

    public override string ToString() => Path.GetFileNameWithoutExtension(FileName);
}

/// <summary>One translated chunk per file, so a run can resume where it stopped.</summary>
public sealed class ChunkStore(string folder)
{
    public bool Exists(ChunkId id) => File.Exists(PathOf(id));

    public string Read(ChunkId id) => AtomicFile.ReadAllText(PathOf(id));

    public void Write(ChunkId id, string text) => AtomicFile.WriteAllText(PathOf(id), text);

    /// <summary>Removes what a hard kill may have left behind.</summary>
    public void CleanupTemp()
    {
        if (!Directory.Exists(folder)) return;
        foreach (var temp in Directory.EnumerateFiles(folder, "*" + AtomicFile.TempExtension)) File.Delete(temp);
    }

    /// <summary>
    /// Removes the chunks but keeps the folder: OneDrive marks the folders it syncs as read-only, and removing
    /// such a folder is denied.
    /// </summary>
    public void Clear()
    {
        if (!Directory.Exists(folder)) return;
        CleanupTemp();
        foreach (var chunk in Directory.EnumerateFiles(folder, "*.txt")) File.Delete(chunk);
    }

    private string PathOf(ChunkId id) => Path.Combine(folder, id.FileName);
}
