using System.Text.Json;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Translation;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class TranslationSteps(RunContext context)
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

    private string _requestBody = "";

    [When("the chunk is requested from the model server")]
    public Task WhenRequestedFromServer() => RequestAsync(null);

    [When("the chunk is requested from the model server with a limit of {int}")]
    public Task WhenRequestedWithLimit(int limit) => RequestAsync(limit);

    [Then("the request to the model server allows at most {int} tokens")]
    public void ThenBodyAllows(int limit)
    {
        using var body = JsonDocument.Parse(_requestBody);
        body.RootElement.GetProperty("max_tokens").GetInt32().Should().Be(limit);
    }

    [Then("the request body does not hold {}")]
    public void ThenBodyLacks(TextArg text) => _requestBody.Should().NotBeEmpty().And.NotContain(text.Value);

    private async Task RequestAsync(int? limit)
    {
        var body = $$$"""{"choices":[{"finish_reason":"{{{_finishReason}}}","message":{"content":"Half a"}}]}""";
        var client = new LlmClient(new StubFactory(request =>
        {
            // The client disposes the content after the call, so it is read while the server has it.
            _requestBody = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return StubHttp.Text(body);
        }), () => new Uri("http://127.0.0.1:8080/"));
        try
        {
            await client.ChatAsync([], new RequestSettings(0.3, false, PromptStrategyKind.ChatTranslator), limit,
                CancellationToken.None);
        }
        catch (ResponseCutOffException ex) { _error = ex; }
    }

    [Then("the response is rejected as cut off")]
    public void ThenCutOff() => _error!.Message.Should().Contain("cut off");

    private sealed class StubFactory(Func<HttpRequestMessage, HttpResponseMessage> respond) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new StubHttp(respond));
    }

    [Given("the profile has thinking on")]
    public void GivenThinking() => context.Profile =
        context.Profile with { Request = context.Profile.Request with { DisableThinking = false } };

    [Then("the output limit for a text of {int} characters is {int}")]
    public void ThenOutputLimit(int characters, int limit) => LimitFor(characters).Should().Be(limit);

    [Then("the output limit for a text of {int} Latin and {int} Chinese characters is {int}")]
    public void ThenMixedOutputLimit(int latin, int chinese, int limit) =>
        OutputLimit.For(new string('x', latin) + new string('道', chinese), context.Profile.Request).Should().Be(limit);

    [Then("there is no output limit for a text of {int} characters")]
    public void ThenNoOutputLimit(int characters) => LimitFor(characters).Should().BeNull();

    private int? LimitFor(int characters) => OutputLimit.For(new string('x', characters), context.Profile.Request);

    [Then("the response is rejected as empty")]
    public void ThenRejected() => _error.Should().BeOfType<EmptyResponseException>();

    [When("a source of {int} paragraphs gets a response of {int} paragraphs")]
    public void WhenCounted(int source, int response) => _warning = ParagraphCountCheck.Check(source, response);

    [When("the footnote marks of {} are compared with {}")]
    public void WhenMarksCompared(LinesArg source, LinesArg translation) =>
        _warning = FootnoteMarkCheck.Check(source.Value, translation.Value);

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
