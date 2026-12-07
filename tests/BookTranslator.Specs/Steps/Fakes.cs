using BookTranslator.Core.Engine;
using BookTranslator.Core.Platform;
using BookTranslator.Core.Translation;
using Microsoft.Extensions.Time.Testing;

namespace BookTranslator.Specs.Steps;

/// <summary>A clock whose timers fire at once: it advances to each requested delay and adds the delays up.</summary>
public sealed class SkippingTimeProvider : FakeTimeProvider
{
    public TimeSpan Waited { get; private set; }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        if (dueTime > TimeSpan.Zero)
        {
            Waited += dueTime;
            ThreadPool.QueueUserWorkItem(_ => Advance(dueTime));
        }
        return timer;
    }
}

/// <summary>Records its calls; answers with the queued behaviours, then with "T&lt;call number&gt;".</summary>
public sealed class FakeLlmClient : ILlmClient
{
    public List<IReadOnlyList<ChatMessage>> Calls { get; } = [];
    public Queue<Func<LlmResult>> Behaviours { get; } = new();
    public Action? OnEveryCall { get; set; }

    public Task<bool> IsReadyAsync(CancellationToken ct) => Task.FromResult(true);

    public Task<LlmResult> ChatAsync(IReadOnlyList<ChatMessage> messages, RequestSettings settings, CancellationToken ct)
    {
        Calls.Add(messages);
        OnEveryCall?.Invoke();
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(Behaviours.Count > 0
            ? Behaviours.Dequeue()()
            : new LlmResult($"T{Calls.Count}", 10, 5));
    }
}

/// <summary>Records the folders it was given and moves them into a folder of its own, as the Recycle Bin would.</summary>
public sealed class RecordingFolderRecycler(string binFolder) : IFolderRecycler
{
    public List<string> Recycled { get; } = [];

    public void Recycle(string folder)
    {
        Recycled.Add(folder);
        Directory.CreateDirectory(binFolder);
        Directory.Move(folder, Path.Combine(binFolder, Path.GetFileName(folder)));
    }
}
