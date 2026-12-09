namespace BookTranslator.Core.Translation;

public enum QueueEntryState { Waiting, Running, Failed }

public sealed record QueueEntry(string Slug, QueueEntryState State, string? Message = null);

public enum QueueAddResult { Added, Retried, AlreadyQueued }

public abstract record QueueStep
{
    /// <summary>The first waiting entry, now <see cref="QueueEntryState.Running"/>.</summary>
    public sealed record Start(string Slug) : QueueStep;

    public sealed record WaitUntil(DateTimeOffset At) : QueueStep;

    /// <summary>Nothing to start: empty, all failed, paused, or a book is running.</summary>
    public sealed record Idle : QueueStep;
}

/// <summary>
/// The books lined up for a full run, in list order. No I/O and no clock of its own; not thread-safe.
/// </summary>
public sealed class TranslationQueue
{
    private readonly List<QueueEntry> _entries = [];

    public TranslationQueue() { }

    /// <summary>The entries of a saved queue; a slug is taken only once.</summary>
    internal TranslationQueue(IEnumerable<QueueEntry> entries) => _entries.AddRange(entries.DistinctBy(e => e.Slug));

    public IReadOnlyList<QueueEntry> Entries => _entries.AsReadOnly();

    public bool Paused { get; private set; }

    /// <summary>When the queue starts by itself; it belongs to the queue, not to a book.</summary>
    public DateTimeOffset? StartAt { get; private set; }

    /// <summary>A failed book that is added again goes to the end as waiting.</summary>
    public QueueAddResult Add(string slug)
    {
        if (IndexOf(slug) is var index and >= 0)
        {
            if (_entries[index].State != QueueEntryState.Failed) return QueueAddResult.AlreadyQueued;
            Retry(slug);
            return QueueAddResult.Retried;
        }
        _entries.Add(new QueueEntry(slug, QueueEntryState.Waiting));
        return QueueAddResult.Added;
    }

    public void Remove(string slug)
    {
        _entries.RemoveAll(e => e.Slug == slug);
        Normalize();
    }

    public void MoveUp(string slug) => Swap(IndexOf(slug), -1);

    public void MoveDown(string slug) => Swap(IndexOf(slug), +1);

    /// <summary>What to do now; a start time that is reached is cleared.</summary>
    public QueueStep Next(DateTimeOffset now)
    {
        if (StartAt <= now) StartAt = null;
        if (_entries.Any(e => e.State == QueueEntryState.Running)) return new QueueStep.Idle();
        var head = _entries.FindIndex(e => e.State == QueueEntryState.Waiting);
        if (Paused || head < 0) return new QueueStep.Idle();
        if (StartAt is { } at) return new QueueStep.WaitUntil(at);
        _entries[head] = _entries[head] with { State = QueueEntryState.Running };
        return new QueueStep.Start(_entries[head].Slug);
    }

    public void Succeeded(string slug) => Remove(slug);

    public void Retry(string slug)
    {
        var index = IndexOf(slug);
        if (index < 0 || _entries[index].State != QueueEntryState.Failed) return;
        _entries.RemoveAt(index);
        _entries.Add(new QueueEntry(slug, QueueEntryState.Waiting));
    }

    /// <summary>The book stays where it is and is skipped.</summary>
    public void Failed(string slug, string message)
    {
        if (IndexOf(slug) is var index and >= 0)
            _entries[index] = new QueueEntry(slug, QueueEntryState.Failed, message);
        Normalize();
    }

    /// <summary>Without a waiting book there is nothing to pause.</summary>
    public void Pause()
    {
        StartAt = null;
        Paused = _entries.Any(e => e.State == QueueEntryState.Waiting);
    }

    public void Resume() => (Paused, StartAt) = (false, null);

    /// <summary>Replaces an earlier start time and ends a pause.</summary>
    public void Schedule(DateTimeOffset at) => (Paused, StartAt) = (false, at);

    /// <summary>A running book that was stopped goes back to the head, to be the next to continue.</summary>
    public void Interrupted(string slug, bool pause)
    {
        var index = IndexOf(slug);
        if (index < 0) return;
        _entries.RemoveAt(index);
        _entries.Insert(0, new QueueEntry(slug, QueueEntryState.Waiting));
        if (pause) Pause();
    }

    private void Normalize()
    {
        if (!_entries.Any(e => e.State == QueueEntryState.Waiting)) Paused = false;
    }

    private int IndexOf(string slug) => _entries.FindIndex(e => e.Slug == slug);

    private void Swap(int index, int offset)
    {
        var other = index + offset;
        if (index < 0 || other < 0 || other >= _entries.Count) return;
        (_entries[index], _entries[other]) = (_entries[other], _entries[index]);
    }
}
