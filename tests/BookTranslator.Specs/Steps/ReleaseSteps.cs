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

    [Given("the latest release {} names the build {}")]
    public void GivenRelease(TextArg stable, TextArg tag) => (_stable, _tag) = (stable.Value!, tag.Value);

    [Given("the latest release {} has no build tag file")]
    public void GivenReleaseWithoutTag(TextArg stable) => (_stable, _tag) = (stable.Value!, null);

    [When("the llama.cpp build is resolved")]
    public async Task WhenResolved()
    {
        using var client = new HttpClient(new StubHttp(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/releases/latest"))
                return StubHttp.Text(Release(_stable, _tag is null ? [] : ["nightly-tag.txt"]));
            if (path.EndsWith("/nightly-tag.txt")) return StubHttp.Text(_tag + "\n");
            return StubHttp.Text(Release(_tag!, [$"llama-{_tag}-bin-win-cpu-x64.zip"]));
        }));
        try { _build = await new LlamaReleaseResolver(client).ResolveAsync(CancellationToken.None); }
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

    [When("a variant is chosen for a driver with CUDA {} from the CUDA builds {}")]
    public void WhenChosen(TextArg driver, ListArg builds)
    {
        var assets = builds.Items.SelectMany(v => new[]
        {
            $"llama-b1-bin-win-cuda-{v}-x64.zip", $"cudart-llama-bin-win-cuda-{v}-x64.zip",
        }).Append("llama-b1-bin-win-cpu-x64.zip");
        _selection = CudaVariantSelector.Select(driver.Value is null ? null : Version.Parse(driver.Value), assets);
    }

    [Then("the chosen variant is {}")]
    public void ThenVariant(TextArg variant) => _selection!.Variant.Should().Be(variant.Value);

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
