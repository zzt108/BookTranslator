using System.IO.Compression;
using BookTranslator.Core.Downloads;

namespace BookTranslator.Core.Engine;

/// <summary>Which llama-server the app uses; stored in <c>settings.json</c>.</summary>
public interface IEngineSelection
{
    string? ActiveBuild { get; }
    string? PreviousBuild { get; }

    /// <summary>An existing llama-server the user chose; it wins over the installed builds.</summary>
    string? ExternalServerPath { get; }

    void SetBuilds(string? active, string? previous);
    void SetExternalServer(string? path);
}

public sealed class EngineInstaller(ResumableDownloader downloader, IEngineSelection selection, string engineRoot)
{
    public const string ServerExe = "llama-server.exe";

    /// <summary>The llama-server to start, or null when none is set up.</summary>
    public string? ActiveServerPath()
    {
        if (!string.IsNullOrWhiteSpace(selection.ExternalServerPath))
            return File.Exists(selection.ExternalServerPath) ? selection.ExternalServerPath : null;
        return selection.ActiveBuild is { } build ? FindServer(Path.Combine(engineRoot, build)) : null;
    }

    public static string? FindOnPath(string? pathVariable) =>
        (pathVariable ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => Path.Combine(folder.Trim('"'), ServerExe))
            .FirstOrDefault(File.Exists);

    public async Task InstallAsync(EngineBuild build, CudaSelection cuda,
                                   IProgress<DownloadProgress>? progress, CancellationToken ct)
    {
        var downloads = Path.Combine(engineRoot, "downloads");
        var zips = new List<string>();
        foreach (var name in cuda.Assets)
        {
            var asset = build.Assets.First(a => a.Name == name);
            var zip = Path.Combine(downloads, asset.Name);
            await downloader.DownloadAsync(asset.Url, zip, asset.Size, asset.Sha256, progress, ct);
            zips.Add(zip);
        }

        var target = Path.Combine(engineRoot, build.Build);
        var temp = target + ".tmp";
        await Task.Run(() => Extract(zips, temp), ct);

        if (Directory.Exists(target)) Directory.Delete(target, recursive: true); // reinstall of the same build
        Directory.Move(temp, target);

        var previous = selection.ActiveBuild == build.Build ? selection.PreviousBuild : selection.ActiveBuild;
        selection.SetBuilds(build.Build, previous);
        selection.SetExternalServer(null);
        foreach (var zip in zips) File.Delete(zip);
    }

    /// <summary>Swaps back to the build that was active before.</summary>
    public void Rollback()
    {
        if (selection.PreviousBuild is not { } previous || FindServer(Path.Combine(engineRoot, previous)) is null)
            throw new InvalidOperationException("There is no previous build to go back to.");
        selection.SetBuilds(previous, selection.ActiveBuild);
    }

    /// <summary>The same installation by hand, for the setup page.</summary>
    public string ManualCommands(EngineBuild build, CudaSelection cuda)
    {
        var folder = Path.Combine(engineRoot, build.Build);
        var lines = new List<string> { "# either: winget install llama.cpp", "# or the build the app would install:" };
        foreach (var asset in cuda.Assets.Select(n => build.Assets.First(a => a.Name == n)))
        {
            lines.Add($"Invoke-WebRequest '{asset.Url}' -OutFile \"$env:TEMP\\{asset.Name}\"");
            lines.Add($"Expand-Archive \"$env:TEMP\\{asset.Name}\" -DestinationPath '{folder}' -Force");
        }
        return string.Join(Environment.NewLine, lines);
    }

    private static void Extract(IReadOnlyList<string> zips, string temp)
    {
        if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true);
        ZipFile.ExtractToDirectory(zips[0], temp);
        var server = FindServer(temp)
                     ?? throw new InvalidDataException($"{Path.GetFileName(zips[0])} contains no {ServerExe}.");
        // The CUDA runtime DLLs must sit next to llama-server.exe.
        foreach (var zip in zips.Skip(1))
            ZipFile.ExtractToDirectory(zip, Path.GetDirectoryName(server)!, overwriteFiles: true);
    }

    private static string? FindServer(string folder) =>
        Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, ServerExe, SearchOption.AllDirectories).FirstOrDefault()
            : null;
}
