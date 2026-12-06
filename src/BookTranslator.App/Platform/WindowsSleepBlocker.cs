using System.Runtime.InteropServices;
using BookTranslator.Core.Platform;

namespace BookTranslator.App.Platform;

/// <summary>
/// ES_CONTINUOUS lasts only as long as the thread that set it, and async code hops threads: each block has
/// a thread of its own that sets the state and waits. The display may still sleep.
/// </summary>
public sealed class WindowsSleepBlocker(ILogger<WindowsSleepBlocker> logger) : ISleepBlocker
{
    private const uint Continuous = 0x80000000;
    private const uint SystemRequired = 0x00000001;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    public IDisposable Block(string reason) => new Blocked(reason, logger);

    private sealed class Blocked : IDisposable
    {
        private readonly ManualResetEventSlim _release = new();
        private readonly Thread _thread;
        private int _disposed;

        public Blocked(string reason, ILogger logger)
        {
            _thread = new Thread(() =>
            {
                if (SetThreadExecutionState(Continuous | SystemRequired) == 0)
                    logger.LogWarning("Windows refused to block sleep: {Reason}", reason);
                else
                    logger.LogInformation("Sleep blocked: {Reason}", reason);
                _release.Wait();
                SetThreadExecutionState(Continuous);
                logger.LogInformation("Sleep allowed again: {Reason}", reason);
            })
            { IsBackground = true, Name = "sleep-blocker" };
            _thread.Start();
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
            _release.Set();
            _thread.Join();
            _release.Dispose();
        }
    }
}
