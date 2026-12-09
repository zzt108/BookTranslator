# Spec review: XML string table translation

Phase 1b, 2026-12-09. Reviewed: `001 XML string table.md`, `spec.md`, the code it names (`TranslationRun`, `ChunkedBook`,
`ResponseCleaner`, `RunFingerprint`, `RetryPolicy`, `ProjectStore`, `ProjectMetadata`, `OutputName`, `LanguageCodes`,
`ProjectService`, `JobService`, `DebugLlmClient`, `Program.cs`, the project tabs, `Projects.razor`) and the step
definitions (`RunContext`, `RunSteps`, `OutputSteps`, `ProjectSteps`, `TranslationSteps`, `Fakes`). The two RDR2 files
were measured again for their byte layout (§ M4).

## Summary & verdict

**Verdict: needs changes** (small ones; the design holds). The seam (`ITranslationSource`), the adapter split (D10)
and the batching / numbered-line approach are sound and match the decisions D1–D10. What is missing is mostly
precision where the main risk of the feature lives:

- nothing ties a stored batch to the source texts it was made from, so a change in batching between two app versions
  would put translations under wrong ids without any error (H1);
- the fallback ladder has no stop for a batch of one and does not say how `RetryPolicy` tells a bad answer from a
  transport error (M3);
- the German file has no final newline, so the byte-faithful writer as specified fails its own rule on one of the two
  supported sources (M4);
- the upload refusal sits in the App, where the Specs project cannot reach it (M2).

| Severity | Count |
|---|---|
| High | 1 |
| Medium | 6 |
| Low | 5 |
| Nit | 4 |

## Findings

### H1 — A stored batch is not tied to its source texts (misalignment across versions)

