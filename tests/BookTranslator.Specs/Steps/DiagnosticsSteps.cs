using System.Globalization;
using BookTranslator.Core.Translation;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class DiagnosticsSteps(TempFolder temp)
{
    private RejectedAnswer? _answer;
    private string? _name;

    private string Folder => temp.File("rejected");

    // An escaped line break arrives as a real one, so the arguments may span lines.
    [Given(@"^a rejected answer of chunk (\d+) batch (\d+) attempt (\d+) with the reason (""[^""]*""), asked (""[\s\S]*"") and answered (""[\s\S]*"")$")]
    public void GivenAnswer(int chapter, int batch, int attempt, TextArg reason, LinesArg asked, LinesArg answer) =>
        _answer = new RejectedAnswer(new ChunkId(chapter, batch), attempt, RetryPolicy.Attempts, reason.Value!,
            asked.Value, answer.Value);

    [When("the rejected answer file of {} is named at {}, in a full run")]
    public void WhenNamed(TextArg project, TextArg time) =>
        _name = RejectedAnswerFile.Name(project.Value!, false, _answer!, At(time));

    [When("the rejected answer file of {} is named at {}, in a trial")]
    public void WhenNamedInTrial(TextArg project, TextArg time) =>
        _name = RejectedAnswerFile.Name(project.Value!, true, _answer!, At(time));

    [Then("the file is named {}")]
    public void ThenNamed(TextArg name) => _name.Should().Be(name.Value);

    [Given("the rejected answers folder is a file")]
    public void GivenFolderIsFile() => File.WriteAllText(Folder, "");

    [When("the rejected answer of {} is saved at {}")]
    public void WhenSaved(TextArg project, TextArg time) =>
        _name = RejectedAnswerFile.Write(Folder, project.Value!, false, _answer!, At(time));

    [Then(@"^the saved file holds (""[\s\S]*"")$")]
    public void ThenHolds(LinesArg content) =>
        File.ReadAllText(Path.Combine(Folder, _name!)).Should().Be(content.Value);

    [Then("no file name is returned")]
    public void ThenNoName() => _name.Should().BeNull();

    [Given("the rejected answers folder holds {} written on {}, {} written on {} and {} written on {}")]
    public void GivenFiles(TextArg first, TextArg firstDay, TextArg second, TextArg secondDay,
                           TextArg third, TextArg thirdDay)
    {
        Directory.CreateDirectory(Folder);
        foreach (var (name, day) in new[] { (first, firstDay), (second, secondDay), (third, thirdDay) })
        {
            var path = Path.Combine(Folder, name.Value!);
            File.WriteAllText(path, "x");
            File.SetLastWriteTime(path, Day(day));
        }
    }

    [When("the rejected answers are pruned on {}")]
    public void WhenPruned(TextArg today) => RejectedAnswerFile.Prune(Folder, Day(today));

    [Then("the rejected answers folder holds {}")]
    public void ThenFolderHolds(ListArg names) =>
        Directory.GetFiles(Folder).Select(Path.GetFileName).Should().BeEquivalentTo(names.Items);

    [Then("there is no rejected answers folder")]
    public void ThenNoFolder() => Directory.Exists(Folder).Should().BeFalse();

    private static DateTime Day(TextArg day) =>
        DateTime.ParseExact(day.Value!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateTimeOffset At(TextArg time) =>
        new(DateTime.ParseExact(time.Value!, "yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture), TimeSpan.Zero);
}
