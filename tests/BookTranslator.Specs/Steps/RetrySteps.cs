using BookTranslator.Core.Engine;
using BookTranslator.Core.Translation;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class RetrySteps(RunContext context) : IDisposable
{
    private readonly FakeLlmClient _llm = context.Llm; // shared, so the same phrases script a run's model
    private readonly SkippingTimeProvider _time = new();
    private readonly CancellationTokenSource _cancel = new();
    private int _retries;
    private string? _result;
    private Exception? _error;

    [Given("the model fails with {}")]
    public void GivenFails(TextArg message) =>
        _llm.Behaviours.Enqueue(() => throw new HttpRequestException(message.Value));

    [Given("the model's answer is cut off")]
    public void GivenCutOff() => _llm.Behaviours.Enqueue(() => throw new ResponseCutOffException());

    /// <summary>Several chunks in a row fail only after many answers; one line each would drown the scenario.</summary>
    [Given("the model's answer is cut off {int} times")]
    public void GivenCutOffTimes(int times)
    {
        for (int i = 0; i < times; i++) GivenCutOff();
    }

    [Given("the model answers {}")]
    public void GivenAnswers(TextArg text) => _llm.Behaviours.Enqueue(() => new LlmResult(text.Value!, 1, null));

    [Given("the job is cancelled during the call")]
    public void GivenCancelled() => _llm.Behaviours.Enqueue(() =>
    {
        _cancel.Cancel();
        throw new OperationCanceledException(_cancel.Token);
    });

    [When("the chunk is requested with retries")]
    public async Task WhenRequested()
    {
        var settings = new RequestSettings(0.3, false, PromptStrategyKind.ChatTranslator);
        try
        {
            var result = await new RetryPolicy(_time).ExecuteAsync(
                ct => _llm.ChatAsync([], settings, null, ct), (_, _) => _retries++, _cancel.Token);
            _result = result.Text;
        }
        catch (Exception ex) { _error = ex; }
    }

    [Then("the result is {} after {int} retries and {int} seconds of waiting")]
    public void ThenResult(TextArg expected, int retries, int seconds)
    {
        _error.Should().BeNull();
        _result.Should().Be(expected.Value);
        _retries.Should().Be(retries);
        _time.Waited.Should().Be(TimeSpan.FromSeconds(seconds));
    }

    [Then("the request fails with {} after {int} calls")]
    public void ThenFails(TextArg message, int calls)
    {
        _error!.Message.Should().Be(message.Value);
        _llm.Calls.Should().HaveCount(calls);
    }

    [Then("{int} seconds were waited between the attempts")]
    public void ThenWaited(int seconds) => _time.Waited.Should().Be(TimeSpan.FromSeconds(seconds));

    [Then("the request is cancelled after {int} call")]
    public void ThenCancelled(int calls)
    {
        _error.Should().BeAssignableTo<OperationCanceledException>();
        _llm.Calls.Should().HaveCount(calls);
        _retries.Should().Be(0);
    }

    public void Dispose() => _cancel.Dispose();
}
