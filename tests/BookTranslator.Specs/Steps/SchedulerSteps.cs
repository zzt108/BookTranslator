using System.Globalization;
using BookTranslator.Core.Translation;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class SchedulerSteps
{
    private const string Format = "yyyy-MM-dd HH:mm";
    private DateTimeOffset _start;

    [When("a start at {} is scheduled at {}")]
    public void WhenScheduled(TextArg at, TextArg now)
    {
        var local = DateTime.ParseExact(now.Value!, Format, CultureInfo.InvariantCulture);
        _start = RunScheduler.NextStart(TimeOnly.Parse(at.Value!, CultureInfo.InvariantCulture),
            new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local)));
    }

    [Then("the run starts on {}")]
    public void ThenStarts(TextArg expected) =>
        _start.ToString(Format, CultureInfo.InvariantCulture).Should().Be(expected.Value);
}
