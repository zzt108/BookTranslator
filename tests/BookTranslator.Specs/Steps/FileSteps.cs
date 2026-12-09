using System.Text;
using BookTranslator.Core;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class FileSteps(TempFolder temp)
{
    private FileStream? _held;
    private Exception? _error;
    private string? _text;

    /// <summary>The handle must be gone before the scenario's temporary folder is deleted.</summary>
    [AfterScenario]
    public void ReleaseHeldFile() => _held?.Dispose();

    [Given("the file {} holds {}")]
    public void GivenFileHolds(TextArg name, TextArg content) =>
        File.WriteAllText(temp.File(name.Value!), content.Value);

    /// <summary>A foreign lock. It relies on Windows file sharing: a handle without <see cref="FileShare.Delete"/> blocks a rename.</summary>
    [Given("the file {} begins with a UTF-8 BOM, then the text {}")]
    public void GivenFileWithBom(TextArg name, TextArg content) =>
        File.WriteAllBytes(temp.File(name.Value!), [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(content.Value!)]);

    [Given("the app is reading the file {string}")]
    public void GivenAppReading(string name) => _held = AtomicFile.OpenRead(temp.File(name));

    [Given("the app is reading the file {string} for {int} ms")]
    public void GivenAppReadingFor(string name, int milliseconds)
    {
        GivenAppReading(name);
        var held = _held;
        _ = Task.Delay(milliseconds).ContinueWith(_ => held!.Dispose(), TaskScheduler.Default);
    }

    [Given("the file {} is open in another program with the share {string}")]
    public void GivenOpenWithShare(TextArg name, string share) =>
        _held = new FileStream(temp.File(name.Value!), FileMode.Open, FileAccess.Read, Enum.Parse<FileShare>(share));

    [Given("the file {} is open in another program with the share {string} for {int} ms")]
    public void GivenOpenWithShareFor(TextArg name, string share, int milliseconds)
    {
        GivenOpenWithShare(name, share);
        var held = _held;
        _ = Task.Delay(milliseconds).ContinueWith(_ => held!.Dispose(), TaskScheduler.Default);
    }

    [When("{} is written to the file {}")]
    public void WhenWritten(TextArg content, TextArg name)
    {
        try { AtomicFile.WriteAllText(temp.File(name.Value!), content.Value!); }
        catch (Exception exception) { _error = exception; }
    }

    [When("the file {} is read")]
    public void WhenRead(TextArg name) => _text = AtomicFile.ReadAllText(temp.File(name.Value!));

    [Then("the text read is {}")]
    public void ThenTextRead(TextArg text) => _text.Should().Be(text.Value);

    /// <summary>Opens for writing the way an editor would, then renames: both fail if the app's read shared only <see cref="FileShare.Read"/>.</summary>
    [Then("another program can write and rename the file {}")]
    public void ThenAnotherProgramCanWriteAndRename(TextArg name)
    {
        var path = temp.File(name.Value!);
        using (new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { }
        var renamed = path + ".renamed";
        File.Move(path, renamed);
        File.Exists(renamed).Should().BeTrue();
    }

    [Then("the write fails with a lock error")]
    public void ThenLockError() => _error.Should().Match(e => e is IOException || e is UnauthorizedAccessException);

    [Then("no half-written file is left")]
    public void ThenNoHalfWrittenFile() =>
        Directory.GetFiles(temp.Path, "*" + AtomicFile.TempExtension).Should().BeEmpty();
}
