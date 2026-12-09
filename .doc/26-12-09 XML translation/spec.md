# Spec: XML string table translation

Feature folder: `.doc/26-12-09 XML translation/`. Request, measurements and agreed decisions:
`001 XML string table.md`. Spec review: `spec-review.md` (all findings accepted and applied).

## 1. Context & Goal

A **string table** is an XML file of `id` → text pairs that a program looks its texts up in. The target is the RDR2
official language file used by *Universal RDR2 String Translator* (a mod that replaces the game's texts at run time):

```xml
<?xml version='1.0' encoding='utf-8'?>
<StringTable>
  <String id="0x00056E38">~1~ stow</String>
</StringTable>
```

Goal: an `.xml` string table can be uploaded as a project and translated by the local model like a book. The output
has exactly the source's structure (same ids, same order, same formatting); only the text of each `<String>`
changes. Game control codes in the text (`~z~`, `~sl:0.0:3.5~`, `~1~`, `~s~`, … called **game tokens** here, not to
be confused with LLM tokens) survive the translation.

Scale (measured, English file): 256,890 strings, 1.8 M words, 191,781 distinct texts, 3,817 texts without a letter,
longest string 244 words, no line break inside a string. A full run takes days, so the existing resumable run (chunk
files, `run.json`, queue, yield, trial, Translate again) is reused, not rebuilt.

Agreed decisions (details in the issue file):
- **D1** — A new source kind in the existing project and run, behind one seam (`ITranslationSource`); no separate
  run class or tool.
- **D2** — A batch goes to the model as numbered lines `[n] text` and comes back the same way. The response is
  checked strictly; a string that keeps failing keeps its source text and gets a warning, the run never fails on it.
- **D3** — Each distinct text is translated once; texts without a letter are copied unchanged; no previous-passage
  context.
- **D4** — One source file; its language is the project's From language (English or German, the user's choice per
  project). A second "reference" language file is a backlog idea.
- **D5** — Its own prompt for string tables; the game setting goes into the glossary, not into a new field.
- **D6** — A batch holds at most `ChunkWords` words (default 300 for a string table) and at most 40 strings.
- **D7** — Writing back is byte-faithful for the layout of the game files: an unchanged table read and written gives
  the same bytes. An unexpected structure is refused at upload. Output name: the From language's name in the file
  name is replaced by the To language's name.
- **D8** — UI: `.xml` upload; the Source tab hides title, authors and PDF fields; the Review tab shows numbered lines
  and checks them on Save; the Output tab lists the `.xml`; strings not translated yet keep their source text in the
  output.
- **D9** — Example Mapping: new area `StringTable`, feature file `StringTable.feature`.
- **D10** — Other string table formats will come (Android `strings.xml`, `.resx`, XLIFF, …), each with its own
  structure, tokens and escaping. The pipeline is therefore split in two: a **generic string pipeline** (distinct
  texts, batches, numbered lines, checks, fallback, output assembly) and a thin **format adapter**
  (`IStringTableFormat`): it recognizes a file by its root element, reads the units, writes the file back, defines
  its token rules and adds its own prompt notes. This feature ships one adapter, `Rdr2StringTableFormat`; an `.xml`
  no adapter recognizes is refused at upload. A configurable XPath / regex mapping was rejected as premature.

