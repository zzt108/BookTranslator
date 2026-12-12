using System.Globalization;
using BookTranslator.Core.Books;
using BookTranslator.Core.Projects;
using BookTranslator.Core.StringTables;
using BookTranslator.Core.StringTables.Rdr2;
using BookTranslator.Core.Translation;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class StringTableSteps(TempFolder temp, RunContext context)
{
    private IStringTableFormat? _format;
    private InvalidStringTableException? _refusal;
    private StringTableDocument? _read;

    [When("the string table file {} is read")]
    public void WhenRead(LinesArg content)
    {
        var path = temp.File("table.xml");
        File.WriteAllText(path, content.Value);
        try
        {
            var format = StringTableFormats.Detect(path);
            _read = format.Read(path);
            _format = format;
        }
        catch (InvalidStringTableException ex) { _refusal = ex; }
    }

    [Then("the string table is read as {}")]
    public void ThenReadAs(TextArg name)
    {
        _refusal.Should().BeNull();
        _format!.Name.Should().Be(name.Value);
    }

    [Then("the string table entries are {}")]
    public void ThenEntries(ListArg entries) =>
        _read!.Units.Select(u => $"{u.Id}={u.Text}").Should().Equal(entries.Items);

    private string _written = "";

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    [When("the fixture {} is read and written back unchanged")]
    public void WhenRoundTrip(TextArg name) => Rewrite(Fixture(name.Value!), unit => unit.Text);

    [When("an RDR2 table with the text {} is written")]
    public void WhenTextWritten(TextArg text)
    {
        var path = temp.File("one.xml");
        File.WriteAllText(path, "<StringTable><String id='0x1'>x</String></StringTable>");
        Rewrite(path, _ => text.Value!);
    }

    private void Rewrite(string source, Func<StringUnit, string> textFor)
    {
        var format = StringTableFormats.Detect(source);
        _written = temp.File("written.xml");
        format.Write(_written, format.Read(source), textFor);
    }

    [Then("the written file is byte for byte the fixture {}")]
    public void ThenSameBytes(TextArg name) =>
        File.ReadAllBytes(_written).Should().Equal(File.ReadAllBytes(Fixture(name.Value!)));

    [Then("the written file contains {}")]
    public void ThenWrittenContains(TextArg text) => File.ReadAllText(_written).Should().Contain(text.Value);

    private static readonly TokenRules Rdr2Tokens = new Rdr2StringTableFormat().Tokens;
    private IReadOnlyList<string> _tokens = [];
    private TokenFindings? _findings;

    [When("the RDR2 tokens of {} are listed")]
    public void WhenTokensListed(TextArg text) =>
        _tokens = Rdr2Tokens.Token.Matches(text.Value!).Select(m => m.Value).ToList();

    [Then("the structural tokens are {} and the formatting tokens are {}")]
    public void ThenTokens(ListArg structural, ListArg formatting)
    {
        _tokens.Where(Rdr2Tokens.IsStructural).Should().Equal(structural.Items);
        _tokens.Where(t => !Rdr2Tokens.IsStructural(t)).Should().Equal(formatting.Items);
    }

    [When("the translation {} of {} is checked for tokens")]
    public void WhenChecked(TextArg translation, TextArg source) =>
        _findings = TokenCheck.Check(Rdr2Tokens, source.Value!, translation.Value!);

    [Then("the token failure is {}")]
    public void ThenFailure(TextArg failure) => _findings!.Failure.Should().Be(failure.Value);

    [Then("the token warning is {}")]
    public void ThenWarning(TextArg warning) => _findings!.Warning.Should().Be(warning.Value);

    private readonly List<StringUnit> _units = [];
    private IReadOnlyList<StringBatch> _batches = [];

    private void Add(string text) => _units.Add(new StringUnit($"0x{_units.Count + 1}", text));

    private static string Words(int count, string word) => string.Join(' ', Enumerable.Repeat(word, count));

    [Given("the string table texts {}")]
    public void GivenTexts(ListArg texts)
    {
        foreach (var text in texts.Items) Add(text);
    }

    [Given("{int} different string table texts of {int} words")]
    public void GivenDifferent(int count, int words)
    {
        for (int i = 0; i < count; i++) Add(Words(words, $"w{i}"));
    }

    [Given("string table texts of {} words")]
    public void GivenOfWords(ListArg words)
    {
        foreach (var (count, i) in words.Items.Select((n, i) => (int.Parse(n, CultureInfo.InvariantCulture), i)))
            Add(Words(count, $"w{i}"));
    }

    [When("the batches are planned with {int} words")]
    public void WhenPlanned(int words) => _batches = StringBatcher.Plan(_units, Rdr2Tokens, words, TextRules.Spaced);

    [When("the batches of {} texts are planned with {int} words")]
    public void WhenPlannedIn(TextArg language, int words) =>
        _batches = StringBatcher.Plan(_units, Rdr2Tokens, words, TextRules.For(language.Value!));

    [Then("the texts to translate are {}")]
    public void ThenToTranslate(ListArg texts) => _batches.SelectMany(b => b.Texts).Should().Equal(texts.Items);

    [Then("the batch sizes are {}")]
    public void ThenSizes(ListArg sizes) =>
        _batches.Select(b => b.Texts.Count.ToString(CultureInfo.InvariantCulture)).Should().Equal(sizes.Items);

    [Then("the oversized batches are {}")]
    public void ThenOversized(ListArg numbers) =>
        _batches.Select((b, i) => (b, i)).Where(x => x.b.IsOversized)
            .Select(x => (x.i + 1).ToString(CultureInfo.InvariantCulture)).Should().Equal(numbers.Items);

    private List<string> _suspects = [];

    [When("the translations {} of the string table texts {} are checked")]
    public void WhenSuspectsChecked(ListArg translations, ListArg texts) =>
        CheckSuspects(translations, texts, TextRules.Spaced);

    [When("the translations {} of the texts {} in {} are checked")]
    public void WhenSuspectsCheckedIn(ListArg translations, ListArg texts, TextArg language) =>
        CheckSuspects(translations, texts, TextRules.For(language.Value!));

    private void CheckSuspects(ListArg translations, ListArg texts, TextRules sourceRules) => _suspects = SuspectLines
        .Check(Rdr2Tokens, texts.Items, translations.Items, sourceRules)
        .Select((reason, i) => reason is null ? null : $"line {i + 1}: {reason}")
        .OfType<string>().ToList();

    private string? _checkRefusal;

    [When("the stored translation is checked")]
    public void WhenStoredChecked()
    {
        var source = (ILineRepairer)TranslationSources.Load(context.Project, context.Paths);
        try
        {
            _suspects = Find(source)
                .Select(s => $"{s.Chunk} line {s.Line}: {s.Reason}" +
                             (s.Accepted ? ", accepted" : s.KeptBefore ? ", translation failed" : ""))
                .ToList();
        }
        catch (InvalidOperationException ex) { _checkRefusal = ex.Message; }
    }

    private IReadOnlyList<string> _via = [];

    [When("the lines translated via a supporting source are listed")]
    public void WhenViaListed()
    {
        var source = (ILineRepairer)TranslationSources.Load(context.Project, context.Paths);
        try
        {
            _via = source.FindTranslatedVia(new ChunkStore(context.Paths.Chunks), RunManifest.Load(context.Paths)?.Warnings ?? [])
                .Select(v => $"{v.Chunk} line {v.Line}: {v.Language}, {v.File}")
                .ToList();
        }
        catch (InvalidOperationException ex) { _checkRefusal = ex.Message; }
    }

    [Then("the lines translated via a supporting source are {}")]
    public void ThenViaListed(ListArg lines) => _via.Should().Equal(lines.Items);

    private IReadOnlyList<SuspectLine> Find(ILineRepairer source) => source
        .FindSuspects(new ChunkStore(context.Paths.Chunks), RunManifest.Load(context.Paths)?.Warnings ?? []);

    private SuspectLine Listed(int batch, int line) =>
        Find((ILineRepairer)TranslationSources.Load(context.Project, context.Paths))
            .Single(s => s.Chunk == new ChunkId(1, batch) && s.Line == line);

    private string? _acceptRefusal;

    [When("suspect line {int} of batch {int} is accepted")]
    public void WhenAccepted(int line, int batch)
    {
        var suspect = Listed(batch, line);
        try { AcceptedLines.Accept(context.Paths, suspect.Source, suspect.Translation); }
        catch (InvalidOperationException ex) { _acceptRefusal = ex.Message; }
    }

    [When("the acceptance of line {int} of batch {int} is taken back")]
    public void WhenAcceptanceTakenBack(int line, int batch) =>
        AcceptedLines.Undo(context.Paths, Listed(batch, line).Source);

    [Given("the accepted lines file holds {}")]
    public void GivenAcceptedFile(LinesArg text) => File.WriteAllText(context.Paths.AcceptedJson, text.Value);

    [Then("the acceptance is refused with {}")]
    public void ThenAcceptRefused(TextArg reason) => _acceptRefusal.Should().Contain(reason.Value);

    [Then("the accepted lines file is still {}")]
    public void ThenAcceptedFile(LinesArg text) => File.ReadAllText(context.Paths.AcceptedJson).Should().Be(text.Value);

    private string? _lineRefusal;

    [When("line {int} of batch {int} is saved as {}")]
    public void WhenLineSaved(int line, int batch, LinesArg text)
    {
        try
        {
            TranslationSources.SaveLine(TranslationSources.Load(context.Project, context.Paths), context.Paths,
                new ChunkId(1, batch), line, text.Value);
        }
        catch (InvalidOperationException ex) { _lineRefusal = ex.Message; }
    }

    /// <summary>Through <c>ProjectService</c>, which loads the stored project and its source itself.</summary>
    [When("line {int} of batch {int} is saved on the project page as {}")]
    public async Task WhenLineSavedOnPage(int line, int batch, LinesArg text)
    {
        var store = context.StoreProject();
        var service = new ProjectService(store, new FakeProfileStore(() => []), new FakeProjectJobs(),
            NullLogger<ProjectService>.Instance);
        await service.SaveLineAsync(Path.GetFileName(context.Paths.Root), new ChunkId(1, batch), line, text.Value);
    }

    [Then("the line is refused with {}")]
    public void ThenLineRefused(TextArg reason) => _lineRefusal.Should().Contain(reason.Value);

    [Then("the check is refused with {}")]
    public void ThenCheckRefused(TextArg reason) => _checkRefusal.Should().Contain(reason.Value);

    [Given("batch {int} has the stored warning {}")]
    public void GivenStoredWarning(int number, TextArg warning)
    {
        var run = RunManifest.Load(context.Paths)!;
        run.Warnings[new ChunkId(1, number).ToString()] = warning.Value!;
        run.Save(context.Paths);
    }

    [Then("the suspect lines are {}")]
    public void ThenSuspects(ListArg lines) => _suspects.Should().Equal(lines.Items);

    private IReadOnlyList<string> _numbered = [];
    private Exception? _badAnswer;

    // An escaped line break in a table cell arrives as a real one, so the argument may span lines.
    [When(@"the response ([\s\S]*) is read as (\d+) numbered lines")]
    public void WhenParsed(LinesArg response, int count)
    {
        try { _numbered = NumberedLines.Parse(response.Value, count); }
        catch (Exception ex) when (ex is NumberedLinesException or EmptyResponseException) { _badAnswer = ex; }
    }

    private SalvagedLines? _salvaged;

    [When(@"the response ([\s\S]*) is salvaged as (\d+) numbered lines")]
    public void WhenSalvaged(LinesArg response, int count) => _salvaged = NumberedLines.Salvage(response.Value, count);

    private (string Text, int Closed) _closed;

    [When(@"the bent prefixes of ([\s\S]*) are closed for (\d+) lines")]
    public void WhenBentClosed(LinesArg response, int count) => _closed =
        NumberedLines.CloseBentPrefixes(response.Value, count, new Rdr2StringTableFormat().Tokens.Token);

    [Then(@"the closed answer is ([\s\S]*) with (\d+) closed")]
    public void ThenClosed(LinesArg text, int closed) => _closed.Should().Be((text.Value, closed));

    private (string Text, int Repaired) _repaired;

    [When(@"the tokens of ([\s\S]*) are repaired against ([\s\S]*)")]
    public void WhenTokensRepaired(LinesArg answer, LinesArg source) =>
        _repaired = new Rdr2StringTableFormat().RepairTokens(source.Value, answer.Value);

    [Then(@"the repaired answer is ([\s\S]*) with (\d+) repaired")]
    public void ThenRepaired(LinesArg text, int repaired) => _repaired.Should().Be((text.Value, repaired));

    [Then("the kept lines are {}")]
    public void ThenKept(ListArg lines) => (_salvaged?.Texts ?? [])
        .Select((text, i) => text is null ? null : $"{i + 1}: {text}").OfType<string>().Should().Equal(lines.Items);

    [Then("the salvage reason is {}")]
    public void ThenSalvageReason(TextArg reason) => (_salvaged?.Reason).Should().Be(reason.Value);

    [Then("the numbered texts are {}")]
    public void ThenNumbered(ListArg texts)
    {
        _badAnswer.Should().BeNull();
        _numbered.Should().Equal(texts.Items);
    }

    [Then("the response is refused with {}")]
    public void ThenBadAnswer(TextArg reason) => _badAnswer!.Message.Should().Contain(reason.Value!);

    [Then("the refusal reads {}")]
    public void ThenRefusalReads(TextArg reason) => _badAnswer!.Message.Should().Be(reason.Value);

    private IReadOnlyList<ChatMessage> _messages = [];

    [When("the string table request is built for {} with the glossary {}")]
    public void WhenRequestBuilt(ListArg texts, TextArg glossary) => _messages = StringTablePrompt.Build(
        "English", "Hungarian", new Rdr2StringTableFormat().PromptNotes, glossary.Value, NumberedLines.Format(texts.Items));

    [Then("the system message holds {}")]
    public void ThenSystemHolds(ListArg parts)
    {
        var system = _messages.Single(m => m.Role == "system").Content;
        foreach (var part in parts.Items) system.Should().Contain(part);
    }

    [Then("the user message is {}")]
    public void ThenUserIs(LinesArg text) =>
        _messages.Single(m => m.Role == "user").Content.Should().Be(text.Value);

    /// <summary>The model translates every numbered line it is asked for, unless a scenario says otherwise.</summary>
    [Given("a string table project with the texts {}")]
    public void GivenProject(ListArg texts) =>
        GivenEntries(new ListArg(texts.Items.Select((text, i) => $"0x{i + 1}={text}").ToList()));

    [Given("a string table project with texts of {} words")]
    public void GivenProjectOfWords(ListArg words) => GivenProject(new ListArg(words.Items
        .Select((n, i) => Words(int.Parse(n, CultureInfo.InvariantCulture), $"w{i}")).ToList()));

    [Given("a string table project with the entries {}")]
    public void GivenEntries(ListArg entries)
    {
        context.Project = context.Project with { SourceFile = "English Translation.xml", ChunkWords = 300 };
        // laid out as a stored project, so that the store can add supporting sources to it
        context.Paths = new ProjectPaths(temp.File("projects", context.Project.Slug));
        Directory.CreateDirectory(context.Paths.SourceFolder);
        var elements = entries.Items.Select(e => e.Split('=', 2))
            .Select(e => $"<String id=\"{e[0]}\">{System.Security.SecurityElement.Escape(e[1])}</String>");
        File.WriteAllText(context.Paths.Source(context.Project.SourceFile),
            $"<StringTable>{string.Concat(elements)}</StringTable>");
        context.Llm.Default = FakeLlmClient.Numbered;
    }

    [Given("batch {int} is stored as {}")]
    public void GivenStoredBatch(int number, LinesArg text) =>
        new ChunkStore(context.Paths.Chunks).Write(new ChunkId(1, number), text.Value);

    [When("batch {int} is deleted")]
    public void WhenBatchDeleted(int number) => File.Delete(BatchFile(number));

    [Given("while the model answers, batch {int} is stored as {}")]
    public void GivenStoredMeanwhile(int number, LinesArg text) =>
        context.Llm.OnEveryCall = () => GivenStoredBatch(number, text);

    [Given("while the model answers, batch {int} is deleted")]
    public void GivenDeletedMeanwhile(int number) => context.Llm.OnEveryCall = () => WhenBatchDeleted(number);

    [Then("batch {int} is not stored")]
    public void ThenNotStored(int number) => File.Exists(BatchFile(number)).Should().BeFalse();

    private string BatchFile(int number) => Path.Combine(context.Paths.Chunks, new ChunkId(1, number).FileName);

    private string? _editRefusal;

    [When("batch {int} is edited to {}")]
    public void WhenEdited(int number, LinesArg text)
    {
        try
        {
            TranslationSources.SaveEdit(TranslationSources.Load(context.Project, context.Paths), context.Paths,
                new ChunkId(1, number), text.Value);
        }
        catch (InvalidOperationException ex) { _editRefusal = ex.Message; }
    }

    [Then("the edit is refused with {}")]
    public void ThenEditRefused(TextArg reason) => _editRefusal.Should().Contain(reason.Value);

    [Then("batch {int} has the warning {}")]
    public void ThenBatchWarning(int number, TextArg warning) =>
        RunManifest.Load(context.Paths)!.Warnings.GetValueOrDefault(new ChunkId(1, number).ToString())
            .Should().Be(warning.Value);

    [Then("the output table holds {}")]
    public void ThenTableHolds(ListArg entries)
    {
        var path = context.LastOutput!.Files.Single();
        StringTableFormats.Detect(path).Read(path).Units.Select(u => $"{u.Id}={u.Text}")
            .Should().Equal(entries.Items);
    }

    private (string FileName, string? PathNote) _outputName;

    [When("the string table output name is built for {} from {} to {}")]
    public void WhenTableName(TextArg file, TextArg from, TextArg to) =>
        _outputName = OutputName.ForStringTable(file.Value!, from.Value!, to.Value!, temp.Path);

    [When("the string table output name is built for {} in a folder of {int} characters")]
    public void WhenTableNameDeep(TextArg file, int length) => _outputName =
        OutputName.ForStringTable(file.Value!, "English", "Hungarian", "C:/" + new string('x', length - 3));

    [Then("the string table output is named {}")]
    public void ThenTableName(TextArg name) => _outputName.FileName.Should().Be(name.Value);

    [Then("the string table path note is set")]
    public void ThenTablePathNote() => _outputName.PathNote.Should().Contain("too long");

    [Given("a chunk holds at most {int} word(s)")]
    public void GivenChunkWords(int words) => context.Project = context.Project with { ChunkWords = words };

    [Given("the model then answers {int} time(s) with the lines {}")]
    public void GivenAnswers(int times, LinesArg answer) => Enqueue(times, () => new LlmResult(answer.Value, 10, 5));

    [Given("the next {int} response(s) are cut off")]
    [Given("the next {int} response is cut off")]
    public void GivenCutOff(int times) => Enqueue(times, () => throw new ResponseCutOffException());

    [Given("the next {int} request(s) fail with the HTTP error {}")]
    [Given("the next {int} request fails with the HTTP error {}")]
    public void GivenHttpError(int times, TextArg message) =>
        Enqueue(times, () => throw new HttpRequestException(message.Value));

    private readonly List<string> _cannot = [];
    private readonly List<string> _lost = [];

    [Given("the model cannot translate {}")]
    public void GivenCannot(TextArg text)
    {
        _cannot.Add(text.Value!);
        AnswerByText();
    }

    [Given("the model is lost when asked for {}")]
    public void GivenLost(TextArg text)
    {
        _lost.Add(text.Value!);
        AnswerByText();
    }

    /// <summary>The line is answered as its source text; the queued answers would be taken by earlier requests.</summary>
    [Given("the model leaves {} untranslated")]
    public void GivenUntranslated(TextArg text)
    {
        _untranslated.Add(text.Value!);
        AnswerByText();
    }

    private readonly List<string> _untranslated = [];

    private void AnswerByText() => context.Llm.Default = messages =>
    {
        var asked = messages[^1].Content;
        if (_lost.Any(asked.Contains)) throw new HttpRequestException("HTTP 500");
        if (_cannot.Any(asked.Contains)) return new LlmResult("no idea", 10, 5);
        var answer = FakeLlmClient.Numbered(messages);
        return answer with { Text = _untranslated.Aggregate(answer.Text, (all, text) => all.Replace($"hu {text}", text)) };
    };

    private void Enqueue(int times, Func<LlmResult> answer)
    {
        for (int i = 0; i < times; i++) context.Llm.Behaviours.Enqueue(answer);
    }

    [Then("the string table is refused")]
    public void ThenRefusedAtAll() => _refusal.Should().NotBeNull();

    [Then("the string table is refused with {}")]
    public void ThenRefused(TextArg reason) => _refusal!.Message.Should().Contain(reason.Value!);
}
