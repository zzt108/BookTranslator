using BookTranslator.Core.Engine;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class DiagnosisSteps
{
    private EngineFailure? _failure;

    [When("a server with {} CPU MoE layers and context {int} stops with the log {}")]
    public void WhenStops(TextArg moe, int context, TextArg log)
    {
        var profile = new ModelProfile("p", "P", new ModelRef(null, null, "m.gguf"),
            new ServerSettings(99, moe.Value is null ? null : int.Parse(moe.Value), context, false, null),
            new RequestSettings(0.3, false, PromptStrategyKind.ChatTranslator), false);
        _failure = FailureDiagnosis.Diagnose(1, [log.Value!], profile);
    }

    [Then("the failure is {word} with the suggestion {}")]
    public void ThenFailure(string kind, TextArg suggestion)
    {
        _failure!.Kind.Should().Be(Enum.Parse<EngineFailureKind>(kind));
        _failure.Suggestion.Should().Be(suggestion.Value);
    }
}
