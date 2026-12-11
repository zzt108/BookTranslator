using System.Globalization;
using BookTranslator.Core.Status;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class TraySteps
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(1);
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, Offset);

    private TrayJob? _job;
    private TrayEngine _engine = TrayEngine.Off;
    private TrayOutcome? _last;
    private string? _tooltip;
    private TrayQueue? _queue;
    private string? _version;

    [Given("the app version is {}")]
    public void GivenVersion(TextArg version) => _version = version.Value;

    [Given("a job for {} in phase {}")]
    public void GivenJob(TitleArg title, TrayJobPhase phase) =>
        _job = new TrayJob(title.Value!, phase, null, null, null);

    [Then("the tooltip has {int} characters")]
    public void ThenLength(int length) => _tooltip!.Length.Should().Be(length);

    /// <summary>" / " in the expected text stands for a line break.</summary>
    [Then("the tooltip starts with {}")]
    public void ThenStartsWith(TextArg start) => _tooltip.Should().StartWith(start.Value!.Replace(" / ", "\n"));

    [Then("the tooltip ends with {}")]
    public void ThenEndsWith(TextArg end) => _tooltip.Should().EndWith(end.Value);

    [Given("the queue has {int} waiting books and starts at {}")]
    public void GivenScheduledQueue(int waiting, TextArg start) =>
        _queue = new TrayQueue(waiting, false, At(start.Value!));

    [Given("the queue has {int} waiting books and is paused")]
    public void GivenPausedQueue(int waiting) => _queue = new TrayQueue(waiting, true, null);

    [Given("the queue has {int} waiting books and is not held")]
    public void GivenFreeQueue(int waiting) => _queue = new TrayQueue(waiting, false, null);

    [Given("it has translated {int} of {int} chunks with {} left")]
    public void GivenProgress(int completed, int total, TextArg remaining) =>
        _job = _job! with
        {
            Completed = completed,
            Total = total,
            Remaining = remaining.Value is null ? null : Duration(remaining.Value),
        };

    /// <summary>New input of the rule: the instant the run expects to be done; the tooltip shows it instead of a duration.</summary>
    [Given("it will be done at {}")]
    public void GivenFinish(TextArg finish) => _job = _job! with { Finish = At(finish.Value!) };

    [Given("the engine state is {}")]
    public void GivenEngine(TrayEngine engine) => _engine = engine;

    [Given("the last job for {} {word} at {}")]
    public void GivenLastJob(TitleArg title, string outcome, TextArg finished)
    {
        var (succeeded, cancelled) = outcome switch
        {
            "succeeded" => (true, false),
            "cancelled" => (false, true),
            "failed" => (false, false),
            _ => throw new FormatException($"Unknown outcome <{outcome}>."),
        };
        _last = new TrayOutcome(title.Value!, succeeded, cancelled, At(finished.Value!));
    }

    [When("the tooltip is composed")]
    public void WhenComposed() => _tooltip = TrayStatus.Compose(new TrayStatusInput(_job, _engine, _last, Now, _queue, _version));

    /// <summary>" / " in the expected text stands for a line break.</summary>
    [Then("the tooltip lines are {}")]
    public void ThenLines(TextArg expected) => _tooltip.Should().Be(expected.Value!.Replace(" / ", "\n"));

    private static DateTimeOffset At(string value) =>
        new(DateTime.ParseExact(value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), Offset);

    /// <summary>Hours may exceed 23, which <see cref="TimeSpan.Parse(string)"/> does not accept.</summary>
    private static TimeSpan Duration(string value)
    {
        var parts = value.Split(':').Select(p => int.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        return new TimeSpan(parts[0], parts[1], parts[2]);
    }
}
