# Spec review — Input formats, footnotes and table of contents

Phase 1b, 2026-12-11. Inputs: `001 issue.md` (decisions 1–11), `spec.md`, and the code the spec names plus its
callers (`BookReader`, `EpubWriter`, `MarkdownWriter`, `Chunker`, `ChunkedBook.cs`, `TranslationSource.cs`,
`RunFingerprint`, `RunRestore`, `RunManifest`, `TranslationRun`, `StringTableSource`, `ProjectStore`,
`ProjectService`, `JobService`, `RunTab.razor`, `Projects.razor`) and the step definitions in
`tests/BookTranslator.Specs/Steps` (`DriftSteps`, `RunSteps`, `OutputSteps`, `ReadingSteps`, `SourceBookSteps`).

## Summary & verdict

**Verdict: needs changes before Phase 2.** The design is sound: the `[^n]` convention in the chunk text keeps the
chunk format, the chunker and the run untouched, and the label chapter reuses the normal translation path. The gaps
are in the seams with existing code, not in the idea:

- the drift work (`LayoutHash` for books) breaks `RunRestore` for every old run and the existing `Run.SettingsDrift`
  scenarios, which have no book file (F1, F2);
- the TOC mapping assumes a source paragraph is a chunk paragraph and a source chapter is an output chapter; the
  chunker splits long paragraphs and the output skips untranslated chapters (F3);
- the app's own EPUBs (and every test fixture written with `EpubWriter`) get a label chapter, because the written
  `nav` labels are cut at 60 characters (F4).

None of these needs a new decision from scratch; each has a recommended fix below. F5–F12 are medium findings about
real-world EPUB/DOCX input and consistency; F13–F22 are low.

## Findings

| ID | Severity | Area | Title |
|---|---|---|---|
| F1 | High | Drift | `RunRestore` reports "reset the run" for every old book run |
| F2 | High | Drift / tests | `LayoutHashOf` now reads the book: existing scenarios and projects without a source file throw |
| F3 | High | Output TOC | Source paragraph / chapter positions are not output positions |
| F4 | High | Reading TOC | Cut `nav` labels written by `EpubWriter` always differ → label chapter in fixtures and re-read output |
| F5 | Medium | EPUB TOC | Ids on wrapping elements and empty anchors between blocks are lost |
| F6 | Medium | EPUB reading | Named HTML entities make `XDocument` fail → silent fallback, no notes |
| F7 | Medium | EPUB reading / tests | `Reading.EpubParagraphs` scenarios no longer test the real EPUB path |
| F8 | Medium | TOC labels | A heading with a footnote mark never equals its label |
| F9 | Medium | EPUB output | A note referenced twice gives duplicate `id="ref{n}"` or a visible `[^n]` |
| F10 | Medium | Mark check | What `FootnoteMarkCheck` counts is undefined; rule wording "each once" contradicts repeats |
| F11 | Medium | Consistency | Issue decision 6 says "retry on mismatch"; spec says warning, no retry |
| F12 | Medium | Drift | `BookSource` never calls `EnsureSameLayout` (edit, output rebuild) |
| F13 | Low | Drift | "Stored side (`this`)" in `Diff` depends on the caller; make the null rule symmetric |
| F14 | Low | Architecture | `OutputTocEntry` duplicates `TocEntry` and makes `Books` depend on `Translation` |
| F15 | Low | Diagrams | Reading diagram does not match §3.2 (order, `PdfReader`) |
| F16 | Low | Drift | `LayoutHash` "joined" has no separator; stale "null for a book" comments |
| F17 | Low | UI | Label chunks show in the chunk count and the Review tab as chapter N+1 |
| F18 | Low | DOCX | Text boxes (`mc:AlternateContent`, nested `w:p`) read twice; container elements unnamed |
| F19 | Low | Notes | A notes file with a heading leaves a one-line chapter; TOC entries to moved notes |
| F20 | Low | Encoding | Rule wording says "UTF-8" but UTF-16 is accepted; UTF-32 BOM |
| F21 | Low | Risks | The "release note" of §4 has no home in the repo |
| F22 | Low | Simplicity | Redundant `UseYamlFrontMatter`; `Reading.SourceAuthors` overlaps `Output.Authors`; reference at paragraph start |
| F23 | Medium | Testability | Missing examples for the F1–F12 behaviour and for `Output.Toc` nesting / partial output |

