using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using BookTranslator.Core.Monitoring;
using BookTranslator.Core.Platform;

namespace BookTranslator.App.Platform;

public sealed class NvidiaSmiQuery : IGpuQuery
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public async Task<GpuSnapshot?> SnapshotAsync(CancellationToken ct) =>
        await RunAsync(NvidiaSmiParser.QueryArguments, ct) is { } output ? NvidiaSmiParser.Parse(output) : null;

    public async Task<Version?> DriverCudaVersionAsync(CancellationToken ct) =>
        await RunAsync([], ct) is { } output ? NvidiaSmiParser.ParseCudaVersion(output) : null;

    /// <summary>Null when nvidia-smi is missing, fails or hangs.</summary>
    private static async Task<string?> RunAsync(IReadOnlyList<string> arguments, CancellationToken ct)
    {
        var info = new ProcessStartInfo("nvidia-smi")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);

        Process? process = null;
        try
        {
            process = Process.Start(info);
            if (process is null) return null;
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(Timeout);
            var output = await process.StandardOutput.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token);
            return process.ExitCode == 0 ? output : null;
        }
        catch (Win32Exception)
        {
            return null; // no NVIDIA driver
        }
        catch (OperationCanceledException)
        {
            try { process?.Kill(); }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
            ct.ThrowIfCancellationRequested();
            return null;
        }
        finally
        {
            process?.Dispose();
        }
    }
}

public sealed class WindowsResourceProbe(IGpuQuery gpu) : IResourceProbe
{
    public async Task<ResourceSnapshot> ProbeAsync(CancellationToken ct)
    {
        var snapshot = await gpu.SnapshotAsync(ct);
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref status)
            ? new ResourceSnapshot(snapshot, (long)(status.TotalPhysical - status.AvailablePhysical), (long)status.TotalPhysical)
            : new ResourceSnapshot(snapshot, null, null);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile;
        public ulong TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
