using System.Text.Json;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.Downloads;

public sealed record RemoteFile(string Path, long Size, string? Sha256, Uri Url);

/// <summary>One model variant: a single .gguf, or all parts of a split one.</summary>
public sealed record ModelFileGroup(string Name, IReadOnlyList<RemoteFile> Parts, long TotalSize);

public sealed partial class HuggingFaceCatalog(HttpClient http, TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private const string Host = "https://huggingface.co";

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]*/[A-Za-z0-9][A-Za-z0-9._-]*$")]
    private static partial Regex RepoName();

    [GeneratedRegex(@"-\d{5}-of-\d{5}$")]
    private static partial Regex SplitSuffix();

    public async Task<IReadOnlyList<ModelFileGroup>> ListGgufAsync(string repo, CancellationToken ct)
    {
        if (!RepoName().IsMatch(repo)) throw new ArgumentException($"Not a repository name: {repo}", nameof(repo));

        var files = new List<RemoteFile>();
        Uri? page = new($"{Host}/api/models/{repo}/tree/main?recursive=true");
        while (page is not null)
        {
            using var response = await GetAsync(repo, page, ct);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            files.AddRange(json.RootElement.EnumerateArray()
                .Where(e => e.GetProperty("type").GetString() == "file")
                .Select(e => ToFile(repo, e)));
            page = NextPage(response);
        }

        return files
            .Where(f => f.Path.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase))
            .Where(f => !FileName(f.Path).StartsWith("mmproj", StringComparison.OrdinalIgnoreCase))
            .GroupBy(f => GroupName(f.Path))
            .Select(g => new ModelFileGroup(FileName(g.Key),
                g.OrderBy(f => f.Path, StringComparer.Ordinal).ToList(), g.Sum(f => f.Size)))
            .OrderBy(g => g.TotalSize)
            .ToList();
    }

    private async Task<HttpResponseMessage> GetAsync(string repo, Uri page, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, page);
        try
        {
            return await ApiRequest.SendAsync(http, request, _time, ct);
        }
        catch (TimeoutException ex)
        {
            throw new DownloadException($"Cannot list the files of {repo}: {ex.Message}");
        }
    }

    public static Uri FileUrl(string repo, string path) =>
        new($"{Host}/{repo}/resolve/main/{string.Join('/', path.Split('/').Select(Uri.EscapeDataString))}");

    private static RemoteFile ToFile(string repo, JsonElement entry)
    {
        var path = entry.GetProperty("path").GetString()!;
        var size = entry.GetProperty("size").GetInt64();
        string? sha = null;
        if (entry.TryGetProperty("lfs", out var lfs))
        {
            size = lfs.GetProperty("size").GetInt64();
            sha = lfs.GetProperty("oid").GetString();
        }
        return new RemoteFile(path, size, sha, FileUrl(repo, path));
    }

    private static string GroupName(string path) => SplitSuffix().Replace(path[..^".gguf".Length], "");

    private static string FileName(string path) => path[(path.LastIndexOf('/') + 1)..];

    /// <summary>Large trees are paged: <c>Link: &lt;url&gt;; rel="next"</c>.</summary>
    private static Uri? NextPage(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Link", out var links)) return null;
        var match = Regex.Match(string.Join(",", links), @"<([^>]+)>;\s*rel=""next""");
        return match.Success && match.Groups[1].Value.StartsWith(Host + "/", StringComparison.Ordinal)
            ? new Uri(match.Groups[1].Value)
            : null;
    }
}
