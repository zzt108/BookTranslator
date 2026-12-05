using System.Diagnostics;

namespace BookTranslator.App.Hosting;

/// <summary>
/// Holds a named mutex for the life of the app. It is never released explicitly (a mutex must be released
/// on the thread that took it): closing the handle is enough.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;

    private SingleInstance(Mutex mutex) => _mutex = mutex;

    /// <summary>Null when another instance runs.</summary>
    public static SingleInstance? TryAcquire()
    {
        var mutex = new Mutex(initiallyOwned: true, @"Local\BookTranslator", out bool createdNew);
        if (createdNew) return new SingleInstance(mutex);
        mutex.Dispose();
        return null;
    }

    public void Dispose() => _mutex.Dispose();
}

public static class Shell
{
    /// <summary>Opens a URL or a folder with whatever Windows uses for it.</summary>
    public static void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
}
