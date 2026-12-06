using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using BookTranslator.Core.Downloads;
using BookTranslator.Core.Engine;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class DownloadSteps(TempFolder temp)
{
    private byte[] _content = [];
    private bool _ranges = true;
    private bool _rangeNotSatisfiable;
    private int? _sends;
    private string? _sha;
    private StubHttp? _http;
    private DownloadException? _error;
    private long? _free;
    private string? _modelPath;
    private InvalidOperationException? _refusal;

    private string Target => temp.File("model.gguf");
    private string Part => Target + ResumableDownloader.PartExtension;

    [Given("a remote file of {int} bytes")]
    public void GivenRemote(int length) => _content = Enumerable.Range(0, length).Select(i => (byte)(i % 251)).ToArray();

    [Given("{int} bytes are already downloaded")]
    public void GivenPart(int length) => File.WriteAllBytes(Part, _content[..length]);

    [Given("the server ignores range requests")]
    public void GivenNoRanges() => _ranges = false;

    [Given("the server answers 416 to a range request")]
    public void GivenRangeNotSatisfiable() => _rangeNotSatisfiable = true;

    [Given("the server sends only {int} bytes")]
    public void GivenShort(int length) => _sends = length;

    [Given("the expected checksum is wrong")]
    public void GivenWrongChecksum() => _sha = new string('0', 64);

    [Given("only {int} bytes are free on the disk")]
    public void GivenFree(int bytes) => _free = bytes;

    [Then("the download is refused and nothing is requested")]
    public void ThenNotStarted()
    {
        _error!.Message.Should().StartWith("Not enough disk space");
        _http!.Requests.Should().BeEmpty();
        File.Exists(Target).Should().BeFalse();
    }

    [When("the model path is resolved for the file {} of the repository {}")]
    public void WhenResolved(TextArg file, TextArg repo)
    {
        try { _modelPath = ModelPaths.Resolve(new ModelRef(repo.Value, file.Value, null), temp.File("models")); }
        catch (InvalidOperationException ex) { _refusal = ex; }
    }

    [Then("the model path is {}")]
    public void ThenModelPath(TextArg path) => _modelPath.Should().Be(temp.File(path.Value!));

    [Then("the model name is refused")]
    public void ThenNameRefused() => _refusal.Should().NotBeNull();

    [When("the file is downloaded")]
    public async Task WhenDownloaded()
    {
        _http = new StubHttp(request =>
        {
            if (_rangeNotSatisfiable && request.Headers.Range is not null)
                return new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable);
            var from = _ranges ? (int?)request.Headers.Range?.Ranges.Single().From : null;
            var body = _content[(from ?? 0)..(_sends ?? _content.Length)];
            var response = new HttpResponseMessage(from is null ? HttpStatusCode.OK : HttpStatusCode.PartialContent)
            {
                Content = new ByteArrayContent(body),
            };
            if (from is int start)
                response.Content.Headers.ContentRange = new ContentRangeHeaderValue(start, _content.Length - 1, _content.Length);
            return response;
        });
        using var client = new HttpClient(_http, disposeHandler: false);
        try
        {
            await new ResumableDownloader(client, _ => _free).DownloadAsync(new Uri("https://example.test/model.gguf"),
                Target, _content.Length, _sha ?? Convert.ToHexStringLower(SHA256.HashData(_content)), null,
                CancellationToken.None);
        }
        catch (DownloadException ex) { _error = ex; }
    }

    [Then("the request asked for the range {}")]
    public void ThenRange(TextArg range) => _http!.Requests.Single().Headers.Range!.ToString().Should().Be(range.Value);

    [Then("the downloaded file is complete")]
    public void ThenComplete()
    {
        _error.Should().BeNull();
        File.ReadAllBytes(Target).Should().Equal(_content);
        File.Exists(Part).Should().BeFalse();
    }

    [Then("the download fails and the partial file is {word}")]
    public void ThenFails(string fate)
    {
        _error.Should().NotBeNull();
        File.Exists(Target).Should().BeFalse();
        File.Exists(Part).Should().Be(fate switch
        {
            "kept" => true,
            "deleted" => false,
            _ => throw new FormatException($"Expected kept or deleted, but was <{fate}>."),
        });
    }
}
