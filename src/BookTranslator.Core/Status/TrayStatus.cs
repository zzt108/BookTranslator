using System.Globalization;

namespace BookTranslator.Core.Status;

public enum TrayJobPhase { StartingEngine, Translating, Stopping }

public enum TrayEngine { Off, Running, Failed }

public sealed record TrayJob(string Title, TrayJobPhase Phase,
                             int? Completed, int? Total, TimeSpan? Remaining, DateTimeOffset? Finish = null);

public sealed record TrayOutcome(string Title, bool Succeeded, bool Cancelled, DateTimeOffset Finished);

/// <summary>The books that wait; named only while something keeps the queue from starting them.</summary>
public sealed record TrayQueue(int Waiting, bool Paused, DateTimeOffset? StartAt);

public sealed record TrayStatusInput(TrayJob? Job, TrayEngine Engine, TrayOutcome? LastOutcome, DateTimeOffset Now,
                                    TrayQueue? Queue = null, string? Version = null);

/// <summary>The text of the tray tooltip.</summary>
public static class TrayStatus
{
    private const string AppName = "BookTranslator";

    public const int MaxLength = 127; // NotifyIcon.Text throws above this

    public static string Compose(TrayStatusInput input)
    {
        var title = Title(input.Job?.Title ?? input.LastOutcome?.Title ?? "");
        var lines = Lines(input, title);
        var excess = Length(lines) - MaxLength;
        if (excess > 0) lines = Lines(input, Shorten(title, title.Length - excess));
        // A guard only: with a short version and the lines above, a one-character title always fits.
        while (Length(lines) > MaxLength) lines.RemoveAt(lines.Count - 1);
        return string.Join('\n', lines);
    }

    private static List<string> Lines(TrayStatusInput input, string title)
    {
        List<string> lines = [string.IsNullOrWhiteSpace(input.Version) ? AppName : $"{AppName} {input.Version}"];
        if (input.Job is { } job)
        {
            lines.Add($"{title}: {State(job, input.Now)}");
        }
        else
        {
            if (input.Engine == TrayEngine.Failed) lines.Add("Engine failed");
            else if (input.Engine == TrayEngine.Running) lines.Add("Engine running");
            if (input.Queue is { Waiting: > 0 } queue) AddQueue(lines, queue, input.Now);
            if (input.LastOutcome is { } last) lines.Add(Outcome(last, title, input.Now));
        }
        return lines;
    }

    private static void AddQueue(List<string> lines, TrayQueue queue, DateTimeOffset now)
    {
        if (queue.StartAt is { } at) lines.Add($"Queue starts at {Time(at, now)} · {queue.Waiting} waiting");
        else if (queue.Paused) lines.Add($"Queue paused · {queue.Waiting} waiting");
    }

    private static int Length(List<string> lines) => lines.Sum(l => l.Length) + lines.Count - 1;

    /// <summary>At most <paramref name="length"/> characters, the last one being "…".</summary>
    private static string Shorten(string title, int length)
    {
        var keep = Math.Clamp(length - 1, 0, title.Length);
        if (keep > 0 && char.IsHighSurrogate(title[keep - 1])) keep--; // never half a character
        return title[..keep] + "…";
    }

    private static string Title(string title) => string.IsNullOrWhiteSpace(title) ? "Untitled" : title;

    private static string State(TrayJob job, DateTimeOffset now) => job.Phase switch
    {
        TrayJobPhase.StartingEngine => "starting the engine",
        TrayJobPhase.Translating => Progress(job, now),
        TrayJobPhase.Stopping => "stopping",
        _ => throw new ArgumentOutOfRangeException(nameof(job), job.Phase, "Unknown job phase."),
    };

    private static string Progress(TrayJob job, DateTimeOffset now)
    {
        if (job is not { Completed: { } completed, Total: { } total }) return "translating";
        var text = $"{completed}/{total} chunks";
        if (total > 0) text += $" ({completed * 100L / total}%)";
        // The tooltip changes only when the job reports, so a finish time stays right where "left" would be stale.
        if (job.Finish is { } finish) text += $", done ~{Time(finish, now)}";
        else if (job.Remaining is { } remaining) text += $", ~{DurationText.Format(remaining)} left";
        return text;
    }

    private static string Outcome(TrayOutcome last, string title, DateTimeOffset now)
    {
        var at = Time(last.Finished, now);
        if (last.Cancelled) return $"Stopped {title} at {at}";
        return last.Succeeded ? $"Finished {title} at {at}" : $"{title} failed at {at}";
    }

    private static string Time(DateTimeOffset value, DateTimeOffset now) =>
        value.ToString(value.Date == now.Date ? "HH:mm" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
