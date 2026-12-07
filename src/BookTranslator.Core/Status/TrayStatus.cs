using System.Globalization;

namespace BookTranslator.Core.Status;

public enum TrayJobPhase { Waiting, StartingEngine, Translating, Stopping }

public enum TrayEngine { Off, Running, Failed }

public sealed record TrayJob(string Title, TrayJobPhase Phase, DateTimeOffset? StartAt,
                             int? Completed, int? Total, TimeSpan? Remaining);

public sealed record TrayOutcome(string Title, bool Succeeded, bool Cancelled, DateTimeOffset Finished);

public sealed record TrayStatusInput(TrayJob? Job, TrayEngine Engine, TrayOutcome? LastOutcome, DateTimeOffset Now);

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
        // A guard only: with the lines above a one-character title always fits.
        while (Length(lines) > MaxLength) lines.RemoveAt(lines.Count - 1);
        return string.Join('\n', lines);
    }

    private static List<string> Lines(TrayStatusInput input, string title)
    {
        List<string> lines = [AppName];
        if (input.Job is { } job)
        {
            lines.Add($"{title}: {State(job, input.Now)}");
        }
        else
        {
            if (input.Engine == TrayEngine.Failed) lines.Add("Engine failed");
            else if (input.Engine == TrayEngine.Running) lines.Add("Engine running");
            if (input.LastOutcome is { } last) lines.Add(Outcome(last, title, input.Now));
        }
        return lines;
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
        TrayJobPhase.Waiting => job.StartAt is { } at ? $"starts at {Time(at, now)}" : "waiting",
        TrayJobPhase.StartingEngine => "starting the engine",
        TrayJobPhase.Translating => Progress(job),
        TrayJobPhase.Stopping => "stopping",
        _ => throw new ArgumentOutOfRangeException(nameof(job), job.Phase, "Unknown job phase."),
    };

    private static string Progress(TrayJob job)
    {
        if (job is not { Completed: { } completed, Total: { } total }) return "translating";
        var text = $"{completed}/{total} chunks";
        if (total > 0) text += $" ({completed * 100L / total}%)";
        if (job.Remaining is { } remaining) text += $", ~{DurationText.Format(remaining)} left";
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
