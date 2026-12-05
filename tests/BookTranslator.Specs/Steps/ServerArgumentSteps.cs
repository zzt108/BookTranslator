using BookTranslator.Core.Engine;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class ServerArgumentSteps
{
    private ModelProfile _profile = BuiltInProfiles.All.Single(p => p.Id == BuiltInProfiles.QwenId);
    private IReadOnlyList<string> _arguments = [];

    [Given("the profile has no CPU MoE layers")]
    public void GivenNoMoe() => _profile = _profile with { Server = _profile.Server with { CpuMoeLayers = null } };

    [Given("the profile has the extra arguments {}")]
    public void GivenExtra(TextArg extra) =>
        _profile = _profile with { Server = _profile.Server with { ExtraArgs = extra.Value } };

    [When("the server arguments are built for the model {} and port {int}")]
    public void WhenBuilt(TextArg model, int port) => _arguments = ServerArguments.Build(_profile, model.Value!, port);

    [Then("the server arguments are {}")]
    public void ThenArgumentsAre(TextArg expected) => string.Join(' ', _arguments).Should().Be(expected.Value);

    [Then("the server arguments do not contain {}")]
    public void ThenNotContain(TextArg argument) => _arguments.Should().NotContain(argument.Value!);

    [Then("the last server arguments are {}")]
    public void ThenLastAre(ListArg expected) =>
        _arguments.TakeLast(expected.Items.Count).Should().Equal(expected.Items);
}
