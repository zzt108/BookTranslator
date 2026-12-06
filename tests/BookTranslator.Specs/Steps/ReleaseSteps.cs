using System.Net;
using System.Text.Json;
using BookTranslator.Core.Engine;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class ReleaseSteps
{
    private string _stable = "";
    private string? _tag;
    private EngineBuild? _build;
    private ReleaseResolutionException? _error;
    private CudaSelection? _selection;
    private readonly SkippingTimeProvider _time = new();
    private bool _silent;
    private IReadOnlyList<string> _noRuntime = [];

    [Given("the latest release {} names the build {}")]
    public void GivenRelease(TextArg stable, TextArg tag) => (_stable, _tag) = (stable.Value!, tag.Value);

    [Given("the latest release {} has no build tag file")]
    public void GivenReleaseWithoutTag(TextArg stable) => (_stable, _tag) = (stable.Value!, null);

    [Given("the release server does not answer")]
    public void GivenSilent() => _silent = true;

    [Then("{int} seconds were waited for the answer")]
    public void ThenWaited(int seconds) => _time.Waited.Should().Be(TimeSpan.FromSeconds(seconds));

    [When("the llama.cpp build is resolved")]
    public async Task WhenResolved()
    {
        using var client = new HttpClient(_silent ? new SilentHttp() : new StubHttp(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/releases/latest"))
                return StubHttp.Text(Release(_stable, _tag is null ? [] : ["nightly-tag.txt"]));
            if (path.EndsWith("/nightly-tag.txt")) return StubHttp.Text(_tag + "\n");
            if (path.EndsWith($"/releases/tags/{_tag}"))
                return StubHttp.Text(Release(_tag!, [$"llama-{_tag}-bin-win-cpu-x64.zip"]));
            return StubHttp.Text("", HttpStatusCode.NotFound);
        }));
        // The skipping clock would fire the time limit of an answered request too, so only the silent server gets it.
        var resolver = new LlamaReleaseResolver(client, _silent ? _time : null);
        try { _build = await resolver.ResolveAsync(CancellationToken.None); }
        catch (ReleaseResolutionException ex) { _error = ex; }
    }

    [Then("the build is {} with the asset {}")]
    public void ThenBuild(TextArg build, TextArg asset)
    {
        _build!.Build.Should().Be(build.Value);
        _build.Assets.Should().ContainSingle(a => a.Name == asset.Value);
    }

    [Then("the resolution fails with {}")]
    public void ThenFails(TextArg message) => _error!.Message.Should().Be(message.Value);

    [Given("the release has no CUDA runtime zip for {}")]
    public void GivenNoRuntime(ListArg versions) => _noRuntime = versions.Items;

    [When("a variant is chosen for a driver with CUDA {} from the CUDA builds {}")]
    public void WhenChosen(TextArg driver, ListArg builds)
    {
        var assets = builds.Items.Select(v => $"llama-b1-bin-win-cuda-{v}-x64.zip")
            .Concat(builds.Items.Except(_noRuntime).Select(v => $"cudart-llama-bin-win-cuda-{v}-x64.zip"))
            .Append("llama-b1-bin-win-cpu-x64.zip");
        _selection = CudaVariantSelector.Select(driver.Value is null ? null : Version.Parse(driver.Value), assets);
    }

    [Then("the chosen variant is {}")]
    public void ThenVariant(TextArg variant) => _selection!.Variant.Should().Be(variant.Value);

    [Then("the chosen assets are {}")]
    public void ThenAssets(ListArg assets) => _selection!.Assets.Should().Equal(assets.Items);

    private static string Release(string tag, string[] assets) => JsonSerializer.Serialize(new
    {
        tag_name = tag,
        assets = assets.Select(name => new
        {
            name,
            browser_download_url = $"https://example.test/{name}",
            size = 1,
        }),
    });
}
