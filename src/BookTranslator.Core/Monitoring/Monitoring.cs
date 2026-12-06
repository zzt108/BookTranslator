using System.Globalization;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.Monitoring;

/// <summary>A null value is one nvidia-smi could not report.</summary>
public sealed record GpuSnapshot(int? UsedMb, int? TotalMb, int? UtilizationPercent);

public sealed record ResourceSnapshot(GpuSnapshot? Gpu, long? RamUsedBytes, long? RamTotalBytes);

public interface IResourceProbe
{
    Task<ResourceSnapshot> ProbeAsync(CancellationToken ct);
}

public static partial class NvidiaSmiParser
{
    /// <summary>The query that <see cref="Parse"/> reads.</summary>
    public static IReadOnlyList<string> QueryArguments { get; } =
        ["--query-gpu=memory.used,memory.total,utilization.gpu", "--format=csv,noheader,nounits"];

    /// <summary>Older drivers print "CUDA Version:", newer ones "CUDA UMD Version:".</summary>
    [GeneratedRegex(@"CUDA( UMD)? Version:\s*([0-9]+\.[0-9]+)")]
    private static partial Regex CudaVersion();

    /// <summary>The first GPU, or null when the output describes none.</summary>
    public static GpuSnapshot? Parse(string output)
    {
        var line = output.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
        var cells = line?.Split(',');
        if (cells is not { Length: 3 }) return null;
        return new GpuSnapshot(Number(cells[0]), Number(cells[1]), Number(cells[2]));
    }

    /// <summary>The CUDA version in the header of a plain <c>nvidia-smi</c> call.</summary>
    public static Version? ParseCudaVersion(string output) =>
        CudaVersion().Match(output) is { Success: true } match ? Version.Parse(match.Groups[2].Value) : null;

    private static int? Number(string cell) =>
        int.TryParse(cell.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
}
