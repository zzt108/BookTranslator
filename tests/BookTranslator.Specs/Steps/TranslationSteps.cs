using BookTranslator.Core.Engine;
using BookTranslator.Core.Translation;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class TranslationSteps
{
    private IReadOnlyList<string> _paragraphs = [];
    private Exception? _error;
    private string? _warning;
    private string? _glossary;
    private IReadOnlyList<ChatMessage> _messages = [];

    [When("the model response {} is cleaned")]
    public void WhenCleaned(LinesArg response)
    {
        try { _paragraphs = ResponseCleaner.Clean(response.Value); }
        catch (EmptyResponseException ex) { _error = ex; }
    }

    [Then("the translated paragraphs are {}")]
    public void ThenParagraphsAre(ListArg expected)
    {
        _error.Should().BeNull();
        _paragraphs.Should().Equal(expected.Items);
    }

    [Then("the response is rejected as empty")]
    public void ThenRejected() => _error.Should().BeOfType<EmptyResponseException>();

    [When("a source of {int} paragraphs gets a response of {int} paragraphs")]
    public void WhenCounted(int source, int response) => _warning = ParagraphCountCheck.Check(source, response);

    [Then("the chunk warning is {}")]
    public void ThenWarningIs(TextArg expected) => _warning.Should().Be(expected.Value);

    [Given("the glossary line {}")]
    public void GivenGlossary(TextArg line) => _glossary = line.Value;

    [When("the {word} prompt is built for the target language {}")]
    public void WhenPromptBuilt(string kind, TextArg language) =>
        _messages = PromptStrategies.For(Enum.Parse<PromptStrategyKind>(kind))
            .Build(new TranslationRequest("Hello.", null, "English", language.Value!, _glossary));

    [Then("the message roles are {}")]
    public void ThenRolesAre(ListArg roles) => _messages.Select(m => m.Role).Should().Equal(roles.Items);

    [Then("the {word} message contains {}")]
    public void ThenMessageContains(string role, TextArg text) =>
        _messages.Single(m => m.Role == role).Content.Should().Contain(text.Value);

    [Then("the {word} message does not contain {}")]
    public void ThenMessageLacks(string role, TextArg text) =>
        _messages.Single(m => m.Role == role).Content.Should().NotContain(text.Value);
}
