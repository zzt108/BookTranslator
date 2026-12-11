using BookTranslator.Core.Projects;

namespace BookTranslator.Core.StringTables;

/// <summary>accepted.json: source text to the translation the user accepted for it.</summary>
public sealed class AcceptedLines
{
    private const string Unreadable = "accepted.json cannot be read; repair or delete it.";

    private static readonly Lock Gate = new();

    private readonly Dictionary<string, string> _lines;

    private AcceptedLines(Dictionary<string, string> lines) => _lines = lines;

    /// <summary>An unreadable file counts as empty here; <see cref="Accept"/> and <see cref="Undo"/> refuse it.</summary>
    public static AcceptedLines Load(ProjectPaths paths) => new(Read(paths) ?? []);

    public bool Contains(string source, string translation) =>
        _lines.TryGetValue(source, out var accepted) && accepted == translation;

    public static void Accept(ProjectPaths paths, string source, string translation) =>
        Change(paths, lines => lines[source] = translation);

    public static void Undo(ProjectPaths paths, string source) => Change(paths, lines => lines.Remove(source));

    private static void Change(ProjectPaths paths, Action<Dictionary<string, string>> change)
    {
        lock (Gate)
        {
            var lines = Read(paths)
                        ?? (File.Exists(paths.AcceptedJson) ? throw new InvalidOperationException(Unreadable) : []);
            change(lines);
            Json.Write(paths.AcceptedJson, lines);
        }
    }

    private static Dictionary<string, string>? Read(ProjectPaths paths) =>
        Json.Read<Dictionary<string, string>>(paths.AcceptedJson);
}
