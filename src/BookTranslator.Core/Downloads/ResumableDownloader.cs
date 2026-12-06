using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace BookTranslator.Core.Downloads;

public enum DownloadPhase { Downloading, Verifying }

public sealed record DownloadProgress(string File, long Done, long? Total, DownloadPhase Phase);

public sealed class DownloadException(string message) : Exception(message);

/// <summary>Downloads into <c>target.part</c>, resumes after an interruption, verifies, then renames.</summary>
public sealed class ResumableDownloader(HttpClient http, Func<string, long?>? freeSpace = null)
{
    public const string PartExtension = ".part";
    private const int BufferSize = 1 << 20;
    private static readonly TimeSpan StallTimeout = TimeSpan.FromMinutes(2);

    private readonly Func<string, long?> _freeSpace = freeSpace ?? FreeSpaceOfDrive;

    public async Task DownloadAsync(Uri url, string target, long? size, string? sha256,
                                    IProgress<DownloadProgress>? progress, CancellationToken ct)
    {
        var name = Path.GetFileName(target);
        if (File.Exists(target) && size is not null && new FileInfo(target).Length == size) return;

        var part = target + PartExtension;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
        long have = File.Exists(part) ? new FileInfo(part).Length : 0;
        if (have > size)
        {
            File.Delete(part);
            have = 0;
        }

        if (size is null || have < size)
        {
            CheckDiskSpace(target, size, have);
            await FetchAsync(url, part, name, size, have, progress, ct);
        }

        long length = new FileInfo(part).Length;
        if (size is not null && length != size)
        {
            if (length > size) File.Delete(part); // cannot be resumed
            throw new DownloadException($"{name}: received {length} of {size} bytes. Start the download again to resume.");
        }

        if (!string.IsNullOrEmpty(sha256))
        {
            var actual = await HashAsync(part, name, progress, ct);
            if (!actual.Equals(sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(part);
                throw new DownloadException($"{name}: checksum mismatch, the downloaded file was deleted.");
            }
        }

        File.Move(part, target, overwrite: true);
    }

    private async Task FetchAsync(Uri url, string part, string name, long? size, long have,
                                  IProgress<DownloadProgress>? progress, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (have > 0) request.Headers.Range = new RangeHeaderValue(have, null);

        using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
        stall.CancelAfter(StallTimeout);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stall.Token);
            if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && have > 0)
            {
                File.Delete(part);
                await FetchAsync(url, part, name, size, 0, progress, ct);
                return;
            }
            response.EnsureSuccessStatusCode();

            // 200 to a range request means the server sends the whole file: start over.
            bool append = response.StatusCode == HttpStatusCode.PartialContent;
            if (append && response.Content.Headers.ContentRange?.From is long from && from != have)
                throw new DownloadException($"{name}: the server resumed at the wrong position.");
            long done = append ? have : 0;

            await using var source = await response.Content.ReadAsStreamAsync(stall.Token);
            await using var file = new FileStream(part, append ? FileMode.Append : FileMode.Create, FileAccess.Write);
            var buffer = new byte[BufferSize];
            int read;
            while ((read = await source.ReadAsync(buffer, stall.Token)) > 0)
            {
                await file.WriteAsync(buffer.AsMemory(0, read), ct);
                done += read;
                progress?.Report(new DownloadProgress(name, done, size, DownloadPhase.Downloading));
                stall.CancelAfter(StallTimeout);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new DownloadException($"{name}: the server stopped sending. Start the download again to resume.");
        }
    }

    private void CheckDiskSpace(string target, long? size, long have)
    {
        if (size is not long total || _freeSpace(target) is not long free) return;
        long needed = total - have + total / 10;
        if (free < needed)
            throw new DownloadException(
                $"Not enough disk space: {needed / 1_000_000_000.0:F1} GB needed, {free / 1_000_000_000.0:F1} GB free.");
    }

    private static async Task<string> HashAsync(string path, string name, IProgress<DownloadProgress>? progress,
                                                CancellationToken ct)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var file = File.OpenRead(path);
        var buffer = new byte[BufferSize];
        long done = 0;
        int read;
        while ((read = await file.ReadAsync(buffer, ct)) > 0)
        {
            hash.AppendData(buffer, 0, read);
            done += read;
            progress?.Report(new DownloadProgress(name, done, file.Length, DownloadPhase.Verifying));
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static long? FreeSpaceOfDrive(string path)
    {
        try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))!).AvailableFreeSpace; }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return null; // e.g. a network share: let the download itself fail
        }
    }
}
