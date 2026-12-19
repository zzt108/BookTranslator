using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using BookTranslator.Core;
using BookTranslator.Core.Books;
using BookTranslator.Core.Projects;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Reqnroll;
using SpecCatalog;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class ProjectSteps(TempFolder temp, ListedProjects listed)
{
    private Exception? _refusal;

    private readonly FakeTimeProvider _clock = new();
    private FileProjectStore Store => TestStores.Projects(temp, Recycler, _clock);
    private RecordingFolderRecycler? _recyclerOrNull;
    private RecordingFolderRecycler Recycler => _recyclerOrNull ??= new(temp.File("recycle-bin"));
    private FileStream? _open;

    [Given("the file {} was uploaded")]
    [When("the file {} is uploaded")]
    public async Task WhenUploaded(TextArg fileName)
    {
        try
        {
            await Store.CreateAsync(fileName.Value!, new MemoryStream(BookBytes(fileName.Value!, "a book")),
                CancellationToken.None);
        }
        catch (NotSupportedException ex) { _refusal = ex; }
    }

    [When("the file {} is uploaded with the content {}")]
    public async Task WhenUploadedText(TextArg fileName, LinesArg content)
    {
        try
        {
            await Store.CreateAsync(fileName.Value!, new MemoryStream(Encoding.UTF8.GetBytes(content.Value)),
                CancellationToken.None);
        }
        catch (NotSupportedException ex) { _refusal = ex; }
    }

    [When("the file {} is uploaded with the bytes {}")]
    public async Task WhenUploadedBytes(TextArg fileName, TextArg hex)
    {
        try
        {
            await Store.CreateAsync(fileName.Value!,
                new MemoryStream(Convert.FromHexString(hex.Value!.Replace(" ", ""))), CancellationToken.None);
        }
        catch (NotSupportedException ex) { _refusal = ex; }
    }

    [Then("the book of the project {} reads {}")]
    public void ThenBookReads(TextArg slug, ListArg paragraphs)
    {
        var project = Store.Load(slug.Value!)!;
        BookReader.Read(Store.PathsFor(slug.Value!).Source(project.SourceFile), project.PdfPagesPerChapter,
                TextRules.For(project.From))
            .Chapters.SelectMany(c => c.Paragraphs).Should().Equal(paragraphs.Items);
    }

    [When("the book {} without text is uploaded")]
    public async Task WhenUploadedWithoutText(TextArg fileName)
    {
        try
        {
            await Store.CreateAsync(fileName.Value!, new MemoryStream(BookBytes(fileName.Value!, "")),
                CancellationToken.None);
        }
        catch (NotSupportedException ex) { _refusal = ex; }
    }

    [Then("the project {} has chunks of {int} words")]
    public void ThenChunkSize(TextArg slug, int words) => Store.Load(slug.Value!)!.ChunkWords.Should().Be(words);

    private ReceivedBook? _pending;
    private IReadOnlyList<TranslationProject> _alreadyIn = [];

    private ProjectService? _service;

    private ProjectService Service => _service ??=
        new(Store, new FakeProfileStore(() => []), new FakeProjectJobs(), NullLogger<ProjectService>.Instance);

    [Given("the book {} with content {word} was uploaded")]
    [When("the book {} with content {word} is uploaded")]
    public async Task WhenUploadedWithContent(TextArg fileName, string content)
    {
        var result = await Service.UploadAsync(fileName.Value!,
            new MemoryStream(BookBytes(fileName.Value!, Content(content))), CancellationToken.None);
        _pending = (result as Duplicate)?.Book;
        _lastReceived = _pending ?? _lastReceived;
        _alreadyIn = (result as Duplicate)?.Existing ?? [];
    }

    /// <summary>The last received book, kept after a discard so a late "create another anyway" can be tried.</summary>
    private ReceivedBook? _lastReceived;

    [When("another project is asked for")]
    public void WhenAnotherAskedFor()
    {
        try { Service.CreateAnyway(_lastReceived!); }
        catch (IOException ex) { _refusal = ex; }
        _pending = null;
    }

    [Then("there is no folder {}")]
    public void ThenNoFolder(TextArg name) => Directory.Exists(temp.File("projects", name.Value!)).Should().BeFalse();

    [When("the upload is discarded")]
    public void WhenDiscarded()
    {
        Service.Discard(_pending!);
        _pending = null;
    }

    [Then("the book is already in the projects {}")]
    public void ThenAlreadyIn(ListArg slugs) => _alreadyIn.Select(p => p.Slug).Should().Equal(slugs.Items);

    [Given("the project {} was made before this feature")]
    public void GivenMadeBefore(TextArg slug)
    {
        var path = Store.PathsFor(slug.Value!).ProjectJson;
        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        json.Remove("sourceSha256").Should().BeTrue();
        json.Remove("createdAt").Should().BeTrue(); // recorded after the hash: "before this feature" means neither is there
        File.WriteAllText(path, json.ToJsonString());
    }

    [Then("the project {} records the content {word}")]
    public void ThenRecords(TextArg slug, string content) =>
        Store.Load(slug.Value!)!.SourceSha256.Should()
            .Be(Convert.ToHexStringLower(SHA256.HashData(Epub(Content(content)))));

    private static string Content(string letter) => "content " + letter;

    /// <summary>A real book holding the text, so the upload check lets it in; other kinds get plain bytes.</summary>
    private static byte[] BookBytes(string fileName, string text) =>
        Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".epub" => Epub(text),
            ".pdf" => Pdf(text),
            ".docx" => Docx(text),
            // A text file without text still has bytes: an empty one is refused for being empty.
            ".md" => Encoding.UTF8.GetBytes(text.Length > 0 ? text : "![cover](cover.png)"),
            ".txt" => Encoding.UTF8.GetBytes(text.Length > 0 ? text : "   "),
            _ => Encoding.UTF8.GetBytes(text),
        };

    /// <summary>The same text gives the same bytes: the entry dates are fixed.</summary>
    private static byte[] Epub(string text)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "META-INF/container.xml",
                "<container><rootfiles><rootfile full-path=\"content.opf\"/></rootfiles></container>");
            Add(zip, "content.opf",
                "<package><manifest><item id=\"c\" href=\"c.xhtml\"/></manifest>" +
                "<spine><itemref idref=\"c\"/></spine></package>");
            Add(zip, "c.xhtml", $"<html><body><p>{text}</p></body></html>");
        }
        return stream.ToArray();
    }

    private static byte[] Docx(string text)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            Add(zip, "word/document.xml",
                "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">"
                + $"<w:body><w:p><w:r><w:t>{text}</w:t></w:r></w:p></w:body></w:document>");
        return stream.ToArray();
    }

    private static void Add(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name);
        entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    private static byte[] Pdf(string text)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(PageSize.A4).AddText(text, 12, new PdfPoint(25, 700), font);
        return builder.Build();
    }

    [Given("a file of the project {} is open")]
    public void GivenFileOpen(TextArg slug)
    {
        var project = Store.Load(slug.Value!)!;
        _open = new FileStream(Store.PathsFor(slug.Value!).Source(project.SourceFile),
            FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    [AfterScenario]
    public void CloseOpenFile() => _open?.Dispose();

    [Given("a folder {} is in the way")]
    public void GivenFolderInTheWay(TextArg name) => Directory.CreateDirectory(temp.File("projects", name.Value!));

    /// <summary>A precondition must not fail silently: a refused delete fails the scenario here.</summary>
    [Given("the project {} was deleted")]
    public void GivenDeleted(TextArg slug) => Store.Delete(slug.Value!);

    [When("the project {} is deleted")]
    public void WhenDeleted(TextArg slug)
    {
        try { Store.Delete(slug.Value!); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException) { _refusal = ex; }
    }

    [Then("the folder {} went to the Recycle Bin")]
    public void ThenRecycled(TextArg slug) =>
        Recycler.Recycled.Should().Equal(temp.File("projects", slug.Value!));

    [Then("the delete is refused and nothing went to the Recycle Bin")]
    public void ThenDeleteRefused()
    {
        _refusal.Should().NotBeNull();
        Recycler.Recycled.Should().BeEmpty();
    }

    [Then("the refusal names {}")]
    public void ThenRefusalNames(TextArg name) => _refusal!.Message.Should().Contain(name.Value!);

    [Then("the project {} is complete")]
    public void ThenComplete(TextArg slug)
    {
        var paths = Store.PathsFor(slug.Value!);
        File.Exists(paths.ProjectJson).Should().BeTrue();
        File.Exists(paths.Source(Store.Load(slug.Value!)!.SourceFile)).Should().BeTrue();
    }

    [Then("the project {} keeps the book as {}")]
    public void ThenStoredAs(TextArg slug, TextArg stored)
    {
        Store.Load(slug.Value!)!.SourceFile.Should().Be(stored.Value);
        Directory.GetFiles(Store.PathsFor(slug.Value!).SourceFolder).Select(Path.GetFileName)
            .Should().Equal(stored.Value);
    }

    [Then("the upload is refused and there is no project")]
    public void ThenUploadRefused()
    {
        _refusal.Should().NotBeNull();
        Store.List().Should().BeEmpty();
    }

    [Then("nothing is left in the temporary place")]
    public void ThenNothingIncoming()
    {
        var incoming = temp.File("projects", ".incoming");
        (Directory.Exists(incoming) ? Directory.GetFileSystemEntries(incoming) : []).Should().BeEmpty();
    }

    [Given("a book was left in the temporary place by an earlier run")]
    public void GivenLeftover()
    {
        var folder = Directory.CreateDirectory(temp.File("projects", ".incoming", Guid.NewGuid().ToString("N"))).FullName;
        var file = Path.Combine(folder, "left.epub");
        File.WriteAllBytes(file, [1, 2, 3]);
        File.SetAttributes(file, FileAttributes.ReadOnly); // as a synced folder can leave it
    }

    [When("the leftovers are cleared")]
    public void WhenCleared() => Store.ClearReceived();

    [Then("the projects are {}")]
    public void ThenProjectsAre(ListArg slugs) => Store.List().Select(p => p.Slug).Should().Equal(slugs.Items);

    [Given("the project folder {} is copied to {}")]
    public void GivenCopied(TextArg from, TextArg to)
    {
        var source = temp.File("projects", from.Value!);
        var target = temp.File("projects", to.Value!);
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    [When("the project {} is loaded")]
    public void WhenLoaded(TextArg slug) => _slug = Store.Load(slug.Value!)!.Slug;

    private readonly HashSet<string> _existing = [];
    private string _slug = "";

    [Given("the existing projects {}")]
    public void GivenExisting(ListArg slugs) => _existing.UnionWith(slugs.Items);

    [When("a project name is made for the file {}")]
    public void WhenSlugMade(TextArg fileName) => _slug = ProjectSlug.Create(fileName.Value!, _existing.Contains);

    [When("a project name is made for the title {}")]
    public void WhenSlugMadeForTitle(TextArg title) => _slug = ProjectSlug.FromText(title.Value!, _existing.Contains);

    [Then("the project name is {}")]
    public void ThenSlugIs(TextArg expected) => _slug.Should().Be(expected.Value);

    // Time cells are quoted "2026-12-09 10:00", UTC implied (the format of the queue's `the time is`).
    private static DateTimeOffset At(string value) =>
        new(DateTime.ParseExact(value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), TimeSpan.Zero);

    /// <summary>Not <c>the time is</c>: that phrase belongs to <c>QueueSteps</c> and its own clock.</summary>
    [Given("the clock shows {}")]
    public void GivenClock(TextArg time) => _clock.SetUtcNow(At(time.Value!));

    /// <summary>Windows only, as the app: the creation time of a folder cannot be set on every file system.</summary>
    [Given("the folder of the project {} was created at {}")]
    public void GivenFolderTime(TextArg slug, TextArg time) =>
        Directory.SetCreationTimeUtc(Store.PathsFor(slug.Value!).Root, At(time.Value!).UtcDateTime);

    /// <summary>The save path of <c>ProjectService</c>; the title step of <c>MetadataSteps</c> uses another store.</summary>
    [When("the translated title of the project {} is saved as {}")]
    public void WhenTitleSaved(TextArg slug, TextArg title) =>
        new ProjectMetadata(Store).SaveTitle(slug.Value!, title.Value);

    [Then("the project {} was created at {}")]
    public void ThenCreatedAt(TextArg slug, TextArg time) =>
        ShouldBeUtc(Store.Load(slug.Value!)!.CreatedAt, time);

    [Then("the project file of {} has no creation time")]
    public void ThenNoCreationTime(TextArg slug) =>
        ProjectFile(slug).ContainsKey("createdAt").Should().BeFalse();

    [Then("the project file of {} holds the creation time {}")]
    public void ThenFileHoldsCreationTime(TextArg slug, TextArg time) =>
        ShouldBeUtc(ProjectFile(slug)["createdAt"]!.GetValue<DateTimeOffset>(), time);

    // DateTimeOffset equality compares instants only; the offset is checked apart, since creation times are always UTC.
    private static void ShouldBeUtc(DateTimeOffset? actual, TextArg expected)
    {
        actual.Should().Be(At(expected.Value!));
        actual!.Value.Offset.Should().Be(TimeSpan.Zero);
    }

    private JsonObject ProjectFile(TextArg slug) =>
        JsonNode.Parse(File.ReadAllText(Store.PathsFor(slug.Value!).ProjectJson))!.AsObject();

    // Reversed: the store already lists by title, then slug; Apply must not rely on that order, or its tie-break goes untested.
    private IEnumerable<TranslationProject> StoreListReversed() => Store.List().Reverse();

    [When("the projects are sorted by {word} {word}")]
    public void WhenSorted(ProjectSortKey key, string direction)
    {
        var descending = direction switch
        {
            "ascending" => false,
            "descending" => true,
            _ => throw new ArgumentException($"Unknown sort direction '{direction}'; use ascending or descending.", nameof(direction)),
        };
        listed.Shown = ProjectListView.Apply(StoreListReversed(), new ProjectSort(key, descending), null);
    }

    // One quoted text or (null) only: the tag filter phrases ("by the tags ...", "by untagged ...") start the same way.
    [When(@"^the projects are filtered by (""[^""]*""|\(null\))$")]
    public void WhenFiltered(TextArg filter) =>
        listed.Shown = ProjectListView.Apply(StoreListReversed(), ProjectSort.Default, filter.Value);

    [Then("the list shows {}")]
    public void ThenListShows(ListArg slugs) => listed.Shown.Select(p => p.Slug).Should().Equal(slugs.Items);
}