§3 *Writing* maps each stored chunk back by recomputing the batch plan from the source ("each chunk's lines mapped
back to the batch's distinct texts"). The plan depends on more than `ChunkWords`: the 40-string limit, the token
pattern (word count without tokens, `HasLetter`), distinct-text order, the adapter's `Read`. Only `ChunkWords` is in
`RunFingerprint`. A run takes days and the app is developed meanwhile (PR-numbered versions); any later fix in those
places shifts every following batch. With full batches of 40 the line count still matches, so the output silently puts
translations under the wrong ids, which §4 itself names as the main risk. The same holds for a stored chunk that no
longer parses (edited outside the app): §3 does not say what the output does with it.

Recommendation (simplest that closes it): add a nullable `SourceLayout` field to `RunFingerprint`, the SHA-256 of the
whole batch plan (every batch's numbered source lines, in order); null for a book, so existing `run.json` files of book
projects compare equal (null == null) and need no migration. A changed plan is a `SettingsDriftException` like a
changed `ChunkWords` (reset needed), and the user sees it before anything is written. In addition, output assembly
treats a stored chunk that does not parse with its batch's count as not translated (source text) instead of failing the
write. `Run.SettingsDrift` becomes a Changed rule.

```diff
 ### Writing (D7)
@@
 `textFor(entry)`: the translation of the entry's text from the stored chunks (each chunk's lines mapped back to the
-batch's distinct texts); the source text when the text was copied (no letter) or its chunk is not translated yet.
+batch's distinct texts); the source text when the text was copied (no letter), its chunk is not translated yet, or
+its stored chunk does not parse with the batch's line count (edited outside the app); never an exception.
+
+The batch plan is guarded like `ChunkWords`: `RunFingerprint` gets `string? SourceLayout`, the SHA-256 of every
+batch's numbered source lines in order (null for a book, so book `run.json` files compare equal). A different plan
+(a later version batches differently) is a settings drift: the run refuses until it is reset, so a stored batch is
+never mapped onto other texts.
```

```diff
-`RunFingerprint` is unchanged: the kind comes from the source file, which a project never changes.
+`RunFingerprint` gets one nullable field, `SourceLayout` (see Writing); the kind itself comes from the source file,
+which a project never changes.
```

§2: `Translation/RunFingerprint.cs` — **modify**; `Steps/DriftSteps.cs` / `Features/Run.feature` (`Run.SettingsDrift`,
Changed: example "a string table whose batch plan changed → drift `SourceLayout`").

### M1 — `SourceChunk` for a string table is underspecified

Today `SourceChunk(ChunkId Id, Chunk Chunk)` and `Chunk` (paragraphs, `IsOversized`) is read by `TranslationRun.SetWarning`
(`chunk.Chunk.Paragraphs.Count`), `ProjectService.ReviewAsync` (`c.Chunk.IsOversized`) and `AnalyzeAsync`. §2 only says
"`SourceChunk` gets `Text` as a constructor value"; a string-table batch has no `Chunk`, and §3's batching marks a
batch "oversized" without saying where that flag lives. Recommendation: state the signature, e.g.
`SourceChunk(ChunkId Id, string Text, bool IsOversized)`; `BookSource` keeps the paragraphs it needs for
`ParagraphCountCheck` in its own translator (a lookup by id), so nothing outside the book source reads `Chunk`.

```diff
-`SourceChunk` gets `Text` as a constructor value (a string table
-  chunk's text is its numbered lines, not paragraphs joined by blank lines).
+`SourceChunk` becomes `SourceChunk(ChunkId Id, string Text, bool IsOversized)` (a string table chunk's text is
+  its numbered lines, not paragraphs joined by blank lines); the book translator keeps each chunk's paragraph list
+  itself for `ParagraphCountCheck`. Callers of `.Chunk`: `TranslationRun.SetWarning` (moves into the book
+  translator), `ProjectService.ReviewAsync` / `AnalyzeAsync` (use `IsOversized`).
```

### M2 — The upload refusal is in the App, out of reach of the Specs

§2 puts format detection and the table read into `ProjectService.UploadAsync` (App). `BookTranslator.Specs` references
only Core, and the existing upload steps go through `IProjectStore.CreateAsync` / `ReceiveAsync` (`ProjectSteps`,
bytes `[1,2,3]`). `StringTable.UnknownFormat` and `StringTable.Rdr2Structure` say "refused at upload", but no test can
drive that path. Also `UploadAsync` returns `Duplicate` before creating, and `CreateAnyway(book)` creates without
going through `UploadAsync`; the spec does not say the check runs before the duplicate check. Recommendation: validate
in Core, in `FileProjectStore.ReceiveAsync` after the file is written (the method already discards its folder on any
exception), for `.xml` only: `StringTableFormats.Detect(path).Read(path)`, refusal as `NotSupportedException` (as for
an unknown extension) carrying the reason. Then the existing step "the upload is refused and there is no project /
nothing is left in the temporary place" covers it, and duplicates are never invalid.

```diff
-- `Projects/ProjectStore.cs` — **modify**: `.xml` in `Extensions`; the error message lists it; `CreateFrom` gives an
-  `.xml` project `ChunkWords = 300` (D6).
+- `Projects/ProjectStore.cs` — **modify**: `.xml` in `Extensions`; the error message lists it; `ReceiveAsync`
+  validates an `.xml` after writing it (`StringTableFormats.Detect` + `Read`) and refuses it with the reason
+  (`NotSupportedException`, the received folder discarded), so a refused file never reaches the duplicate check or
+  `CreateFrom`; `CreateFrom` gives an `.xml` project `ChunkWords = 300` (D6).
@@
-- `Services/ProjectService.cs` — **modify**: upload detects the format and reads the table (refused before a project
-  exists);
+- `Services/ProjectService.cs` — **modify**: upload shows the store's refusal (the check itself is in Core);
```

Also add `Steps/ProjectSteps.cs` (**modify**: an `.xml` upload with given content) to §2.

### M3 — The fallback ladder: termination and error classification

1. **No stop for a batch of one.** The activity diagram sends every string of an unparseable batch "alone through this
   flow"; for a batch of one that is itself, forever.
2. **Double asking.** Step 3 (structural mismatch → asked alone, 3 attempts) also fires for a string that is already
   alone (an oversized batch, or step 2), so it is asked 6 times.
3. **`RetryPolicy` does not classify.** It retries *every* exception and rethrows the last one. "A
   `NumberedLinesException` counts as a failed attempt" works, but then the type of the *third* error alone decides
   between "go down the ladder" and "fail the run" (parse, parse, HTTP → run fails; HTTP, HTTP, parse → ladder). The
   spec should say so or catch per attempt.
4. **The length limit.** "Cut off at the length limit" is listed as a transport error that fails the run. For a batch
   it is deterministic (same batch, same prompt, same limit): the resumed run fails at the same batch forever. Asking
   the strings alone is exactly the cure, so it belongs on the ladder. Same for `EmptyResponseException` (an empty
   answer is a bad answer, not a dead server).
5. **"Asked alone once more (3 attempts)"**: a structural mismatch is not an exception, so it only uses the 3
   attempts if the check throws inside the retried action. Say so.
6. Worst case per batch: 3 + 40 × 3 requests with a 10 s pause between attempts (`RetryPolicy.Delay`), about 20
   minutes of pauses alone. Acceptable as a rare path, worth one line in §4.

```diff
 ### Fallback ladder (D2)
 
-1. The batch is asked (with `RetryPolicy`, 3 attempts; a `NumberedLinesException` counts as a failed attempt).
-2. Lines still unparseable after 3 attempts → each string of the batch is asked alone (a batch of one, same ladder).
-3. A parsed string with unequal structural tokens → asked alone once more (3 attempts).
-4. Still failing → the string keeps its **source text**; the chunk's warning names its line numbers and reasons.
+A **bad answer** is a `NumberedLinesException`, an `EmptyResponseException` or a response cut off at the length
+limit; everything else (server down, HTTP error) is a **transport error**.
+
+1. The batch is asked with `RetryPolicy` (3 attempts); the parse and the structural check run inside the retried
+   action, so a bad answer is a failed attempt.
+2. A batch of more than one string whose third attempt ends in a bad answer → each of its strings is asked alone
+   (step 3). A string whose structural tokens differ after a successful parse → asked alone (step 3).
+3. Asked alone: one request series of 3 attempts, parse and structural check inside; no further ladder.
+4. Still failing → the string keeps its **source text**; the chunk's warning names its line numbers and reasons.
+
+A batch of one (an oversized text) goes from step 1 straight to step 4. A transport error on the last attempt, at
+any step, fails the run as today (resumable).
```

The activity diagram should follow (see N1).

### M4 — Byte layout: the German file has no final newline

Measured now: both files have the same declaration, LF only, two-space indent, no BOM, no comment, CDATA, character
reference, `&quot;` / `&apos;` or self-closing `<String/>`. But **`German Translation.xml` ends with `</StringTable>`
and no newline**, while `English Translation.xml` ends with `</StringTable>\n`. §3 *Writing* always writes "a final
`\n`", so `StringTable.Rdr2RoundTrip` fails for a German source, which D4 makes a supported choice. The issue file's
facts only measured the English layout.

Also not covered by the writer: an empty `<String></String>` (allowed by §3 *Reading*) is written by `XmlWriter` as
`<String id="x" />` unless `WriteFullEndElement` is used; a source with a self-closing `<String id="x"/>`, a comment, a
CDATA section or a character reference reads fine but cannot be written back byte for byte.

Recommendation: `Read` also returns the layout facts `Write` needs (today only: ends with a newline or not), and the
byte promise is stated for the layout the game files use; anything else is accepted and written in that layout.

```diff
-    IReadOnlyList<StringUnit> Read(string path);           // throws InvalidStringTableException with a reason
-    void Write(string path, IReadOnlyList<StringUnit> source, Func<StringUnit, string> textFor);
+    StringTableDocument Read(string path);                 // units + layout; throws InvalidStringTableException
+    void Write(string path, StringTableDocument source, Func<StringUnit, string> textFor);
+// StringTableDocument(IReadOnlyList<StringUnit> Units, object? Layout): Layout is the adapter's own
+// (RDR2: whether the file ends with a newline).
@@
 `Rdr2StringTableFormat.Write(path, source, textFor)`: `<?xml version='1.0' encoding='utf-8'?>` written by hand, then
 `XmlWriter` with UTF-8 without BOM, `NewLineChars = "\n"`, two-space indent, `<StringTable>` / `<String id="…">`
-in source order, text escaped (`&`, `<`, `>`), closing tag and a final `\n`. Written with `AtomicFile`.
+in source order, text escaped (`&`, `<`, `>`), every `<String>` closed with a full end tag (also when empty), closing
+tag and a final `\n` only when the source has one (the English file does, the German does not). Written with
+`AtomicFile`. A source in another layout (comments, CDATA, character references, self-closing elements) is read and
+written in this layout; the byte promise holds for the layout of the game files only.
```

The rule description `StringTable.Rdr2RoundTrip` (wording is the user's) would then read, proposed:

```diff
-- `StringTable.Rdr2RoundTrip` — An RDR2 string table read and written back without a translation is byte-for-byte
-  the source: declaration, indentation, line ends, escaping and order.
+- `StringTable.Rdr2RoundTrip` — An RDR2 string table in the layout of the game files, read and written back without
+  a translation, is byte-for-byte the source: declaration, indentation, line ends, final newline or none, escaping
+  and order.
```

Example to add: "the fixture without a final newline → written without one".

### M5 — A line break inside a source text breaks the numbered lines

Measured: none in the RDR2 files. But `Rdr2Structure` does not refuse one, and the generic pipeline (D10, future
formats) has no guard: a text with `\n` sent as `[n] a\nb` makes the response's second line unnumbered, every attempt
fails, and the string ends as "source text + warning" after 3 + 3 requests, with a misleading reason. `XmlReader` also
turns `\r\n` into `\n`, which breaks the byte promise. Recommendation: RDR2 `Read` refuses a text with `\r` or `\n`
("line break in id 0x…"); `NumberedLines.Format` throws `ArgumentException` on one (a future adapter must encode line
breaks itself).

```diff
 `InvalidStringTableException` with a reason) when: a child of the root is not `<String>`; a `<String>` has no `id`,
-another attribute, or a child element; an `id` occurs twice.
+another attribute, or a child element; an `id` occurs twice; a text holds a line break (`\r` or `\n`).
```

Example for `StringTable.Rdr2Structure`: `<String id="0x1">a&#10;b</String>` → refused "line break in 0x1".

### M6 — Decisions without a rule, and an existing rule that changes

§5 has no rule or example for:

- **D3 "no previous-passage context"** and **D5 "own prompt"**: what a string-table request holds (generic rules,
  the adapter's notes, the glossary, numbered lines under `TextHeader`) and that it carries no previous chunk. The
  book side has `Translation.PreviousContext` and `Translation.PromptStrategy`; the string side would silently inherit
  whichever code path Phase 3 picks.
- **No title proposal** (`ProposesTitle` false): a string-table run never sends a title request, also with an empty
  `TranslatedTitle`.
- **D6 default** `ChunkWords = 300` for an `.xml` project.
- **Output cleanup for `.xml`** (other `.xml` files of the output folder deleted, undeletable ones reported, `.epub` /
  `.md` untouched).

And `Projects.Storage` is a **Changed** rule: its description says "only `.epub` or `.pdf`"; with M2 it also gains the
refusal of an invalid `.xml`.

Proposed rows (descriptions to be worded by the user):

```diff
+| `StringTable.Request` | New | batch of `[1] Yes`, `[2] No`, glossary `Arthur = Arthur` → one system message with the string-table rules, the RDR2 notes and the glossary; the user message `TEXT TO TRANSLATE:` + the two lines; the second batch's request holds nothing of the first | — | StringTable.feature |
+| `StringTable.NoTitle` | New | a string-table project without a translated title, 2 batches → 2 requests, no title request | — | StringTable.feature |
+| `StringTable.OutputCleanup` | New | output folder holds `old.xml`, `x.md` → after writing `Hungarian Translation.xml` the folder holds it and `x.md` | — | StringTable.feature |
+| `Projects.Storage` | Changed | `strings.xml` (valid RDR2) uploaded → project with `ChunkWords` 300; `bad.xml` (root `<resources>`) → refused, nothing left in the temporary place; `book.txt` → refused "only .epub, .pdf and .xml" | — | Projects.feature |
```

### L1 — `OutputName` limits are computed for `.md.tmp`

`OutputName.MaxLengthFor` reserves `".md" + ".tmp"` (7 chars) as the longest suffix; an `.xml` output writes
`<stem>.xml.tmp` (8 chars), so the limit is one character too generous and `PathNote` can miss by one. Also, cutting a
too-long name (the folder is deep, `MinLength` 30) would drop the end of `… Translation`, and the README says the mod
loads only `* Translation.xml`. Recommendation: `ForStringTable` takes the suffix length into account, and never cuts
the name: a name over the limit is written as is with the existing `PathNote`. Example for `StringTable.OutputName`:
a deep output folder → the name is not cut, `PathNote` set.

### L2 — Where the source's edge whitespace is put back

§3 *Checking* puts the source's edge whitespace back "on the translation", and `NumberedLines.Parse` trims the text
after `[n] `. If the whitespace is put back before the chunk is stored, the next parse (output, Review) trims it away
again. Recommendation: say it is applied in `textFor` (output assembly), not stored. The `StringTable.NumberedLines`
example "`[1]  A ` with source ` x` → ` A`" mixes two units: `Parse` has no source; move that example to
`StringTable.Untranslated`-style output assembly or to a small `StringTable.EdgeWhitespace` rule.

### L3 — `TokenRules` with two overlapping regexes

`TokenRules(Regex Structural, Regex Format)` with "format: every other token" means the Format regex must exclude
what Structural matches, and `HasLetter` / the word count need a third notion, "any token". Simpler and unambiguous:
`TokenRules(Regex Token, Func<string, bool> IsStructural)`; every match of `Token` is a token, removed for `HasLetter`
and word counting, and classified by `IsStructural`. An adapter without tokens passes a never-matching `Token`.

### L4 — §2 completeness against the code

- `ProjectService.TrialsAsync` calls `ChunkedBook.Load` and `TrialView` carries `SourceChunk`; neither is named.
  `TrialTab.razor` shows `chunk.Text` and needs no change, but the trial of a string table (the manual check in §5)
  depends on `TrialsAsync` going through `TranslationSources.Load`.
- `JobService` references neither `ChunkedBook` nor `OutputFiles.Epub` / `.Markdown` (only `NotDeleted` /
  `PathNote`): it needs no change; say "unchanged".
- `RunTab.razor` does not touch `OutputFiles`; `OutputTab.razor` uses `ProjectService.OutputFiles` (a `FileInfo`
  list) and its hint says "The translated book as EPUB and Markdown" — that wording is the change.
- `Program.cs` (download endpoint) filters through `ProjectService.OutputFiles`; it needs no change once that lists
  `.xml`. Worth one line so Phase 3 does not hunt for it.
- `SourceInfo` gets `Kind`, `Strings`, `DistinctTexts`, `CopiedUnchanged`; the spec should say what `Title`,
  `Chapters`, `Words`, `Preview`, `Authors` hold for a string table (e.g. file stem, 0, words without tokens, the first
  lines of the table, empty).
- `Steps/Fakes.cs` (`FakeLlmClient`): its default answer `T<n>` is not numbered lines, so every string-table scenario
  must queue behaviours; either fine or a small helper there. `Steps/ProjectSteps.cs`, see M2.

### L5 — Run details that drift for a string table

- The ETA counts `Chunker.CountWords(chunk.Text)`; for a batch that includes the `[n]` prefixes and words glued to
  tokens (`~z~~sl:0.0:3.5~Denn` is one word). A slightly wrong estimate only; the source could expose words per chunk.
- `RunFingerprint` holds `Prompt` (the profile's `PromptStrategyKind`) and `PdfPagesPerChapter`, neither of which
  changes a string-table translation; changing the profile's prompt kind would demand a reset for nothing. Acceptable
  (rare), but §3 should say it is known.

### N1 — Diagrams vs §3

- Component diagram: `TranslationSources` (the factory) and `ProjectMetadata` are missing; with M2 the upload check
  is `ProjectStore → StringTableFormats`.
- Fallback activity: the "every string alone" branch ends in `stop` without storing the chunk; with M3 the single
  string path is flat (no recursion) and the store step is shared.
- §2: `Translation/TranslationSource.cs` sits under the "RDR2 adapter" heading but is run-level code.

### N2 — `OutputName` examples

The issue's own sample: `GermanMini Translation.xml`, German → Hungarian. With "whole word" the result is
`hu - GermanMini Translation.xml`, not `HungarianMini Translation.xml` as in the hand-made sample. Probably intended;
an example makes it explicit. Also state the word boundary: is `English_Translation.xml` (underscore) a match? `\b`
says no.

### N3 — The stray-tilde claim in §4

"A mispaired tilde could give a false format warning, never a structural failure on its own" is not quite true: in
`a~5~b` the pattern finds `~5~`, a structural placeholder. Rare; soften the sentence.

### N4 — Typo

§5 *Further checks*: `dotnet test BookTranslator.Slnx` → `BookTranslator.slnx`.

## Checked and fine

- D1–D10 are all reflected in §1/§3, and §1's out-of-scope list matches the issue.
- Existing book projects: same chunk ids, same output names; `OutputFiles` is not persisted (verified: only
  `RunResult`, `MetadataSaved`, `SourceTab._output`, `RunContext.LastOutput` hold it).
- `XmlReader` prohibits DTDs by default, so a hostile `.xml` (XXE / entity expansion) is refused with the parser's
  message; keep the default `XmlReaderSettings`.
- Concurrency: the new writes go through the existing job / output locks.
- `DebugLlmClient` finds the text after `TEXT TO TRANSLATE:` case-insensitively, so answering numbered lines line by
  line fits the existing marker.

## Resolution (2026-12-09)

All findings were accepted by the user ("Mind mehet") and applied to `spec.md`:

| Finding | Where in `spec.md` |
|---|---|
| H1 | §3 *The batch plan is guarded*; `RunFingerprint.SourceLayout`; output and Review refuse on drift; `Run.SettingsDrift` example |
| M1 | §2 / §3: `SourceChunk(ChunkId Id, string Text, int Words, bool IsOversized)` |
| M2 | §3 *Upload*: the check is in `FileProjectStore.ReceiveAsync`; `Projects.Storage` Changed |
| M3 | §3 *Fallback ladder* rewritten (bad answer vs transport error, `ResponseCutOffException`, no recursion); activity diagram |
| M4 | `StringTableDocument` with layout; final newline as the source; full end tags; `Rdr2RoundTrip` wording and examples |
| M5 | line break refused by the RDR2 `Read` and by `NumberedLines.Format`; `Rdr2Structure` example |
| M6 | new rules `StringTable.Request`, `StringTable.NoTitle`, `StringTable.OutputCleanup`; `Projects.Storage` Changed |
| L1 | the name is never cut; `.xml.tmp` counted; `PathNote` example |
| L2 | edge whitespace put back in `textFor`, not stored; new rule `StringTable.EdgeWhitespace` |
| L3 | `TokenRules(Regex Token, Func<string, bool> IsStructural)` |
| L4 | §2 completed (`TrialsAsync`, `JobService.Drift`, `OutputTab` hint, unchanged files named, `SourceInfo` values, `Fakes.cs`, `ProjectSteps.cs`) |
| L5 | `SourceChunk.Words` for the estimate; the fingerprint's `Prompt` / `PdfPagesPerChapter` noted as known |
| N1 | diagrams follow §3; `TranslationSource.cs` moved under the run-level heading |
| N2 | `OutputName` examples for `GermanMini Translation.xml` and `English_Translation.xml` |
| N3 | §4 stray-tilde sentence softened |
| N4 | `BookTranslator.slnx` |

The wording of the new rule descriptions (`Request`, `NoTitle`, `EdgeWhitespace`, `OutputCleanup`, the
`Projects.Storage` change) was approved by the user on 2026-12-09.
