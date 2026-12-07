using BookTranslator.Core.Monitoring;

namespace BookTranslator.Core.Platform;

public interface ISleepBlocker
{
    /// <summary>Keeps the system awake until the result is disposed.</summary>
    IDisposable Block(string reason);
}

public interface IRunningProcess : IDisposable
{
    /// <summary>Completes with the exit code, after all output has been delivered.</summary>
    Task<int> Exited { get; }

    void Kill();
}

public interface IProcessLauncher
{
    /// <summary>Starts a program that dies with the app; <paramref name="onOutput"/> gets stdout and stderr lines.</summary>
    IRunningProcess Start(string fileName, IReadOnlyList<string> arguments, Action<string> onOutput);
}

public interface IGpuQuery
{
    /// <summary>Null without an NVIDIA GPU.</summary>
    Task<GpuSnapshot?> SnapshotAsync(CancellationToken ct);

    Task<Version?> DriverCudaVersionAsync(CancellationToken ct);
}

public interface IFolderRecycler
{
    /// <summary>Moves the folder to the Recycle Bin; never deletes it permanently. Throws when that is not possible.</summary>
    void Recycle(string folder);
}