Out of scope: a reference language next to the source (D4), leaving untranslated ids out of the output (the mod
falls back to the game's text; backlog idea), searching the Review tab by id or text, any format adapter other than
RDR2 (D10), EPUB / Markdown output for a string table. Byte-faithful writing is a rule of the RDR2 adapter, not a
promise for every future format (a later, richer XML may need patching the text spans of the original file instead
of writing it anew).

## 2. Affected Files

Core (`src/BookTranslator.Core`), run level:
- `Translation/TranslationSource.cs` — **new**: `ITranslationSource`, `IChunkTranslator`, `ChunkJob`,
  `ChunkTranslation`, `ChunkCheck`, `TranslationSources.Load` (picks the source by extension).
- `Translation/ChunkedBook.cs` — **modify**: becomes the book's `ITranslationSource` (`BookSource`); its translator
  holds today's `TranslateAsync` + `ParagraphCountCheck` + `Tail` and keeps each chunk's paragraph list itself;
  `OutputBuilder` moves behind `ITranslationSource.WriteOutput` / `HasOutput`. `SourceChunk` becomes
  `SourceChunk(ChunkId Id, string Text, int Words, bool IsOversized)`. `OutputFiles` becomes
  `OutputFiles(IReadOnlyList<string> Files, IReadOnlyList<string> NotDeleted, string? PathNote = null)`.
- `Translation/TranslationRun.cs` — **modify**: works on `ITranslationSource`; the title proposal only when
  `source.ProposesTitle`; the chunk is translated by `source.Translator`; the warning comes from `ChunkTranslation`
  (`SetWarning` moves into the book translator); the estimate uses `SourceChunk.Words`. `NeedsModel`,
  `RetranslateAsync` likewise.
- `Translation/RunFingerprint.cs` — **modify**: new nullable field `SourceLayout` (H1); `Create` takes it.
- `Translation/RunRestore.cs` — **modify**: compares with the manifest's own `SourceLayout`.
- `Translation/LlmClient.cs` — **modify**: the length-limit cut-off throws `ResponseCutOffException`
  (a subclass of today's `InvalidDataException`, so the book path behaves as before).
- `Books/OutputName.cs` — **modify**: `ForStringTable(sourceFileName, from, to, folder)`.
- `Projects/ProjectStore.cs` — **modify**: `.xml` in `Extensions`; the error message lists it; `ReceiveAsync`
  validates an `.xml` after writing it (`StringTableFormats.Detect` + `Read`) and refuses it with the reason
  (`NotSupportedException`, the received folder discarded), so a refused file never reaches the duplicate check or
  `CreateFrom`; `CreateFrom` gives an `.xml` project `ChunkWords = 300` (D6).
- `Projects/ProjectMetadata.cs` — **modify**: uses `TranslationSources.Load(...).HasOutput / WriteOutput`.

Core, generic string pipeline (no format knowledge):
- `StringTables/StringUnit.cs` — **new**: `StringUnit(Id, Text)`, `StringTableDocument(Units, Layout)`,
  `InvalidStringTableException`.
- `StringTables/IStringTableFormat.cs` — **new**: the adapter interface, `TokenRules`.
- `StringTables/StringTableFormats.cs` — **new**: the list of adapters; `Detect(path)` reads the root element and
  picks the adapter, or throws "unknown string table format".
- `StringTables/TokenCheck.cs` — **new**: `HasLetter`, word count without tokens, structural / format comparison,
  all driven by the adapter's `TokenRules`.
- `StringTables/StringBatcher.cs` — **new**: distinct texts in first-occurrence order → batches (D3, D6); the layout
  hash (H1).
- `StringTables/NumberedLines.cs` — **new**: format `[n] text` lines (throws on a line break), parse a response,
  `NumberedLinesException`.
- `StringTables/StringTablePrompt.cs` — **new**: the generic system + user message for a batch, plus the adapter's
  notes (D5).
- `StringTables/StringTableSource.cs` — **new**: `ITranslationSource` for `.xml`; its chunk translator (fallback
  ladder, §3), its Review check and its output assembly.

Core, RDR2 adapter (all RDR2 knowledge lives here):
- `StringTables/Rdr2/Rdr2StringTableFormat.cs` — **new**: recognizes `<StringTable>`, reads and validates the
  structure, writes byte-faithfully, its `TokenRules` (`~…~`) and prompt notes (`~z~` dialogue, `~sl~` timing,
  placeholders).

App (`src/BookTranslator.App`):
- `Services/ProjectService.cs` — **modify**: upload shows the store's refusal (the check itself is in Core);
  `AnalyzeAsync` gives string table statistics (`SourceInfo` gets `Kind`, `FormatName`, `Strings`, `DistinctTexts`,
  `CopiedUnchanged`; for a string table `Title` = file stem, `Chapters` = 0, `Words` = words without tokens,
  `Preview` = the first 50 strings as `id: text` lines, `Authors` = empty; no `source.md`); `ReviewAsync` /
  `SaveTranslation` go through the source (`ITranslationSource.CheckEdit`); `TrialsAsync` through
  `TranslationSources.Load`; `RebuildOutputAsync` through the source; `OutputFiles` lists `.xml` too.
- `Services/JobService.cs` — **modify**: `Drift` passes the source's `LayoutHash` to `RunFingerprint.Create`.
  Otherwise unchanged (it reads only `OutputFiles.NotDeleted` / `PathNote`).
- `Services/DebugLlmClient.cs` — **modify**: a numbered-lines request is answered line by line (`[n] [fake] text`),
  so the fake model works for string tables.
- `Components/Pages/Projects.razor` — **modify**: `accept=".epub,.pdf,.xml"`, hint text.
- `Components/ProjectTabs/SourceTab.razor` — **modify**: string table: no translated title, authors, PDF pages; shows
  the format name and strings / distinct / copied unchanged.
- `Components/ProjectTabs/ReviewTab.razor` — **modify**: "lines" wording for a string table; the check result of
  Save shown as an error (refused) or a warning (kept).
- `Components/ProjectTabs/OutputTab.razor` — **modify**: the hint ("The translated book as EPUB and Markdown") names
  the `.xml` for a string table.
- Unchanged, named so Phase 3 does not hunt for them: `RunTab.razor`, `TrialTab.razor` (shows `chunk.Text`),
  `Program.cs` (the download endpoint filters through `ProjectService.OutputFiles`).

Tests (`tests/BookTranslator.Specs`):
- `Features/StringTable.feature` — **new**: the `StringTable.*` rules of §5.
- `Features/Projects.feature` — **modify**: `Projects.Storage` (Changed). `Features/Run.feature` — **modify**:
  `Run.SettingsDrift` (new example).
- `Steps/StringTableSteps.cs` — **new**; `Steps/RunContext.cs` — **modify** (a string table project fixture);
  `Steps/Fakes.cs` — **modify**: a helper that answers numbered lines (the default `T<n>` answer is not numbered).
- `Steps/ProjectSteps.cs` — **modify**: an `.xml` upload with given content.
- `Steps/DriftSteps.cs` — **modify**: `RunFingerprint.Create` with a layout; the string table drift example.
- `Steps/OutputSteps.cs`, `Steps/RunSteps.cs` — **modify**: `OutputFiles.Files` instead of `.Epub` / `.Markdown`.
- `Fixtures/` — **new**: small string tables (the 26-string sample shape with invented texts; one with and one
  without a final newline).
- `.doc/rules-overview.md` — regenerated.

## 3. Architecture & Data Flow

### The seam (D1)

```csharp
public interface ITranslationSource
{
    string Title { get; }                        // book title; the file stem for a string table
    bool ProposesTitle { get; }                  // false for a string table
    IReadOnlyList<SourceChunk> Chunks { get; }
    string? LayoutHash { get; }                  // null for a book; the batch plan's hash for a string table (H1)
    IChunkTranslator Translator { get; }
    ChunkCheck CheckEdit(SourceChunk chunk, string text);   // Review Save
    bool HasOutput(ProjectPaths paths);
    OutputFiles? WriteOutput(TranslationProject project, ProjectPaths paths, ChunkStore store);
}

public interface IChunkTranslator
{
    Task<ChunkTranslation> TranslateAsync(ChunkJob job, CancellationToken ct);
}
// SourceChunk(ChunkId Id, string Text, int Words, bool IsOversized)
// ChunkJob: chunk, previous translated chunk text (null when none), From, To, glossary, profile, onRetry.
// ChunkTranslation(string Text, string? Warning, int CompletionTokens, double? TokensPerSecond, int Requests)
// ChunkCheck(string Text, string? Warning) or InvalidOperationException when refused.
```

`TranslationSources.Load(project, paths)` picks `BookSource` for `.epub` / `.pdf` and `StringTableSource` for
`.xml`. `TranslationRun` keeps everything it has today (loop, `ChunkStore`, `run.json`, progress and estimate, yield,
cancellation, trial) and asks the source for the rest. The book translator gets the previous chunk's tail; the string
table translator ignores it (D3). The `PromptStrategyKind` of a profile stays the model family's prompt for books;
the string table source builds its own messages (`StringTablePrompt`).

`RunFingerprint` gets one nullable field, `SourceLayout` (see *The batch plan is guarded*); the kind itself comes from
the source file, which a project never changes. Known and accepted: the fingerprint also holds `Prompt` (the
profile's prompt kind) and `PdfPagesPerChapter`, which do not change a string table translation; changing them asks
for a reset for nothing. Rare, so left as is.

Open–closed: a third source kind (the backlog's `.docx` / `.txt`) adds one `ITranslationSource`, not another branch
in the run.

### The format adapter (D10)

```csharp
public interface IStringTableFormat
{
    string Name { get; }                                   // "RDR2 string table", shown on the Source tab
    bool Recognizes(XName root);                           // the root element decides
    StringTableDocument Read(string path);                 // units + layout; throws InvalidStringTableException
    void Write(string path, StringTableDocument source, Func<StringUnit, string> textFor);
    TokenRules Tokens { get; }
    string PromptNotes { get; }                            // appended to the generic system message
}

// StringTableDocument(IReadOnlyList<StringUnit> Units, object? Layout): Layout is the adapter's own
// (RDR2: whether the file ends with a newline).

// Every match of Token is a token: removed for HasLetter and word counting, then classified.
// Structural: must be kept (same multiset). Otherwise a format token: a difference is a warning.
// An adapter without tokens passes a Token pattern that never matches.
public sealed record TokenRules(Regex Token, Func<string, bool> IsStructural);
```

`StringTableFormats.All` is the fixed list of adapters (today: `Rdr2StringTableFormat`). `Detect(path)` reads only up
to the root element (`XmlReader.MoveToContent`, default `XmlReaderSettings`, so DTDs stay prohibited) and returns the
first adapter that recognizes it; none → refused with "unknown string table format (root `<x>`)". A not well-formed
file is refused with the parser's message.

What stays generic and what the adapter owns:

| Generic pipeline | Adapter |
|---|---|
| distinct texts, no-letter copy, batches | which elements are units, their ids |
| numbered lines, parse, fallback ladder | escaping and byte layout of the file |
| token comparison (multiset / warning) | the token pattern, which tokens are structural |
| generic prompt rules | format-specific prompt notes |
| output assembly, file name, cleanup | — |

A new format later = one adapter class + its `Rule:`s; the generic part and the run are not touched. The project does
not store the format: it is detected again on every load (cheap, root element only), so a project never holds a stale
format name.

### Upload (M2)

`FileProjectStore.ReceiveAsync` writes the file into the temporary place as today; for an `.xml` it then runs
`StringTableFormats.Detect(path).Read(path)`. A refusal becomes a `NotSupportedException` with the reason, and the
method's existing cleanup discards the received folder. So the duplicate check (`UploadAsync`) and `CreateFrom` /
`CreateAnyway` only ever see valid tables, and the Specs reach the check through `IProjectStore`.

### Reading (D7, RDR2 adapter)

`Rdr2StringTableFormat` recognizes the root `<StringTable>`. `Read` uses `XmlReader` and refuses (throws
`InvalidStringTableException` with a reason) when: a child of the root is not `<String>`; a `<String>` has no `id`,
another attribute, or a child element; an `id` occurs twice; a text holds a line break (`\r` or `\n`, also as a
character reference: "line break in 0x…"). Whitespace between elements is ignored; the text of a `<String>` is kept
exactly (entities decoded, edge whitespace kept). An empty `<String></String>` is allowed and treated like a text
without a letter. The layout records whether the file ends with a newline (measured: the English file does, the
German file does not).

### Batching (D3, D6)

1. Distinct texts in first-occurrence order (ordinal comparison).
2. A text without a letter after the adapter's tokens are removed (`TokenCheck.HasLetter`) is not sent; it is copied.
3. The rest is cut in order into batches: a new batch starts when the next text would push the batch over
   `ChunkWords` words (words counted on the text without tokens) or over 40 strings. A text longer than `ChunkWords`
   is a batch of its own and marked oversized.
4. Batch *k* is `ChunkId(1, k)`; its text is the numbered lines `[1] …` to `[m] …`; its `Words` is the word count
   without tokens and without the `[n]` prefixes (the run's estimate uses it).

`NumberedLines.Format` throws `ArgumentException` on a text with a line break; a future adapter whose format allows
them must encode them itself.

### The batch plan is guarded (H1)

The output and Review map a stored chunk back to the source texts by recomputing the batch plan. That plan depends on
more than `ChunkWords` (the 40 limit, the token pattern, the distinct-text order, the adapter's `Read`), and a run takes
days while the app gets new versions. So `StringTableSource.LayoutHash` is the SHA-256 of every batch's numbered
source lines in order, and it goes into `RunFingerprint.SourceLayout`:

- A different plan is a settings drift like a changed `ChunkWords`: the run refuses (`SettingsDriftException`) until
  it is reset, so a stored batch is never mapped onto other texts.
- Output writing and Review of a string table check the same drift first and refuse with "the batches changed since
  the run started; reset the run" instead of writing a wrong file.
- For a book the field is null; existing book `run.json` files have no such field and read as null, so they compare
  equal and need no migration.
- `RunRestore` compares with the manifest's own `SourceLayout`: a layout drift is not a setting it can bring back
  (unless it came from `ChunkWords`, which it restores); a reset is the way out.
- `JobService.Drift` loads the source to get the hash; the load cost is measured in Phase 3 together with the parked
  "`NeedsModel` reads twice" item (§4).

### Prompt (D5)

Generic system message (`StringTablePrompt`): software / game string table translator, From → To; one output line
per input line, `[n] ` prefix kept, same count, nothing else; control codes and placeholders copied unchanged and kept
in their place; first-letter case and the leading/trailing `...` follow the source (a string may be a sentence
fragment); placeholders get no suffix, rephrase instead; UI text short, consistent; names not in the glossary stay as
they are; no quotation-mark or dash reformatting. Then the adapter's `PromptNotes`, then the glossary as for books.
User message: the numbered lines under the existing `TextHeader`, with no previous passage (D3).

RDR2 notes: tokens look like `~…~`; a `~sl:…~` stays between the same sentences; `~1~`, `~2~` … are placeholders;
a line starting with `~z~` is spoken dialogue, natural spoken language, the form of address (formal / informal) as
the source shows it; other lines are UI text in the informal imperative.

### Checking a response (D2)

`NumberedLines.Parse(response, m)` after `<think>` removal: the non-blank lines must be exactly `[1]` … `[m]`, each
once, in order; text after `[n] ` is trimmed. Anything else throws `NumberedLinesException` (missing, extra,
duplicate, out of order, unnumbered line, empty text for a non-empty source).

Per string, `TokenCheck.Check(rules, source, translation)` with the adapter's `TokenRules`:
- **Structural tokens**: the multiset must be equal (order may change). Unequal → the string fails.
- **Format tokens**: a different multiset → a warning only.

The source's leading and trailing whitespace is **not stored**: the chunk file holds the trimmed lines, and the output
assembly (`textFor`) puts the source's edge whitespace back (L2).

RDR2 `TokenRules`: `Token` = `~[A-Za-z0-9_:.]*~`; structural: `~z~`, `~sl…~` (`~sl:a:b~`, `~sl:a~`, `~sl:~`),
placeholders `~<digits><letters?>~` (`~1~`, `~1p~`, `~1b~`); every other token is a format token, `~~` included.

### Fallback ladder (D2)

A **bad answer** is a `NumberedLinesException`, an `EmptyResponseException` or a `ResponseCutOffException` (the
length limit: deterministic for the same batch, so asking again in smaller pieces is the cure). Everything else
(server down, HTTP error, unexpected JSON) is a **transport error**.

1. The batch is asked with `RetryPolicy` (3 attempts); the parse and the structural check run inside the retried
   action, so a bad answer or a structural mismatch is a failed attempt.
2. A batch of more than one string whose last attempt ends in a bad answer → each of its strings is asked alone
   (step 3). After a successful parse, a string whose structural tokens differ → asked alone (step 3).
3. Asked alone: one series of 3 attempts, parse and structural check inside; no further ladder.
4. Still failing → the string keeps its **source text**; the chunk's warning names its line numbers and reasons.

A batch of one (an oversized text) goes from step 1 straight to step 4. A transport error on the last attempt, at any
step, fails the run as today (resumable). The stored chunk file holds the final numbered lines; the warning goes into
`run.json` under the chunk id as today. Worst case per batch: 3 + 40 × 3 requests with `RetryPolicy.Delay` (10 s)
between attempts, about 20 minutes of pauses; a rare path, accepted (§4).

### Writing (D7)

The generic part computes `textFor` and the file name, then calls the adapter's `Write`.

`textFor(entry)`: the translation of the entry's text from the stored chunks (each chunk's lines mapped back to the
batch's distinct texts), with the source's edge whitespace put back; the source text when the text was copied (no
letter), its chunk is not translated yet, or its stored chunk does not parse with the batch's line count (edited
outside the app); never an exception.

`Rdr2StringTableFormat.Write(path, source, textFor)`: `<?xml version='1.0' encoding='utf-8'?>` written by hand, then
`XmlWriter` with UTF-8 without BOM, `NewLineChars = "\n"`, two-space indent, `<StringTable>` / `<String id="…">`
in source order, text escaped (`&`, `<`, `>`), every `<String>` closed with a full end tag (also when empty), the
closing tag, and a final `\n` only when the source has one. Written with `AtomicFile`. A source in another layout
(comments, CDATA, character references, self-closing elements) is read and written in this layout; the byte promise
holds for the layout of the game files only.

Output name `OutputName.ForStringTable`: the From language's English name (`LanguageCodes.Names`) as a whole word
(regex `\b`, case-insensitive; an underscore is a word character) in the source file name is replaced by the To
language's name (`English Translation.xml` → `Hungarian Translation.xml`); without such a word
`<code> - <stem>.xml`, as `Output.FileName`. The name is **never cut** (the mod loads only `* Translation.xml`): when
the full path including `.xml.tmp` is over `OutputName.MaxFullPath`, the file is still written and the existing
`PathNote` is set. After writing, other `.xml` files of the output folder are deleted, `.epub` / `.md` are left alone,
and an undeletable one is reported in `NotDeleted` (as `Output.Cleanup`).

### Review Save (D8)

`StringTableSource.CheckEdit(chunk, text)`: the drift check first (H1); then `NumberedLines.Parse` with the chunk's
count (refused with the reason when it fails, nothing is written); `TokenCheck.Check` per line: a structural mismatch
is **saved with a warning** (the user decided so on purpose), a format mismatch likewise.

## 4. Edge Cases & Risks

- **Misalignment** is the main risk (a translation under another id). Guarded by the strict numbered-line parse,
  never by position alone; the mapping back goes through the batch's own text list, not through the line text; a
  changed batch plan between app versions is caught by `SourceLayout` (H1).
- **Duplicates across batches**: a text is in exactly one batch (distinct first), so two ids with the same text
  always get the same translation. Two different texts that translate to the same line are fine.
- **Edge whitespace**: kept from the source, put back at output time (the model's is trimmed). Measured: none
  expected, but not proven.
- **Entities**: the model sees decoded text (`&`, `<br>`); a model writing `&amp;` would be escaped again
  (`&amp;amp;`). Rare; visible in Review. Not checked.
- **A line break**: in a source text it is refused at upload (RDR2) and by `NumberedLines.Format` (any future
  format); in a translation it is impossible after parsing; a Review edit with an extra line is refused.
- **Final newline**: the English file has one, the German file does not; both round-trip (layout).
- **Format detection by root element**: two future formats with the same root (`<resources>` is common) need a finer
  `Recognizes` (child names); the adapters are asked in a fixed order and the first match wins. An adapter that is
  removed in a later version makes its projects unreadable with a clear "unknown format" error, not a crash.
- **An adapter without tokens** (a `Token` pattern that never matches): every check passes; `HasLetter` works on the
  whole text.
- **`~` inside normal text** (RDR2): the token pattern does not cross spaces, so `a ~ b` holds no token. A tilde
  glued to text can still form one (`a~5~b` holds the placeholder `~5~`); rare, and at worst a needless retry and a
  warning.
- **Hostile XML**: `XmlReader` with default settings prohibits DTDs, so entity expansion / XXE is refused with the
  parser's message. The settings must stay default.
- **Big file**: 21.8 MB, 256,890 entries. Reading with `XmlReader` keeps memory at the entries (~100 MB worst case);
  `TranslationSources.Load` runs on every job start, drift check, Review and output write (as `ChunkedBook.Load`
  today: the backlog item "`NeedsModel` reads twice" gets worse, measure in Phase 3, parked unless over ~2 s).
- **Review tab with ~5,000 chunks**: the chunk list is one button per chunk, as today. Acceptable for v1; the
  warnings filter is the intended use.
- **Fallback cost**: a batch that fails all the way costs up to 123 requests and ~20 minutes of retry pauses. A rare
  path; the warning shows where it happened.
- **Changing `ChunkWords` or the 40 limit** changes the batches; both are caught by `SourceLayout` (reset needed).
- **Concurrency**: unchanged; the job / output locks of `JobService` and `ProjectService` cover the new writes.
- **Data on disk**: existing book projects are unaffected (same chunk ids, same output names, `SourceLayout` null).
  `OutputFiles` is not persisted, so its new shape needs no migration.
- **Upload of an invalid `.xml`**: refused in `ReceiveAsync` with the reason before a project folder exists; the
  received file is discarded as for a failed upload today.

## 5. Verification Strategy — Rules & Examples

Feature file: `tests/BookTranslator.Specs/Features/StringTable.feature`. Existing book rules (`Chunking.*`,
`Output.*`, `Translation.*`, `Run.*`) stay and must stay green after the move behind `ITranslationSource`.

Naming (D10): a generic rule is `StringTable.<Name>` and holds for every format; a rule of one adapter is
`StringTable.<Format><Name>` (`StringTable.Rdr2…`). A future adapter adds its own `StringTable.<Format>…` rules and
changes none of the generic ones. Generic rules are checked through the RDR2 adapter (the only one), with its tokens
in the examples.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `StringTable.UnknownFormat` | New | root `<StringTable>` → RDR2 string table; root `<resources>` → refused "unknown string table format (root <resources>)"; not well-formed → refused with the parser's message | — | StringTable.feature |
| `StringTable.Rdr2Structure` | New | `<String>` with a child → refused; `id` twice → refused "duplicate id"; second attribute → refused; a `<Text>` child of the root → refused; `<String id="0x1">a&#10;b</String>` → refused "line break in 0x1"; `<String></String>` → accepted | — | StringTable.feature |
| `StringTable.Rdr2RoundTrip` | New | the fixture with a final newline read and written unchanged → the same bytes; the fixture without one → written without one; text `a & b <br>` → `a &amp; b &lt;br&gt;` in the file; `<String id="0x1"></String>` → written as such, not self-closing | — | StringTable.feature |
| `StringTable.Rdr2Tokens` | New | `~z~` → structural; `~sl:0.0:3.5~`, `~sl:~` → structural; `~1~`, `~1p~` → structural; `~s~`, `~COLOR_RED~`, `~~` → format; `a ~ b` → no token | — | StringTable.feature |
| `StringTable.SameIdsAndOrder` | New | ids `0x3, 0x1, 0x2` translated → output ids `0x3, 0x1, 0x2` | — | StringTable.feature |
| `StringTable.TranslateOnce` | New | `0x1 "Yes"`, `0x2 "Yes"` → one line `Yes` sent; both ids get `Igen` | — | StringTable.feature |
| `StringTable.CopyWithoutLetters` | New | `~1~ 50%`, `~s~...`, empty → not sent, copied unchanged; `~COLOR_RED~` alone → copied | — | StringTable.feature |
| `StringTable.BatchLimit` | New | 41 two-word texts, `ChunkWords` 300 → batches of 40 and 1; texts of 200 + 150 words → two batches; a 400-word text → a batch of its own, oversized | — | StringTable.feature |
| `StringTable.Request` | New | batch of `[1] Yes`, `[2] No`, glossary `Arthur = Arthur` → one system message with the string table rules, the RDR2 notes and the glossary; the user message `TEXT TO TRANSLATE:` + the two lines; the second batch's request holds nothing of the first | — | StringTable.feature |
| `StringTable.NoTitle` | New | a string table project without a translated title, 2 batches → 2 requests, no title request | — | StringTable.feature |
| `StringTable.NumberedLines` | New | `[1] A\n[2] B` for 2 → `A`, `B`; `[2] B\n[1] A` → error "order"; `[1] A` for 2 → error "missing 2"; `[1] A\n[2] B\n[3] C` for 2 → error "extra 3"; `<think>x</think>[1] A` for 1 → `A`; `[1]  A ` for 1 → `A` | — | StringTable.feature |
| `StringTable.EdgeWhitespace` | New | source ` x `, model answer `[1] A` → output ` A `; source `x`, answer `[1]  A ` → output `A` | — | StringTable.feature |
| `StringTable.Fallback` | New | batch response missing a line 3 times → each string asked alone; a string still failing → its source text and warning "line 2: …"; the run goes on; a response cut off at the length limit 3 times → strings asked alone; a batch of one failing 3 times → source text, no further requests; HTTP error on the last attempt → the run fails | — | StringTable.feature |
| `StringTable.StructuralTokens` | New | `~z~~sl:0.0:3.5~A~sl:0.2~B` → `~z~~sl:0.0:3.5~X~sl:0.2~Y` ok; without `~sl:0.2~` → fails; `~1~ and ~2~` → `~2~ és ~1~` ok | — | StringTable.feature |
| `StringTable.FormatTokens` | New | `~s~Press~s~` → `Nyomd` → kept, warning "format tokens"; `~o~X~s~` → `~o~Y~s~` → no warning | — | StringTable.feature |
| `StringTable.OutputName` | New | `English Translation.xml`, English → Hungarian → `Hungarian Translation.xml`; `english strings.xml` → `Hungarian strings.xml`; `GermanMini Translation.xml`, German → Hungarian → `hu - GermanMini Translation.xml`; `English_Translation.xml` → `hu - English_Translation.xml`; `strings.xml` → `hu - strings.xml`; `Englishman.xml` → `hu - Englishman.xml`; a deep output folder → the name is not cut, `PathNote` set | — | StringTable.feature |
| `StringTable.OutputCleanup` | New | output folder holds `old.xml`, `x.md` → after writing `Hungarian Translation.xml` the folder holds it and `x.md` | — | StringTable.feature |
| `StringTable.Untranslated` | New | 2 batches, only the first translated → output complete, the second batch's strings in source text; a stored chunk with one line missing → its strings in source text, no error | — | StringTable.feature |
| `StringTable.ReviewSave` | New | edit drops `[2]` → refused, file unchanged; edit drops `~sl:0.2~` → saved with warning; valid edit → saved, warning cleared | — | StringTable.feature |
| `Projects.Storage` | Changed | `strings.xml` (valid RDR2) uploaded → project with `ChunkWords` 300; `bad.xml` (root `<resources>`) → refused, nothing left in the temporary place; `book.txt` → refused "only .epub, .pdf and .xml" | — | Projects.feature |
| `Run.SettingsDrift` | Changed (example) | a string table whose batch plan changed since the run started → drift `SourceLayout`, the run, the output write and Review refuse until reset; a book's `run.json` without `SourceLayout` → no drift | — | Run.feature |

Rule descriptions (they become the `Rule:` descriptions; wording approved by the user on 2026-12-09, the review
additions included):

- `StringTable.UnknownFormat` — An `.xml` is accepted only when a known string table format recognizes its root
  element; otherwise it is refused at upload with the root it has.
- `StringTable.Rdr2Structure` — An RDR2 string table is a `<StringTable>` root holding only `<String>` elements, each
  with a unique `id` as its only attribute and text without a line break as its only content. Anything else is
  refused at upload with the reason.
- `StringTable.Rdr2RoundTrip` — An RDR2 string table in the layout of the game files, read and written back without
  a translation, is byte-for-byte the source: declaration, indentation, line ends, final newline or none, escaping
  and order.
- `StringTable.Rdr2Tokens` — In an RDR2 string table, the dialogue mark `~z~`, the subtitle timings `~sl…~` and the
  numbered placeholders are structural tokens; every other `~…~` is a formatting token.
- `StringTable.SameIdsAndOrder` — The output holds every id of the source exactly once, in the source's order.
- `StringTable.TranslateOnce` — A text that occurs under several ids is sent once, and every one of those ids gets
  its translation.
- `StringTable.CopyWithoutLetters` — A text with no letter outside its tokens is not sent to the model and appears in
  the output unchanged.
- `StringTable.BatchLimit` — Texts go to the model in source order, in batches of at most the chunk size in words
  and at most 40 texts; a longer text is a batch of its own.
- `StringTable.Request` — A batch request carries the string table rules, the format's notes and the
  glossary in the system message and only the batch's numbered lines in the user message, never a previous batch.
- `StringTable.NoTitle` — A string table run never asks the model for a title.
- `StringTable.NumberedLines` — A batch is sent as numbered lines and its response must hold exactly the same
  numbers, once each and in order, with text the file can hold.
- `StringTable.EdgeWhitespace` — A translation gets the leading and trailing whitespace of its source text,
  whatever the model put around it.
- `StringTable.Fallback` — A batch whose response stays unusable is asked again string by string; a string that
  still fails keeps its source text, gets a warning, and the run goes on. Only a failure to reach the model stops the
  run.
- `StringTable.StructuralTokens` — A translation keeps the source's structural tokens, as its format defines them,
  in any order; one that loses or adds such a token fails.
- `StringTable.FormatTokens` — A translation whose formatting tokens, as its format defines them, differ from the
  source's is kept with a warning.
- `StringTable.OutputName` — The output is named after the source file with the From language's name replaced by
  the To language's name; without it, `<language code> - <name>.xml`. The name is never shortened.
- `StringTable.OutputCleanup` — After the output is written, other `.xml` files of the output folder are
  deleted; other files are left alone, and one that cannot be deleted is reported.
- `StringTable.Untranslated` — Strings whose batch is not translated yet, or whose stored batch is unreadable, keep
  their source text, so the output is always complete.
- `StringTable.ReviewSave` — An edited batch is saved only if its numbered lines are intact; a token difference is
  saved with a warning.
- `Projects.Storage` (Changed):

  ```diff
  -A project lives in a folder named after its slug and keeps the uploaded book under a safe file name: no folder part, no invalid characters, only `.epub` or `.pdf`.
  +A project lives in a folder named after its slug and keeps the uploaded book under a safe file name: no folder part, no invalid characters, only `.epub`, `.pdf` or an `.xml` string table, which is checked when it is received.
  ```

  The rest of the description is unchanged.
- `Run.SettingsDrift` — description unchanged; a new example only.

Further checks (not rules): the book suite stays green (`dotnet test BookTranslator.slnx`); the `Meta` scenarios and
the regenerated `rules-overview.md`; a manual run with the fake model on the 26-string sample and a trial with the
real model on the full file (first 3 chunks), both language files.

## 6. Diagrams

### Components

```plantuml
@startuml
skinparam componentStyle rectangle
package "BookTranslator.Core" {
  [TranslationRun] --> [TranslationSources]
  [TranslationSources] --> [ITranslationSource]
  [ITranslationSource] <|.. [BookSource]
  [ITranslationSource] <|.. [StringTableSource]
  [TranslationRun] --> [ChunkStore]
  [TranslationRun] --> [RunFingerprint]
  [ProjectMetadata] --> [TranslationSources]
  [ProjectStore] --> [StringTableFormats]
  package "Generic string pipeline" {
    [StringTableSource] --> [StringBatcher]
    [StringTableSource] --> [NumberedLines]
    [StringTableSource] --> [TokenCheck]
    [StringTableSource] --> [StringTablePrompt]
    [StringTableSource] --> [StringTableFormats]
  }
  package "Format adapters" {
    [StringTableFormats] --> [IStringTableFormat]
    [IStringTableFormat] <|.. [Rdr2StringTableFormat]
  }
}
note bottom of [Rdr2StringTableFormat] : root, read / write, TokenRules,\nprompt notes; future formats\nare siblings of this one
package "BookTranslator.App" {
  [JobService] --> [TranslationRun]
  [ProjectService] --> [TranslationSources]
  [ProjectService] --> [ProjectStore]
}
@enduml
```

### Translating one batch (fallback ladder)

```plantuml
@startuml
start
:Build numbered lines [1]..[m];
:Ask the batch (3 attempts,\nparse + structural check inside);
if (transport error on the last attempt?) then (yes)
  :The run fails (resumable);
  stop
endif
if (bad answer on the last attempt?) then (yes)
  if (batch of one?) then (yes)
    :Keep its source text\nand add a warning;
  else (no)
    :Mark every string\nfor asking alone;
  endif
else (no)
  :Mark strings with unequal\nstructural tokens for asking alone;
endif
while (a string is marked?) is (yes)
  :Ask it alone (3 attempts,\nparse + structural check inside);
  if (still failing?) then (yes)
    :Keep its source text\nand add a warning;
  endif
endwhile (no)
:Store the chunk's lines and its warning;
stop
@enduml
```

A transport error while asking a string alone fails the run too (not drawn).

### Writing the output

```plantuml
@startuml
participant ProjectService
participant StringTableSource
participant ChunkStore
participant Rdr2StringTableFormat as Format
ProjectService -> StringTableSource : WriteOutput(project, paths, store)
StringTableSource -> StringTableSource : drift check (SourceLayout)
StringTableSource -> ChunkStore : Read each stored batch
StringTableSource -> StringTableSource : map lines back to distinct texts
loop every entry in source order
  StringTableSource -> StringTableSource : translation + source edge whitespace,\nor source text (no letter / not translated / unreadable)
end
StringTableSource -> Format : Write(path, document, textFor)
Format --> StringTableSource : declaration by hand, XmlWriter, LF,\nfinal newline as the source
StringTableSource -> StringTableSource : delete other .xml outputs
StringTableSource --> ProjectService : OutputFiles
@enduml
```
