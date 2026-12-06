using System.Text.Json;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.Engine;

public sealed record ReleaseAsset(string Name, Uri Url, long Size, string? Sha256);

public sealed record EngineBuild(string Stable, string Build, IReadOnlyList<ReleaseAsset> Assets);

public sealed class ReleaseResolutionException(string message) : Exception(message);

/// <summary>
/// The latest stable llama.cpp release names a nightly build in <c>nightly-tag.txt</c>; the binaries are on
/// that build. This keeps the app off builds that are hours old.
/// </summary>
public sealed partial class LlamaReleaseResolver(HttpClient http, TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    private const string Api = "https://api.github.com/repos/ggml-org/llama.cpp/releases";
    private const string TagAsset = "nightly-tag.txt";
    private const string Failure = "Cannot resolve llama.cpp build";

    /// <summary>The build tag becomes a folder name, so nothing else is accepted.</summary>
    [GeneratedRegex("^b[0-9]+$")]
    private static partial Regex BuildTag();

    public async Task<EngineBuild> ResolveAsync(CancellationToken ct)
    {
        try
        {
            var (stable, assets) = await ReleaseAsync($"{Api}/latest", ct);
            var tagAsset = assets.FirstOrDefault(a => a.Name == TagAsset)
                           ?? throw new ReleaseResolutionException(Failure);
            var build = (await GetStringAsync(tagAsset.Url, ct)).Trim();
            if (!BuildTag().IsMatch(build)) throw new ReleaseResolutionException(Failure);

            var (_, binaries) = await ReleaseAsync($"{Api}/tags/{build}", ct);
            return new EngineBuild(stable, build, binaries);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException
                                       or InvalidOperationException or TimeoutException)
        {
            throw new ReleaseResolutionException($"{Failure}: {ex.Message}");
        }
    }

    private async Task<(string Tag, IReadOnlyList<ReleaseAsset> Assets)> ReleaseAsync(string url, CancellationToken ct)
    {
        using var json = JsonDocument.Parse(await GetStringAsync(new Uri(url), ct));
        var assets = json.RootElement.GetProperty("assets").EnumerateArray().Select(ToAsset).ToList();
        return (json.RootElement.GetProperty("tag_name").GetString()!, assets);
    }

    private static ReleaseAsset ToAsset(JsonElement asset)
    {
        string? digest = asset.TryGetProperty("digest", out var d) ? d.GetString() : null;
        return new ReleaseAsset(
            asset.GetProperty("name").GetString()!,
            new Uri(asset.GetProperty("browser_download_url").GetString()!),
            asset.GetProperty("size").GetInt64(),
            digest?.StartsWith("sha256:", StringComparison.Ordinal) == true ? digest["sha256:".Length..] : null);
    }

    private async Task<string> GetStringAsync(Uri url, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("BookTranslator"); // GitHub refuses requests without one
        using var response = await ApiRequest.SendAsync(http, request, _time, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }
}

/// <summary>Variant is e.g. <c>cuda-12.4</c> or <c>cpu-x64</c>; the first asset holds llama-server.</summary>
public sealed record CudaSelection(string Variant, IReadOnlyList<string> Assets, string Reason);

public static partial class CudaVariantSelector
{
    [GeneratedRegex(@"^llama-b[0-9]+-bin-win-cuda-([0-9]+\.[0-9]+)-x64\.zip$")]
    private static partial Regex CudaAsset();

    [GeneratedRegex(@"^llama-b[0-9]+-bin-win-cpu-x64\.zip$")]
    private static partial Regex CpuAsset();

    /// <summary>The newest CUDA build the driver can load; the CPU build when there is none.</summary>
    public static CudaSelection Select(Version? driverCuda, IEnumerable<string> assetNames)
    {
        var names = assetNames.ToList();
        if (driverCuda is not null)
        {
            var best = names
                .Select(n => (Name: n, Match: CudaAsset().Match(n)))
                .Where(x => x.Match.Success)
                .Select(x => (x.Name, Version: Version.Parse(x.Match.Groups[1].Value)))
                .Where(x => x.Version <= driverCuda
                            && names.Contains($"cudart-llama-bin-win-cuda-{x.Version}-x64.zip"))
                .OrderByDescending(x => x.Version)
                .FirstOrDefault();
            if (best.Name is not null)
                return new CudaSelection($"cuda-{best.Version}",
                    [best.Name, $"cudart-llama-bin-win-cuda-{best.Version}-x64.zip"],
                    $"The driver supports CUDA {driverCuda}; this is the newest build that is not newer.");
        }

        var cpu = names.FirstOrDefault(n => CpuAsset().IsMatch(n))
                  ?? throw new ReleaseResolutionException("Cannot resolve llama.cpp build: no Windows x64 binary.");
        return new CudaSelection("cpu-x64", [cpu], driverCuda is null
            ? "No NVIDIA driver was found."
            : $"No CUDA build fits a driver with CUDA {driverCuda}.");
    }
}
