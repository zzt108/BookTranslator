using BookTranslator.Core.Translation;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class RefusalSteps(Refusal refusal)
{
    [Then("the request is refused with {}")]
    public void ThenRefused(TextArg message)
    {
        refusal.Last.Should().NotBeNull();
        refusal.Last!.Message.Should().Be(message.Value);
    }

    [Then("the request is refused for the changed settings {}")]
    public void ThenRefusedForChangedSettings(ListArg changed)
    {
        refusal.Last.Should().BeOfType<SettingsDriftException>();
        ((SettingsDriftException)refusal.Last!).Changed.Should().Equal(changed.Items);
    }
}
