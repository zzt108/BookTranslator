using System.Text.Json;

namespace BookTranslator.Core.Translation;

/// <summary>The queue as <c>queue.json</c>, and what an app that starts again makes of it.</summary>
public static class QueueFile
{
    public const string BadExtension = ".bad";

    private sealed record Data(bool Paused, DateTimeOffset? StartAt, List<QueueEntry>? Entries);

    public static void Save(string path, TranslationQueue queue) =>
        Json.Write(path, new Data(queue.Paused, queue.StartAt, queue.Entries.ToList()));

    /// <summary>
    /// A book that was running waits at the head of a paused queue; a start time that passed pauses the queue.
    /// A queue that waits with neither a pause nor a start time ahead was running too (its book had stepped aside
    /// for a trial or a retranslation), so it is loaded paused.
    /// An unreadable file is kept under another name and <c>Note</c> says so.
    /// </summary>
    public static (TranslationQueue Queue, string? Note) Load(string path, DateTimeOffset now)
    {
        if (!File.Exists(path)) return (new TranslationQueue(), null);
        Data? data;
        try { data = JsonSerializer.Deserialize<Data>(AtomicFile.ReadAllText(path), Json.Options); }
        catch (JsonException) { data = null; }

        if (data?.Entries is not { } entries || entries.Any(e => string.IsNullOrWhiteSpace(e?.Slug)))
        {
            var bad = path + BadExtension;
            File.Move(path, bad, overwrite: true);
            return (new TranslationQueue(), $"The queue file could not be read; it was kept as {bad}.");
        }

        var queue = new TranslationQueue(entries);
        var running = queue.Entries.FirstOrDefault(e => e.State == QueueEntryState.Running);
        if (running is not null) queue.Interrupted(running.Slug, pause: true);
        else if (data.StartAt is { } at && at > now && !data.Paused) queue.Schedule(at);
        else queue.Pause(); // keeps the queue unpaused when nothing waits
        return (queue, null);
    }
}