### F1 — High — `RunRestore` reports "reset the run" for every old book run

`RunRestore.From` (`RunRestore.cs:32`) compares on its own, outside `Diff`:

```
if (layoutOf(restored) != was.SourceLayout) unrestored.Add("The batches of the string table changed …");
```

Today `layoutOf` returns null for a book, so a book never trips it. With §3.5, `layoutOf` returns the book's hash,
and a run file written before this version has `SourceLayout == null`: every restore of such a run says the chunks
changed. §3.5 only changes the message. The same null rule as in `Diff` and `EnsureSameLayout` is needed here.

Fix: in `RunRestore`, compare only when `was.SourceLayout` is not null. Add the example to `Run.SettingsDrift`.

### F2 — High — `LayoutHashOf` reads the book: scenarios and projects without a source file throw

`DriftSteps.GivenStarted` and `WhenCompared` call `TranslationSources.LayoutHashOf(context.Project, …)` with the
default project `book.epub` (`RunContext.DefaultSourceFile`). Most `Run.SettingsDrift` scenarios ("A changed
glossary is reported", "Restoring brings back the settings of the run", "A book's run from before the source layout
has no drift" …) never write that file. Once `LayoutHashOf` loads books, `BookReader.Read` throws
`FileNotFoundException` and those scenarios turn red. In the app, `JobService.Drift` (from `RunTab.razor:113`) and
`JobService.RestoreSettings` do the same for a project whose source file is missing or no longer readable
(`ProjectStore.FindBySource` already allows "a missing source file").

Two consequences the spec should state:

1. What `LayoutHashOf` returns when the book file is missing: recommend **null** (nothing to compare), which with the
   symmetric null rule of F13 makes `Drift` report nothing instead of throwing.
2. When it is computed: `JobService.Drift` reads the whole book on every Run tab refresh. Recommend computing the
   book's hash only when the stored run has a `SourceLayout` (old runs and no-run projects never pay), on top of the
   §4 "measure in Phase 4" note.

`DriftSteps.cs` is in §2, but the reason (fixtures without a book) is not; the "book with shifted chunks" example of
`Run.SettingsDrift` also needs a book fixture whose reading changes, which no step can produce today (the reader is
static). Recommend: the step writes the run file with a deliberately different `SourceLayout` value
("Given the run was started with another source layout"), so no reader change is needed to test drift.

### F3 — High — Source paragraph / chapter positions are not output positions

`TocEntry` targets (chapter, paragraph) in the **source** book. Three things move that position before it reaches
`EpubWriter`:

- `Chunker.SplitLong` cuts a paragraph longer than `ChunkWords` into several sentence groups; from then on the chunk
  paragraph index of every later paragraph in the chapter differs from the source index. `SourceChunk` keeps only the
  joined text, so "a target is mapped to (chunk, index in chunk)" (§3.4) has nothing to map with.
- `OutputBuilder.Write` groups only the chunks present in the store: an untranslated chapter disappears, so output
  chapter `ch002.xhtml` can be source chapter 5; a partly translated chapter starts later than its source.
- `ResponseCleaner.SplitParagraphs` of the translation can give another count (already handled by the
  "same count, else first paragraph" fallback).

Also unstated: whether `id="p{chapter}-{paragraph}"` uses 0- or 1-based numbers and source or output positions.

Fix (recommended): `BookSource.Load` keeps, per chunk, the source paragraph index of each chunk paragraph (the first
piece of a split paragraph carries the index, later pieces none). `OutputToc.Resolve` returns **output** positions:
the index of the chapter in the written chapter list and the paragraph index inside the written chapter (sum of the
translated paragraph counts of the earlier present chunks + index in the chunk). `EpubWriter` then only sees output
positions and stays format-blind. Examples in F23.

### F4 — High — Cut `nav` labels written by `EpubWriter` always differ

`EpubWriter` writes each `nav` label as the chapter's first paragraph cut to 60 characters plus `…`
(`EpubWriter.cs:38`). With the new `EpubReader`, that `nav` becomes the source TOC; a cut label never equals its
target (§3.3 compares whole text), so a label chapter appears. Consequences:

- every test fixture built with `EpubWriter` whose first paragraph is over 60 characters gets one more chunk:
  `Given a book with chunks of "10", "100" words` (`Run.feature:171`, `Translation.feature:137`) goes from 2 to 3
  chunks; progress and request counts in those scenarios change;
- re-translating a book the app wrote (or any EPUB whose tool shortens nav labels, which is common) pays an extra
  chunk of labels that only repeat the chapter openings.

Fix (recommended): a label that ends in `…` or `...` and whose rest is a prefix of the target paragraph (same
whitespace rule) counts as equal; the output label is then the translated paragraph cut the same way. Add the
example to `Chunking.TocLabels` and `Output.Toc` (proposed rule wording below; the user decides).

### F5 — Medium — Ids on wrapping elements and empty anchors between blocks are lost

§3.2: "each block records the ids of itself and its descendants". Real `nav` / NCX hrefs often target:

- a wrapper around many blocks: `<section id="ch1">`, `<div id="part2">`, `<body id="c03">`;
- an empty anchor between blocks: `<a id="page_12"/>` or `<span id="x"/>` directly in `body` or a `div`.

Neither is a block or inside one, so the entry has "no target in the book" and is dropped (its children moved up).
For many EPUBs that removes most of the TOC.

Fix: an id on an element that contains blocks targets its first block; an id on an element outside every block
targets the next block in reading order (the page's last block if none follows). Add both to `Reading.Toc`.

### F6 — Medium — Named HTML entities make `XDocument` fail

EPUB 2 pages declare the XHTML 1.1 DTD and use `&nbsp;`, `&mdash;`, `&hellip;`. With DTD processing ignored, an
undeclared entity is an `XmlException`, so the page silently falls back to `HtmlToParagraphs`: no notes, no ids, TOC
entries into it target its first paragraph. That is a large share of real EPUBs, and the user sees no sign of it.

Fix: before parsing, replace named entity references other than the five XML ones (`amp`, `lt`, `gt`, `quot`,
`apos`) with their characters (`WebUtility.HtmlDecode` on each `&name;` match). Example: a page with `&nbsp;` and a
noteref still yields `"Jung[^1] wrote."`.

### F7 — Medium — `Reading.EpubParagraphs` no longer tests the real EPUB path

`ReadingSteps.WhenXhtmlIsSplit` calls `BookReader.HtmlToParagraphs`, which after this change is only the fallback for
pages that are not XML. The real path is `XhtmlBlocks.Parse`. §3.2 claims "blocks are the same elements
`HtmlToParagraphs` splits on", but the two algorithms differ (closing tags vs element tree), e.g. text directly in a
`div` before a nested `p`, `br` handling, `head`/`script`/`style`. Any difference shifts chunks of existing projects.

Fix: run the `Reading.EpubParagraphs` examples through `XhtmlBlocks.Parse` (and keep one scenario for the fallback),
and add `XhtmlBlocks.cs` / `ReadingSteps.cs` changes to the relevant task. State in §3.2: "for a page without notes,
`XhtmlBlocks` gives the same paragraphs as `HtmlToParagraphs`".

### F8 — Medium — A heading with a footnote mark never equals its label

`NoteCollector` puts `[^n]` into the heading paragraph (`Introduction[^1]`); the DOCX/Markdown TOC label (and an EPUB
`nav` label) is `Introduction`. §3.3 compares whole text, so the label goes to the label chapter, and the output label
built from the translated heading would carry the mark (`Bevezetés[^1]`).

Fix: compare with `[^n]` marks removed; an output label taken from a translated paragraph drops its marks.

### F9 — Medium — A note referenced twice: duplicate ids or a visible `[^n]`

§3.2: "a body referenced twice is written once, with the first number, the second mark repeats it". §3.4 renders each
mark as `<a … id="ref{n}">`:

- both references in one chapter → two elements with `id="ref1"`: invalid XHTML (epubcheck error);
- the second reference in another chapter → no note in that chapter → the mark stays plain text, the reader sees
  `[^1]`.

Fix (recommended, simplest): `NoteCollector` gives every reference its own number and writes the note once per
reference. Repeats are rare, the special case disappears, and "each once" in `Translation.FootnoteMarks` becomes true
(F10). Alternative: only the first mark of a number per chapter gets the `id`, and a mark whose note is in another
chapter links to `chNNN.xhtml#fn{n}`; this needs the writer to know every chapter's notes.

### F10 — Medium — What `FootnoteMarkCheck` counts is undefined

`FootnoteMarks.Find` excludes "a leading note mark"; §3.3 says the check compares "the multisets of `[^n]` marks" of
source and translation but not whether it splits into paragraphs and whether leading note marks count. If they do not
count, a translation that drops or changes the `[^1] ` in front of a note passes silently and the note becomes plain
text in the output. A chunk holding a reference and its note has `[^1]` twice in the source; with F9 not fixed, a
repeated reference does too, which contradicts the rule wording "each once".

Fix: the check counts every mark in the chunk, leading note marks included, and compares counts per number. Wording
proposal below (user decides).

### F11 — Medium — Issue decision 6 contradicts the spec

`001 issue.md` decision 6: "the mark count of a chunk is checked after translation (**retry on mismatch**)". `spec.md`
§3.3 and §5: warning, no retry, "(decided)". §4 also cites "Phase 1 open question 3" (literal `[^1]` not escaped),
which is recorded nowhere. Recommend adding a decision 12 to the issue file: "Footnote marks: warning only, no retry
(like the paragraph count); a literal `[^n]` in the source is not escaped." The issue file is the record Phase 4
reviews against.

### F12 — Medium — `BookSource` never calls `EnsureSameLayout`

`StringTableSource` guards `CheckEdit`, `CheckLine`, `WriteOutput` and `FindSuspects` with `EnsureSameLayout`
(the `Run.SettingsDrift` scenario "rebuilding the output is refused with 'reset the run'"). `BookSource.CheckEdit` and
`WriteOutput` do not. With a book layout, a rebuild after a reader change still maps old chunk files to new chunk ids,
which is exactly the drift the hash exists to catch. Also, the `EnsureSameLayout` message "The batches changed since
the run started" names string tables only (like the `RunRestore` message the spec does change).

Fix: `BookSource.CheckEdit` and `OutputBuilder.Write` call `EnsureSameLayout`; its message becomes "The chunks of the
source changed since the run started; reset the run." (`ChunkedBook.cs`, `TranslationSource.cs` are already in §2).

### F13 — Low — "Stored side (`this`)" depends on the caller

`RunManifest.Drift` and `TranslationRun.OpenManifest` call `stored.Diff(current)`, but `RunRestore` calls
`current.Diff(was)` (harmless there because it passes `was.SourceLayout`). A rule that depends on the receiver is easy
to break. Recommend: compare `SourceLayout` only when **both** sides have one. Same result for every current caller,
and it covers F2's "missing file → null".

### F14 — Low — `OutputTocEntry` duplicates `TocEntry`

`OutputTocEntry(Label, Level, Chapter, Paragraph)` has the shape of `TocEntry`, lives in `Translation`, and
`EpubWriter` (in `Books`) would take it: `Books` would depend on `Translation`, today it is the other way round.
Recommend: `OutputToc.Resolve` returns `IReadOnlyList<TocEntry>` in output positions (F3), and the writer signature is
`EpubWriter.Write(path, title, langCode, authors, chapters, IReadOnlyList<TocEntry>? toc = null)`. The optional
parameter keeps `RunSteps.cs` (three calls), `OutputSteps.cs` and the test fixtures unchanged; if it is required
instead, `RunSteps.cs` must be added to §2.

### F15 — Low — Reading diagram does not match §3.2

§3.2: DOCX and Markdown go blocks → `HeadingChapters` → `NoteCollector` → `Book`; EPUB resolves the TOC after
`NoteCollector`. The diagram draws `HeadingChapters → Book` and `NoteCollector → Book` side by side, and has a
`[PdfReader]` component that §2 does not create (PDF stays in `BookReader`). Proposed change below.

### F16 — Low — `LayoutHash` definition and stale comments

"SHA-256 of every chunk's id and text, joined" has no separator, so two layouts can hash alike in theory. Recommend the
same pattern as `StringBatcher.Hash` (incremental hash, id and text each followed by a `\0`), and state that label
chunks are included. The doc comments that say a book has no layout (`ITranslationSource.LayoutHash` "Null for a
book", `EnsureSameLayout` "A book has no plan, so it always passes", `LayoutHashOf` "a book has none, so it is not
read") must change with the code; add that to the `TranslationSource.cs` line of §2.

### F17 — Low — Label chunks in the UI

`ProjectService.AnalyzeAsync` reports `book.Chunks.Count` (label chunks included) next to `Book.Chapters.Count` and
the word count (labels excluded). The Review tab (`ReviewAsync`) lists the label chunks as chapter N+1, which the book
does not have. Neither is wrong, but the spec should say it is intended. Recommend: accept, and name it in §4; add
`ProjectService.cs` `AnalyzeAsync` to the "checked only" line of §2.

### F18 — Low — DOCX text boxes and container elements

A text box is a `w:txbxContent` with its own `w:p` elements inside a run of an outer `w:p`, usually twice: in
`mc:Choice` and again in `mc:Fallback`. "Each `w:p` is a block, text from its runs" reads the text box twice (once
per copy) and, if the outer paragraph takes descendant `w:t`, a third time. Also unnamed: `w:hyperlink`, `w:smartTag`,
`w:fldSimple` and non-TOC `w:sdt` hold runs whose text must be kept; "`w:instrText`-free runs" is unclear (meant: field
codes in `w:instrText` are skipped, the field result is kept).

Fix: a paragraph's text is the `w:t` of its own runs, not of nested paragraphs; `mc:Fallback` is skipped; text-box
paragraphs are blocks of their own (or skipped: decide). One `Reading.DocxParagraphs` example: a text box → read once.

### F19 — Low — Notes file with a heading; TOC entries to moved notes

The example "`sup` link to a Notes file → … Notes chapter gone" holds only for a notes file without a heading. A
typical `notes.xhtml` starts with `<h1>Notes</h1>`: that paragraph stays, so a one-paragraph chapter "Notes" remains
(and its `nav` entry still targets it). Also unstated: a TOC entry whose target paragraph was moved away as a note.
Recommend: accept the leftover heading chapter (state it in the example), and drop a TOC entry whose target moved as a
note.

### F20 — Low — Encoding wording

Decision 5 accepts UTF-16 by its BOM, but the `Projects.Storage` addition says "not UTF-8 text is refused" and the
message says "save it as UTF-8". A UTF-32 LE BOM (`FF FE 00 00`) starts like the UTF-16 LE one and would be read as
UTF-16 with NUL characters. Recommend: refuse a UTF-32 BOM with the same message, add the example `FF FE 00 00` →
refused, and the wording proposal below.

### F21 — Low — No release note in the repo

§4 mitigates the half-translated-project risk with "the release note says to finish or reset such runs". The repo has
no release notes (only `docs/user-guide.md` and `README.md`). Name the place (recommend a short paragraph in
`docs/user-guide.md`, added to §2) or drop the mitigation and keep "accepted risk".

### F22 — Low — Simplifications and one edge

- `MarkdownReader` cuts the front matter off before parsing and also enables `UseYamlFrontMatter`; one of the two is
  enough (keep the cut: `FrontMatter` is line-based anyway).
- `Reading.SourceAuthors` restates EPUB/PDF author reading that `Output.Authors` already covers; either limit the new
  rule to DOCX, Markdown and TXT, or move the EPUB/PDF scenarios. Not a blocker.
- A DOCX/Markdown paragraph that starts with a reference (rare: a footnote reference as first run) becomes
  `[^1] text`, which `FootnoteMarks.NoteNumber` takes for a note paragraph and the writer renders as an `aside`.
  Recommend `NoteCollector` refuses that shape by putting a no-break space before such a leading mark, or accept and
  list it in §4.

### F23 — Medium — Missing examples

Rows to add to §5 (the user approves rule wording; these are examples only):

| Rule ID | Example (input → expected) | Finding |
|---|---|---|
| `Run.SettingsDrift` | old run file (`SourceLayout` null), book → restore reports nothing | F1 |
| `Run.SettingsDrift` | run with another source layout, book → rebuilding the output is refused with "reset the run"; saving an edit is refused | F12 |
| `Run.SettingsDrift` | no source file, run file with layout → changed settings (none), no error | F2, F13 |
| `Reading.Toc` | nav href `c2.xhtml#ch2`, id on `<section>` around 3 paragraphs → chapter 2, paragraph 1 | F5 |
| `Reading.Toc` | nav href `c2.xhtml#pg12`, `<a id="pg12"/>` between paragraphs 2 and 3 → paragraph 3 | F5 |
| `Reading.Footnotes` | page using `&nbsp;` with a noteref → `"Jung[^1] wrote."` | F6 |
| `Reading.Footnotes` | one note referenced twice → `[^1]`, `[^2]`, two notes (if F9 fix taken) | F9 |
| `Reading.DocxParagraphs` | text box in `mc:Choice` + `mc:Fallback` → its text once | F18 |
| `Chunking.TocLabels` | label `"Word word…"`, target `"Word word word word"` → no extra chapter | F4 |
| `Chunking.TocLabels` | label `"Introduction"`, target `"Introduction[^1]"` → no extra chapter | F8 |
| `Output.Toc` | chapter 1 not translated, entry targets chapter 2 → link to `ch001.xhtml#p…` | F3 |
| `Output.Toc` | paragraph 1 split by the chunker, entry targets paragraph 2 → id on the translated paragraph 2 | F3 |
| `Output.Toc` | entry whose chunk is not translated → left out | §3.4 |
| `Output.Toc` | levels 1, 3 → the level-3 entry nested once under the level-1 entry | §3.4 |
| `Output.Footnotes` | `"a[^1] b[^1]"` with note `[^1]` in the chapter → one `id="ref1"` (if F9 alternative is taken) | F9 |
| `Translation.FootnoteMarks` | source `"a[^1]\n\n[^1] Note."` → translation `"x[^1]\n\nNote."` → `"Footnote marks: missing [^1]"` | F10 |
| `Projects.Storage` | bytes `FF FE 00 00 41 00 00 00` → refused `"not UTF-8 text"` | F20 |

## Proposed spec changes

Wording of rules belongs to the user: the rule-description diffs below are proposals, not applied.

### §2 Affected Files

```diff
 - `src/BookTranslator.Core/Translation/TranslationSource.cs` — `LayoutHashOf` and `EnsureSameLayout` cover books.
+  `LayoutHashOf` returns null when the book file is missing; the "null for a book" doc comments change;
+  the `EnsureSameLayout` message names chunks, not batches.
-- `src/BookTranslator.Core/Translation/RunFingerprint.cs` — a stored `null` `SourceLayout` is not compared.
-- `src/BookTranslator.Core/Translation/RunRestore.cs` — the layout message no longer names string tables only.
+- `src/BookTranslator.Core/Translation/RunFingerprint.cs` — `SourceLayout` is compared only when both sides have one.
+- `src/BookTranslator.Core/Translation/RunRestore.cs` — the layout is compared only when the run has one; the message
+  no longer names string tables only.
-- `src/BookTranslator.Core/Translation/OutputToc.cs` — resolves source TOC entries to translated labels and output
-  paragraph positions.
+- `src/BookTranslator.Core/Translation/OutputToc.cs` — resolves source TOC entries to translated labels and output
+  positions (index in the written chapter list, index in the written chapter); returns `TocEntry`.
 App — modify:
 - `src/BookTranslator.App/Services/ProjectService.cs` — line 122, source Markdown: unchanged call, checked only
   (note paragraphs render as `[^n]: text` there too).
+  `AnalyzeAsync` chunk count and `ReviewAsync` include the label chunks: checked only.
+- `src/BookTranslator.App/Services/JobService.cs` — `Drift` / `RestoreSettings`: unchanged calls; the book is read only
+  when the run has a layout (checked).
+- `docs/user-guide.md` — finish or reset runs started before this version (if the §4 mitigation stays).
 Tests:
-- `tests/BookTranslator.Specs/Steps/ReadingSteps.cs`, …
+- `tests/BookTranslator.Specs/Steps/ReadingSteps.cs` — the `Reading.EpubParagraphs` examples also run through
+  `XhtmlBlocks.Parse`; `DriftSteps.cs` — run files with a given source layout (scenarios have no book file), …
```

### §3.2 Reading

```diff
-  parsed with `XDocument` (DTD processing ignored); a page that is not well-formed XML falls back to today's
-  `HtmlToParagraphs` with no ids and no notes. Blocks are the same elements `HtmlToParagraphs` splits on; each block
-  records the `id`s of itself and its descendants.
+  named HTML entities other than the five XML ones are replaced by their characters, then the page is parsed with
+  `XDocument` (DTD processing ignored); a page that is still not well-formed XML falls back to today's
+  `HtmlToParagraphs` with no ids and no notes. For a page without notes the blocks give the same paragraphs as
+  `HtmlToParagraphs`. Each block records the `id`s of itself and its descendants; an id on an element that contains
+  blocks belongs to its first block; an id outside every block belongs to the next block.
-  w:body` in document order: each `w:p` (also inside tables) is a block; text from `w:t` and `w:instrText`-free runs,
+  w:body` in document order: each `w:p` (also inside tables) is a block; its text is the `w:t` of its own runs
+  (also inside `w:hyperlink`, `w:smartTag`, `w:fldSimple`, non-TOC `w:sdt`), not of nested paragraphs; field codes
+  (`w:instrText`) and `mc:Fallback` are skipped;
-  order; a body referenced twice is written once, with the first number, the second mark repeats it. A body no one
+  order; a body referenced twice is written once per reference, each with its own number. A body no one
-  dropped; TOC targets are computed after this step.
+  dropped; TOC targets are computed after this step; a TOC entry whose target moved as a note is dropped.
-  parses the rest; footnote references … Markdig (`UseYamlFrontMatter`, `UseFootnotes`)
+  Markdig (`UseFootnotes`) parses the rest; …
```

### §3.3 Chunking and translation

```diff
-`BookSource.Load` chunks the chapters as today. It then compares each `TocEntry.Label` with its target paragraph
-(whitespace runs collapsed, trimmed, ordinal).
+`BookSource.Load` chunks the chapters as today and keeps, per chunk, the source paragraph index of each chunk
+paragraph (a paragraph split by the chunker: its first piece). It then compares each `TocEntry.Label` with its target
+paragraph (`[^n]` marks removed, whitespace runs collapsed, trimmed, ordinal). A label ending in `…` or `...` whose
+rest is a prefix of the target counts as equal.
-`LayoutHash` of a book = SHA-256 of every chunk's id and text, joined, lower-case hex.
+`LayoutHash` of a book = SHA-256 over every chunk (label chunks included) of its id and text, each followed by `\0`,
+lower-case hex.
-(order free): `"Footnote marks: missing [^2]"`, …
+(order free; every mark of the chunk counts, the leading mark of a note paragraph too): `"Footnote marks: missing [^2]"`, …
+`BookSource.CheckEdit` and `OutputBuilder.Write` call `EnsureSameLayout` first, like `StringTableSource`.
```

### §3.4 Output

```diff
-public sealed record OutputTocEntry(string Label, int Level, int Chapter, int Paragraph);
-public static IReadOnlyList<OutputTocEntry> Resolve(BookSource source, ChunkStore store);
+public static IReadOnlyList<TocEntry> Resolve(BookSource source, ChunkStore store);  // output positions, 0-based
-A target is mapped to (chunk, index in chunk).
+A source target is mapped to (chunk, index in chunk) through the per-chunk paragraph indices of §3.3, then to the
+output position: the chapter's index among the written chapters, and the paragraph's index in the written chapter.
+A label taken from a translated paragraph drops its `[^n]` marks; a cut label (`…`) is cut the same way.
-`EpubWriter.Write(path, title, langCode, authors, chapters, toc)`:
+`EpubWriter.Write(path, title, langCode, authors, chapters, IReadOnlyList<TocEntry>? toc = null)`:
-- every paragraph targeted by the TOC gets `id="p{chapter}-{paragraph}"`;
+- every paragraph targeted by the TOC gets `id="p{chapter}-{paragraph}"` (output positions, 1-based);
```

### §3.5 Drift

```diff
-`TranslationSources.LayoutHashOf` loads books too. `RunFingerprint.Diff` compares `SourceLayout` only when the stored
-side (`this`) has one. `EnsureSameLayout` passes when the stored layout is null.
+`TranslationSources.LayoutHashOf` loads books too (null when the book file is missing). `RunFingerprint.Diff` compares
+`SourceLayout` only when both sides have one. `EnsureSameLayout` passes when the stored layout is null, and
+`RunRestore` compares the layout only when the run has one.
```

### §4 Edge cases (additions)

```diff
+- **Label chunks in the UI:** the chunk count of the Source tab and the Review tab include them (chapter N+1).
+- **Notes file with a heading:** its heading stays as a one-paragraph chapter.
+- **Reference at the start of a paragraph:** read as a note paragraph (accepted, rare) — or see F22.
+- **UTF-32 BOM:** refused like invalid UTF-8.
```

### §6 Reading diagram

```diff
 package "BookReader.Read (by extension)" {
   [EpubReader] --> [XhtmlBlocks]
   [DocxReader] --> [HeadingChapters]
   [MarkdownReader] --> [HeadingChapters]
   [MarkdownReader] --> [FrontMatter]
   [MarkdownReader] --> [StrictText]
   [PlainTextReader] --> [StrictText]
-  [PdfReader]
+  [PDF (in BookReader)] as Pdf
 }
 [EpubReader] --> [NoteCollector]
-[DocxReader] --> [NoteCollector]
-[MarkdownReader] --> [NoteCollector]
+[HeadingChapters] --> [NoteCollector]
 [NoteCollector] --> [Book]
-[HeadingChapters] --> [Book]
 [PlainTextReader] --> [Book]
-[PdfReader] --> [Book]
+Pdf --> [Book]
```

### Rule wording proposals (user decides)

```diff
-- `Translation.FootnoteMarks` — A translated chunk should hold the same footnote marks as its source, each once; the
-  order may change. A missing, extra or doubled mark gives a warning.
+- `Translation.FootnoteMarks` — A translated chunk should hold the same footnote marks as its source, each as many
+  times; the order may change. A missing, extra or doubled mark gives a warning.
-- `Chunking.TocLabels` — The table of contents labels that differ from their target paragraph form an extra chapter
+- `Chunking.TocLabels` — The table of contents labels that differ from their target paragraph (footnote marks
+  ignored; a label cut with an ellipsis matches the paragraph it begins) form an extra chapter
-- `Projects.Storage` — … A `.md` or `.txt` file that is not UTF-8 text is refused.
+- `Projects.Storage` — … A `.md` or `.txt` file that is not UTF-8 text (or UTF-16 with its byte order mark) is refused.
-- `Reading.Toc` — … A link into a file targets the paragraph holding that id, a link to a file its first paragraph.
+- `Reading.Toc` — … A link into a file targets the paragraph holding that id (an id around several paragraphs: the
+  first; an id between paragraphs: the next), a link to a file its first paragraph.
```

## Next step

Back to Phase 1: the user decides which findings to accept (F1–F4 recommended as they stand; F9 has two options) and
approves the rule wording; the accepted changes go into `spec.md` and decision 12 into `001 issue.md` (F11). Then
Phase 2.
