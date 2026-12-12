using System.Globalization;
using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Translation;

public enum RunMode { Full }

/// <summary>The content of <c>run.json</c>.</summary>
public sealed record RunManifest
{
    public required RunFingerprint Fingerprint { get; init; }
    public RunMode Mode { get; init; } = RunMode.Full;

    /// <summary>The glossary as the run started with it, so "Restore previous settings" can bring it back.</summary>
    public string? Glossary { get; init; }

    public DateTimeOffset Started { get; init; }
    public DateTimeOffset? Finished { get; init; }
    public int CompletedChunks { get; init; }
    public int TotalChunks { get; init; }
    public int Retries { get; init; }
    public double? AverageTokensPerSecond { get; init; }

    /// <summary>Chunk id (e.g. <c>0001_0002</c>) to warning text.</summary>
    public Dictionary<string, string> Warnings { get; init; } = [];

    public static RunManifest? Load(ProjectPaths paths) => Json.Read<RunManifest>(paths.RunJson);

    public void Save(ProjectPaths paths) => Json.Write(paths.RunJson, this);

    public static string? WarningOf(IReadOnlyDictionary<string, string> warnings, ChunkId id) =>
        warnings.GetValueOrDefault(id.ToString());

    /// <summary>The stored warnings; empty without a run.</summary>
    public static IReadOnlyDictionary<string, string> WarningsOf(ProjectPaths paths) => Load(paths)?.Warnings ?? [];

    /// <summary>Sets the warning of a chunk; null removes it.</summary>
    public static void SetWarning(IDictionary<string, string> warnings, ChunkId id, string? warning)
    {
        if (warning is null) warnings.Remove(id.ToString());
        else warnings[id.ToString()] = warning;
    }

    /// <summary>Reads the stored manifest, sets the warning and saves it; does nothing without a run.</summary>
    public static void SetWarning(ProjectPaths paths, ChunkId id, string? warning)
    {
        if (Load(paths) is not { } run) return;
        SetWarning(run.Warnings, id, warning);
        run.Save(paths);
    }

    /// <summary>Settings changed since the run started; empty when there is no run yet.</summary>
    public static IReadOnlyList<string> Drift(ProjectPaths paths, RunFingerprint current) =>
        Load(paths)?.Fingerprint.Diff(current) ?? [];

    /// <summary>Moves the chunks and the manifest into <c>archive\&lt;timestamp&gt;\</c>; nothing is deleted.</summary>
    public static string Reset(ProjectPaths paths, DateTimeOffset now)
    {
        var stamp = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var target = Path.Combine(paths.Archive, stamp);
        for (int n = 2; Directory.Exists(target); n++) target = Path.Combine(paths.Archive, $"{stamp}-{n}");
        Directory.CreateDirectory(target);
        if (Directory.Exists(paths.Chunks)) Directory.Move(paths.Chunks, Path.Combine(target, "chunks"));
        if (File.Exists(paths.RunJson)) File.Move(paths.RunJson, Path.Combine(target, "run.json"));
        return target;
    }
}
