using System.Globalization;
using BookTranslator.Core.Versioning;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class VersionSteps
{
    private IReadOnlyList<string> _markers = [];
    private string? _commitDate;
    private DateTime _buildTime = Utc("2000-01-01 00:00");
    private string? _sha = "abc1234";
    private AppVersion? _version;

    [Given("the version markers {}")]
    public void GivenMarkers(ListArg names) => _markers = names.Items;

    [Given("the last commit date {}")]
    public void GivenCommitDate(TextArg date) => _commitDate = date.Value;

    [Given("the build time {}")]
    public void GivenBuildTime(TextArg time) => _buildTime = Utc(time.Value!);

    [Given("the commit sha {}")]
    public void GivenSha(TextArg sha) => _sha = sha.Value;

    [When("the version is computed")]
    public void WhenComputed() => _version = AppVersion.From(1, _markers, _commitDate, _buildTime, _sha);

    [Then("the version text is {}")]
    public void ThenText(TextArg text) => _version!.Text.Should().Be(text.Value);

    [Then("the short version is {}")]
    public void ThenShortText(TextArg text) => _version!.ShortText.Should().Be(text.Value);

    [Then("the file version is {}")]
    public void ThenFileVersion(TextArg version) => _version!.FileVersion.Should().Be(version.Value);

    [Then("the feature number is {int}")]
    public void ThenFeature(int feature) => _version!.Feature.Should().Be(feature);

    [Then("the commit sha is {}")]
    public void ThenSha(TextArg sha) => _version!.Sha.Should().Be(sha.Value);

    private static DateTime Utc(string value) => DateTime.ParseExact(value, ["yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss"],
        CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
