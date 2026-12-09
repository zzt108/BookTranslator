using System.Globalization;
using BookTranslator.Core.Translation;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class QueueSteps(TempFolder temp)
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(1);

    private TranslationQueue _queue = new();
    private DateTimeOffset _now = new(2026, 12, 7, 12, 0, 0, Offset);
    private QueueAddResult? _added;
    private string? _note;

    private string QueuePath => temp.File("queue.json");

    [Given("an empty queue")]
    public void GivenEmpty() => _queue = new TranslationQueue();

    [Given("a queue with {}")]
    public void GivenQueue(ListArg slugs)
    {
        foreach (var slug in slugs.Items) _queue.Add(slug);
    }

    [Given("the queue has started {}")]
    public void GivenStarted(TextArg slug) => ThenStarts(slug);

    [When("{} is added to the queue")]
    public void WhenAdded(TextArg slug) => _added = _queue.Add(slug.Value!);

    [When("{} succeeds")]
    public void WhenSucceeds(TextArg slug) => _queue.Succeeded(slug.Value!);

    [When("{} is moved up")]
    public void WhenMovedUp(TextArg slug) => _queue.MoveUp(slug.Value!);

    [Given("{} has failed")]
    public void GivenFailed(TextArg slug) => _queue.Failed(slug.Value!, "It broke.");

    [Given("{} has failed with {}")]
    [When("{} fails with {}")]
    public void WhenFails(TextArg slug, TextArg message) => _queue.Failed(slug.Value!, message.Value!);

    [When("{} is retried")]
    public void WhenRetried(TextArg slug) => _queue.Retry(slug.Value!);

    [Then("{} is {} with {}")]
    public void ThenState(TextArg slug, QueueEntryState state, TextArg message) =>
        _queue.Entries.Single(e => e.Slug == slug.Value).Should().Be(new QueueEntry(slug.Value!, state, message.Value));

    [Given("the queue is paused")]
    public void GivenPaused() => _queue.Pause();

    [When("{} is paused")]
    public void WhenPaused(TextArg slug) => _queue.Interrupted(slug.Value!, pause: true);

    [When("{} is interrupted by a yield")]
    public void WhenYielded(TextArg slug) => _queue.Interrupted(slug.Value!, pause: false);

    [When("the queue is resumed")]
    public void WhenResumed() => _queue.Resume();

    [When("{} is removed from the queue")]
    public void WhenRemoved(TextArg slug) => _queue.Remove(slug.Value!);

    [Then("the queue is paused")]
    public void ThenPaused() => _queue.Paused.Should().BeTrue();

    [Then("the queue is not paused")]
    public void ThenNotPaused() => _queue.Paused.Should().BeFalse();

    [Then("the next step starts {}")]
    public void ThenStarts(TextArg slug) => _queue.Next(_now).Should().Be(new QueueStep.Start(slug.Value!));

    [Then("the next step is idle")]
    public void ThenIdle() => _queue.Next(_now).Should().Be(new QueueStep.Idle());

    [Then("the queue lists {}")]
    public void ThenLists(ListArg slugs) => _queue.Entries.Select(e => e.Slug).Should().Equal(slugs.Items);

    [Given("the queue is scheduled for {}")]
    [When("the queue is scheduled for {}")]
    public void Scheduled(TextArg at) => _queue.Schedule(At(at.Value!));

    [Given("the time is {}")]
    public void GivenTime(TextArg now) => _now = At(now.Value!);

    [Then("the next step waits until {}")]
    public void ThenWaits(TextArg at) => _queue.Next(_now).Should().Be(new QueueStep.WaitUntil(At(at.Value!)));

    [Then("no start time is left")]
    public void ThenNoStartTime() => _queue.StartAt.Should().BeNull();

    [When("the queue is saved and loaded")]
    public void WhenSavedAndLoaded()
    {
        QueueFile.Save(QueuePath, _queue);
        WhenLoaded();
    }

    [Given("the queue file holds {}")]
    public void GivenFile(TextArg content) => File.WriteAllText(QueuePath, content.Value);

    [When("the queue file is loaded")]
    public void WhenLoaded() => (_queue, _note) = QueueFile.Load(QueuePath, _now);

    [Then("the file {} holds {}")]
    public void ThenFileHolds(TextArg name, TextArg content) =>
        File.ReadAllText(temp.File(name.Value!)).Should().Be(content.Value);

    [Then("there is no load note")]
    public void ThenNoNote() => _note.Should().BeNull();

    [Then("the load note contains {}")]
    public void ThenNote(TextArg text) => _note.Should().Contain(text.Value);

    private static DateTimeOffset At(string value) =>
        new(DateTime.ParseExact(value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), Offset);

    [Then("the add result is {}")]
    public void ThenAddResult(QueueAddResult result) => _added.Should().Be(result);
}
