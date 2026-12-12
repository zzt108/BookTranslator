# Spec — PDF reading

Status: Phase 1, revised after the Phase 1b review (`spec-review.md`, findings 1–10 accepted, 8 only as a documented
edge case). Rule wording: `Reading.PdfParagraphs`, `Reading.PdfPageJoin`, `Run.SettingsDrift` approved 2026-12-12;
`Reading.PdfHeadings` revised wording and `Reading.PdfRunningHeaders` approved 2026-12-12. Phase 1 done.

## 1. Context & Goal

`BookReader.ReadPdf` splits every PDF page into paragraphs on its own, so a page end always ends a paragraph. In the
"Holotropic Mind" run 34 of 121 chunk boundaries cut inside a sentence, at least 8 visibly wrong in the Hungarian
output, and the model's re-merging of the fragments raised a `Paragraph count` warning on 80 of 120 chunks
(`.doc/26-12-12 Holotropic run analysis/analysis.md` F1, F2).

Goal (design S1 from `roast.md`, scope as decided in `001 issue.md`):
- A paragraph that runs over a page end stays one paragraph: the last paragraph of a page is joined with the first of
  the next page with text when it does not end a sentence and neither is a heading.
- Running headers and footers (a first or last line of a page repeated on a nearby page) are dropped, so they neither
  stay in the text nor block the join.
- A heading (a short line without a sentence end that starts a paragraph) is its own paragraph instead of merging into
  the text that follows, also when it is the last line of a page.
- Chinese PDFs: Chinese sentence ends count, the upper-case test is skipped, lines are joined without a space.
- The `OceanofPDF.com` watermark token is removed; a soft hyphen (`U+00AD`) at a line end is de-hyphenated like `-`.
- Existing PDF runs (read by the old reader) are detected as drift through a PDF reader version in the run fingerprint;
  their stored chunks are left alone until "Re-run from scratch". The old algorithm is not kept.

Principle: a split **between** sentences is harmless for translation, a split **inside** one is damage. The reader joins
only where a sentence is clearly unfinished.

