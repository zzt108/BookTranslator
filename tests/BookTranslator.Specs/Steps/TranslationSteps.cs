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

    // An escaped line break in a table cell arrives as a real one, so the argument may span lines.
    [When(@"the model response ([\s\S]*) is cleaned")]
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

    private string _finishReason = "";

    [Given("the model server sends a response that ends with {}")]
    public void GivenFinishReason(TextArg reason) => _finishReason = reason.Value!;

    [When("the chunk is requested from the model server")]
    public async Task WhenRequestedFromServer()
    {
        var body = $$$"""{"choices":[{"finish_reason":"{{{_finishReason}}}","message":{"content":"Half a"}}]}""";
        var client = new LlmClient(new StubFactory(body), () => new Uri("http://127.0.0.1:8080/"));
        try { await client.ChatAsync([], new RequestSettings(0.3, false, PromptStrategyKind.ChatTranslator), CancellationToken.None); }
        catch (ResponseCutOffException ex) { _error = ex; }
    }

    [Then("the response is rejected as cut off")]
    public void ThenCutOff() => _error!.Message.Should().Contain("cut off");

    private sealed class StubFactory(string body) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new StubHttp(_ => StubHttp.Text(body)));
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