Out of scope, each a feature of its own (backlog): footnotes of a PDF (moved out of the text so the join can step over
them), a table of contents for a PDF from headings or the printed contents page. Accepted leftovers (backlog "PDF
leftovers after the page-end fix"): a Chinese page ending inside a quote; a page number glued to the end of a text
line (`… Discourse on the 58`).

## 2. Affected Files

Production (`src/BookTranslator.Core`):
- `Books/BookReader.cs` — `Read(path, pagesPerChapter, rules)`; `ReadPdf` reads all pages first, then
  `PdfPagesToParagraphs`, then builds chapters and `pageStarts`; `PdfTextToParagraphs(string)` is replaced by
  `PdfPagesToParagraphs`; new `PdfParagraph` record; new constant `PdfReaderVersion = 2` and
  `PdfReaderVersionFor(string sourceFile) : int?` (the one place that decides "is a PDF", case-insensitive).
- `Books/TextRules.cs` — `EndsSentence(string)`, `StartsParagraph(string)`; `SentenceGlue` (exists) is the line glue.
- `Translation/ChunkedBook.cs` — `BookSource.Load` passes `TextRules.For(project.From)` to `BookReader.Read`;
  `BookSource.ReaderVersion` from `BookReader.PdfReaderVersionFor(project.SourceFile)` (the private constructor and its
  one call change).
- `Translation/TranslationSource.cs` — `ITranslationSource.ReaderVersion` (`int?`); `EnsureSameLayout` also refuses a
  different reader version, before the layout check.
- `StringTables/StringTableSource.cs` — `ReaderVersion => null`.
- `Translation/RunFingerprint.cs` — new field `int? PdfReader = null`; `Create` sets it with `PdfReaderVersionFor`;
  `Diff` reports `PdfReader`.
- `Translation/RunRestore.cs` — one "not restorable" condition for a changed layout or a changed reader version.
- `Projects/ProjectStore.cs:92` — `EnsureBook` passes `TextRules.Spaced` (it only checks that a book has text).

Callers checked, no change beyond the new argument or none (Phase 1b grep): `RunSettings.cs` (`Create`),
`TranslationRun.cs:356` (`Create`), `JobRunner`/`JobService` (`EnsureNoDrift`), `ProjectService.cs:151`
(`EnsureSameLayout`). No other caller of `BookReader.Read`, `PdfTextToParagraphs` or `new RunFingerprint`; no
`ITranslationSource` fake in the tests; the App project calls none of them.

Tests (`tests/BookTranslator.Specs`):
- `Features/Reading.feature` — `Reading.PdfParagraphs` changed; new `Reading.PdfRunningHeaders`,
  `Reading.PdfHeadings`, `Reading.PdfPageJoin`; one scenario added under `Reading.Toc`.
- `Features/Run.feature` — `Run.SettingsDrift` changed (reader version scenarios).
- `Steps/ReadingSteps.cs` — the page step gets an optional `page` column; it calls `PdfPagesToParagraphs` with
  `TextRules.For(context.Project.From)`; `BookReader.Read` at `:70`, `:79` with `TextRules.For(context.Project.From)`,
  at `:64` (EPUB) with `TextRules.Spaced`.
- `Steps/ProjectSteps.cs:69` — `BookReader.Read(..., TextRules.For(project.From))`.
- `Steps/DriftSteps.cs` — "the run was read by the first PDF reader".
- `Steps/PdfSteps.cs` — no change: one line per page is enough for the chapter and bookmark scenarios.
- `.doc/rules-overview.md` — regenerated.

## 3. Architecture & Data Flow

### Reading a PDF

```
BookReader.Read(path, pagesPerChapter, rules)
  └─ ReadPdf
       1. per page (empty ones included): text = ContentOrderTextExtractor.GetText(page)
       2. PdfPagesToParagraphs(pageTexts, rules) -> List<PdfParagraph(Text, Page)>
       3. chapters: every pagesPerChapter pages, by PdfParagraph.Page
       4. pageStarts[p] = index of the first paragraph with Page >= p, one entry per page (AddBookmarks unchanged)
```

`public static List<PdfParagraph> PdfPagesToParagraphs(IReadOnlyList<string> pageTexts, TextRules rules)`, with
`public sealed record PdfParagraph(string Text, int Page)` (page 1-based; one text per page of the document, empty
pages included). The heading flag lives in a private working type of the stitch. Steps:

1. **Clean** each page: remove the `OceanofPDF.com` token (case-insensitive) from any line; a line that was not empty
   and is empty after that is dropped (so the watermark leaves no paragraph break); drop bare 1–4 digit lines (page
   numbers, as today).
2. **Running headers and footers**: the first and the last non-empty line of each cleaned page are compared, with every
   digit run replaced by `#` and white space collapsed, with the first (resp. last) non-empty line of the pages up to
   2 before and 2 after it. A line equal to one of them is dropped on both pages. "Up to 2 pages" covers odd/even
   headers; a chapter heading such as `Chapter 1` / `Chapter 2` on chapter openers many pages apart is kept.
3. **Full-line width** per page = 80th percentile of its cleaned line lengths (as today), computed in a first pass over
   all cleaned pages. A page with fewer than 5 non-empty lines uses the median of the widths of the pages with 5 or
   more; when there is no such page it uses its own value. (The fallback never uses another sparse page.)
4. **Split** each page as today, with the language: a paragraph ends before a line when the previous line ends a
   sentence (`rules.EndsSentence`), is short (< 75 % full) and the line starts a paragraph (`rules.StartsParagraph`);
   an empty line always ends one. Lines are joined with `rules.SentenceGlue`; de-hyphenation (Latin only) when the
   previous line ends in `-` or a soft hyphen `U+00AD` and the line starts lower-case (the hyphen is removed).
5. **Heading**: a line that starts a paragraph (the first line of the page, a line after an empty line, or a line after
   one that ended a paragraph by the rule in step 4), is shorter than 50 % of full width, has no sentence end, does not
   end in `-` or `U+00AD`, does not itself start in lower case (added after Phase 4, `review.md` F1) and is not
   followed by a line starting in lower case (added in Phase 3, `manual-check.md` M1), is a paragraph of its own: the next line starts a new paragraph. A page with only one
   non-empty line never has a heading (its line is the full width), unless the fallback of step 3 applies.
6. **Stitch**: for each page with paragraphs, its first paragraph is appended to the last paragraph so far (on the
   previous page with text) when that one does not end a sentence and neither is a heading. Glue: de-hyphenation as in
   step 4, else `rules.SentenceGlue`. The joined paragraph keeps the page of its first line. There is no limit on a
   chain of joins (see §4, long chains).

`TextRules` additions (language knowledge stays in one place):
- `EndsSentence(string line)`: Latin `[.!?…:”"’)\]»›]$` (today's set plus closing `)`, `]`, `»`, `›`); Chinese also
  `[。！？…」』”’）》]$`.
- `StartsParagraph(string line)`: Latin `^[\p{Lu}"“‘'\-–—]` (as today); Chinese always true.

### Reader version and drift

- `BookReader.PdfReaderVersion = 2` (version 1 = the reader before this feature);
  `BookReader.PdfReaderVersionFor(sourceFile)` = `PdfReaderVersion` for a `.pdf` extension (case-insensitive), else
  `null`. Used by `RunFingerprint.Create`, `RunRestore` and `BookSource`.
- `RunFingerprint.Diff(other)`: receiver = the stored fingerprint, argument = the current one (as in
  `RunManifest.Drift` and `OpenManifest`). When `other.PdfReader is { } now && (PdfReader ?? 1) != now`, it adds
  `"PdfReader"`. A non-PDF run never reports it (current is null). A stored PDF run without the field counts as 1.
- `RunRestore.Matches` (profile choice) calls `Create(...).Diff(was)` with the new fingerprint as receiver, where the
  PDF check never fires; that is intended (profile matching must not depend on the reader) and gets a comment.
- `RunRestore`: one condition for both reasons — the layout changed, or
  `PdfReaderVersionFor(restored.SourceFile) is { } now && (was.PdfReader ?? 1) != now` — adds "The chunks of the source
  changed (new app version); reset the run." once.
- `ITranslationSource.ReaderVersion` (`BookSource`: `PdfReaderVersionFor(project.SourceFile)`; `StringTableSource`:
  null). `EnsureSameLayout` throws, before the layout check, when `source.ReaderVersion is { } now` and the stored
  run's `(Fingerprint.PdfReader ?? 1) != now`: "The PDF reader changed since the run started (new app version); reset
  the run." This guards Review, edits, output rebuild and the run itself, which `LayoutHashOf` cannot do for a run that
  recorded no layout.
- A run with a recorded layout whose reader changed reports both `SourceLayout` and `PdfReader`; a run without a
  layout (all PDF runs before 2026-12-11) reports `PdfReader` only.

SOLID notes: the language knowledge moves into `TextRules` (single place for sentence ends); "is a PDF" is decided in
one method (`PdfReaderVersionFor`). `BookReader` stays a static reader with one public seam per step. The version is a
fingerprint field like `SourceLayout`, so the existing drift UI (`RunTab.razor:115`) shows it without change. No new
abstraction for a single reader (YAGNI, You Aren't Gonna Need It).

## 4. Edge Cases & Risks

- **Old PDF projects** (`the-holotropic-mind-…`, `holotropic-task7-copy`, `antwort-auf-hiob-…` and any other PDF
  project with a run): after the update, Review, edits, output rebuild and Retranslate are refused until "Re-run from
  scratch" (Repair exists only for string tables). The written output files stay; the old chunks go to
  `archive\<timestamp>\`. A PDF project without a run is unaffected.
- **Non-PDF runs** (EPUB, DOCX, MD, TXT, XML): never report `PdfReader`; JSON of an old `run.json` reads a missing
  `pdfReader` as `null` (`JsonSerializerDefaults.Web`); covered by a scenario.
- **Running headers**: a header that differs on every page (title plus a varying word) is not detected and then counts
  as a heading, blocking the join on that page. A real first/last line equal to the one on a page up to 2 away is
  dropped (e.g. a repeated `* * *` separator) — harmless for translation.
- **Chapter headings** on chapter openers more than 2 pages apart are kept, even when only a digit differs.
- **Empty pages**: skipped by the stitch (the next page with text is used); `pageStarts` of an empty page points at
  the next paragraph (existing bookmark behaviour).
- **A page that is all continuation**: its bookmark targets the next paragraph that starts on or after it.
- **Chapter boundary**: a paragraph that starts on the last page of a chapter and continues on the next page stays
  wholly in the earlier chapter; a chapter whose pages are all continuation is not created (as an empty chapter is not
  created today).
- **Wrong join**: a list item without punctuation at a page end followed by text is joined (minor, accepted).
- **Long chains**: a run of pages that never ends a sentence (index, list, poem, table) is stitched into one paragraph
  and the chunk is marked oversized (`Chunker` never splits inside a paragraph). Accepted; the manual check lists the
  longest paragraph of each book (in words).
- **Missed join**: a footnote at a page bottom (it ends a sentence; separate feature), a Chinese quote end (accepted).
- **Hyphen**: a short heading-like line ending in `-` or `U+00AD` is not a heading; a page ending in either followed by
  a lower-case start is de-hyphenated.
- **Memory**: page texts of the whole book are held at once (plain text, a few MB at most).
- **Null/culture**: regexes use culture-free character classes; `rules` is a required parameter (`TextRules.Spaced`
  for callers without a language).
- **Concurrency**: none new; `BookReader` stays stateless.

## 5. Verification Strategy — Rules & Examples

### Example Mapping

`L` = a line of about 48 characters ending in a word, `L.` = the same ending in a full stop (as in the existing
`Reading.PdfParagraphs` scenarios). `¦` separates pages.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Reading.PdfParagraphs` | Changed | the 4 existing; `"Some text OceanofPDF.com"` → `"Some text"`; lines `"First half of the sentence"`, `"OceanofPDF.com"`, `"second half of the sentence."` → one paragraph; soft hyphen `"blei\u00AD"`, `"ben"` → `"bleiben"`; Chinese: three lines of similar length, the second a short one ending `。` → two paragraphs, lines joined without a space | — | `Reading.feature` |
| `Reading.PdfRunningHeaders` | New | pages `"THE TWO PARADIGMS"`, `L`, `L.` ¦ `"THE TWO PARADIGMS"`, `L.` → the header is gone from both pages; `"Introduction 137"` ¦ `"Introduction 138"` as first lines → gone (digits ignored); `"Chapter 1"` on page 1 and `"Chapter 2"` on page 5 → both kept; a header on pages 1 and 3 (odd/even) → gone | — | `Reading.feature` |
| `Reading.PdfHeadings` | New | page `L.`, empty line, `"A New Section"`, `L.` → 3 paragraphs; page `"A New Section"`, `L.` → 2 (heading at the page start); page `L.`, `"Short end."`, `"A New Section"`, `L.` → 3 (heading after a short sentence end, no empty line); page `L.`, empty line, `"A short-"` → the last line is not a heading; a page of one short line → 1 paragraph; a short line followed by a lower-case line, on the same page or the next → joined; page `L.`, empty line, `"the young Sigmund"`, `"Freud in Vienna."` → 2 (a lower-case line is never a heading) | — | `Reading.feature` |
| `Reading.PdfPageJoin` | New | `"there were"` ¦ `"times that I felt."` → 1 paragraph; `L.` ¦ `"Next one."` → 2; `"said to"` ¦ `"Freud that it was."` → 1 (capital continues); `"trans-"` ¦ `"lation."` → `"translation."`; page 1 `L.`, `"Short end."`, `"The State of Ecstasy"` ¦ page 2 `L.` → 3 paragraphs (a heading at a page end is not joined); empty page between → joined; Chinese one line per page `"他说"` ¦ `"了一句话。"` → `"他说了一句话。"`; source PDF `"Runs"` ¦ `"on."` ¦ `"Next."` with 1 page per chapter → chapters `["Runs on."]`, `["Next."]`; a sparse page uses the book's width: a 5-line page plus a 2-line page whose short first line is a heading by the book's width; page 1 `L` ×4, `"and the theory was developed further by"` ¦ page 2 `"the young Sigmund"`, `"Freud in Vienna."` → 1 paragraph | — | `Reading.feature` |
| `Reading.Toc` | Changed (scenario only) | source PDF `"Runs"` ¦ `"on."` ¦ `"Next."`, bookmark on page 2, 15 pages per chapter → chapter 1, paragraph 2 | — | `Reading.feature` |
| `Run.SettingsDrift` | Changed | a source PDF, a run started, the run read by the first PDF reader → changed `"PdfReader"`, rebuild and edit refused with `"reset the run"`; an EPUB run without a reader version → none; after reset → rebuild not refused; restore of such a run reports `"The chunks of the source changed (new app version); reset the run."` once | — | `Run.feature` |

```gherkin
Rule: Reading.PdfParagraphs
  PDF text is rebuilt into paragraphs: bare page numbers and the OceanofPDF.com watermark are dropped, hyphenated
  words are joined, and a clearly short line that ends a sentence ends the paragraph. In Chinese text the Chinese
  sentence ends count, any line may start a paragraph, and lines are joined without a space.

Rule: Reading.PdfRunningHeaders   (new, approved)
  The first or last line of a page is a running header or footer when the same line, digits ignored, is the first or
  last line of a page up to two pages before or after it; it is dropped from both pages.

Rule: Reading.PdfHeadings   (revised wording, approved; lower-case start added 2026-12-13)
  A single short line without a sentence end that starts a paragraph, does not itself start in lower case and is not
  followed by a line starting in lower case is a heading: it is a paragraph of its own and is never joined with the text after it or across a page.

Rule: Reading.PdfPageJoin
  A paragraph that runs over a page end stays one paragraph: the last paragraph of a page is joined with the first of
  the next page with text when it does not end a sentence and neither is a heading. A joined paragraph belongs to the
  page and chapter where it starts.

Rule: Run.SettingsDrift  (appended sentence)
  ... A PDF book's run records the version of the PDF reader; a run from before that was read by the first version.
  A run read by another version is reported, and its chunks are left alone until the run is reset.
```

Note on `Reading.PdfParagraphs`: the soft hyphen is covered by "hyphenated words are joined"; no wording change.

Scenarios use the existing vocabulary: "a PDF page with the lines", "the page is split into paragraphs", "the
paragraphs are", "a source PDF with the pages", "the PDF bookmarks", "the source book is read with N pages per
chapter", "the chapters are", "the table of contents is", "the project translates from {} to {}", "the changed
settings are", "rebuilding the output is refused with", "rebuilding the output is not refused", "the run is reset at",
"the restore reports". New phrases, with their reason:
- a `page` column in "a PDF page with the lines" (several pages without writing a PDF; Chinese cannot be written with
  the Standard 14 fonts of `PdfDocumentBuilder`);
- "the run was read by the first PDF reader" (removes `pdfReader` from `run.json`, like the existing step for
  `sourceLayout`, and asserts the property was there). Drift setup order: `a source PDF with the pages:`, then
  `a run was started with these settings`, then this step.

### Unit / integration

All above as Reqnroll scenarios; `Meta` scenarios stay green; rules overview regenerated.

### Guided manual check

Proves what the scenarios cannot: real PDFs and the real drift on disk.
- Test data (copies, never the originals), in `Documents\BookTranslator\` with new `slug`/`title`:
  - `holotropic-pdf-reading-old`: a copy of `the-holotropic-mind-…` with its old `run.json` (drift check);
  - `turning-point-pdf-reading`: a new project from a copy of `C:\=Download\eBook\Turning Point, The -- Fritjof
    Capra … .pdf` (running headers on every page, headings, `*` footnotes, no bookmarks);
  - `antwort-auf-hiob-pdf-reading`: a copy of `antwort-auf-hiob-…` (German; footnotes on almost every page, soft
    hyphens, 28 bookmarks).
- Steps: open the old Holotropic copy → the Run tab shows `PdfReader` among the changed settings, Review refuses with
  "reset the run"; "Re-run from scratch" → the old chunks are in `archive\`, Review shows the new source chunks.
- Measure (Claude, from the source chunks, no translation needed), per book:
  - chunk boundaries whose source chunk ends without a sentence end: Holotropic expected far below 34 of 121; each
    remaining one listed with its reason (heading, header, footnote, list);
  - Turning Point: no running header text (`THE TWO PARADIGMS`, `THE NEWTONIAN WORLD-MACHINE` …) left in the
    paragraphs; headings are paragraphs of their own;
  - Antwort auf Hiob: no `U+00AD` left inside a word; the number of page ends still cut by a footnote (input for the
    footnote feature);
  - the longest paragraph of each book, in words.
- Optional: retranslate 5 Holotropic chunks around former cuts (`0002_0002`, `0004_0003`, `0013_0004`) and check that
  the `Paragraph count` warning is gone there.

## 6. Diagrams

```plantuml
@startuml
title ReadPdf after the change
start
:Extract the text of every page\n(ContentOrderTextExtractor);
:Clean each page\n(page numbers, watermark token);
:Drop running headers and footers\n(first/last line repeated within 2 pages);
:Full-line width per page\n(sparse page: median of full pages);
:Split each page into paragraphs\n(TextRules: sentence end, paragraph start, glue);
:Mark headings\n(short line, no sentence end, starts a paragraph,\nno lower-case start);
while (next page with text?) is (yes)
  if (last paragraph so far ends a sentence\nor either is a heading?) then (yes)
    :Keep the page break;
  else (no)
    :Join the first paragraph of the page\nto the last paragraph so far;
  endif
endwhile (no)
:Build chapters every PdfPagesPerChapter pages\nby the page of a paragraph's first line;
:Compute pageStarts and bookmarks;
stop
@enduml
```

```plantuml
@startuml
title An old PDF run after the update
actor User
participant "Run tab" as RunTab
participant "Review / Rebuild / Run" as UI
participant RunFingerprint
participant TranslationSources
participant "run.json" as Run
User -> RunTab : open the project
RunTab -> RunFingerprint : stored.Diff(current)
RunFingerprint --> RunTab : PdfReader (stored null counts as 1)
User -> UI : open Review
UI -> TranslationSources : EnsureSameLayout(source)
TranslationSources -> Run : Fingerprint.PdfReader
Run --> TranslationSources : null (counts as 1)
TranslationSources --> UI : refused: PDF reader changed, reset the run
User -> UI : Re-run from scratch
UI -> Run : Reset: chunks and run.json to archive
User -> UI : start the run
UI -> Run : new fingerprint, PdfReader = 2
@enduml
```
