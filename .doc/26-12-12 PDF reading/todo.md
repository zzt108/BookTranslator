# Todo — PDF reading

Source: `spec.md` (Phase 1 done, Phase 1b findings applied). Branch `feature/pdf-reading`.
Every task ends with `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` green. A task that adds
or changes scenarios also regenerates the rules overview
(`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`)
and keeps the `Meta` scenarios green. Scenarios go under the `Rule:` block they check, with the wording approved in
`spec.md` §5.

## Reading

- [x] **1. `TextRules.EndsSentence` and `TextRules.StartsParagraph`.** Add both to `Books/TextRules.cs` (Latin
  `[.!?…:”"’)\]»›]$` / `^[\p{Lu}"“‘'\-–—]`; Chinese also `[。！？…」』”’）》]$` / always true). The current
  `PdfTextToParagraphs` uses them with `TextRules.Spaced` (no behaviour change except the four new closing marks).
  Commit the `.version/pr-<N>` marker with this task.
  **Verification:** build green; the four existing `Reading.PdfParagraphs` scenarios and the whole suite stay green.

- [x] **2. `BookReader.Read(path, pagesPerChapter, rules)`.** New required `TextRules` parameter, passed down to
  `ReadPdf` (unused by the other readers). Callers: `Translation/ChunkedBook.cs` (`BookSource.Load`:
  `TextRules.For(project.From)`), `Projects/ProjectStore.cs:92` (`TextRules.Spaced`),
  `Steps/ReadingSteps.cs` (`:64` EPUB `TextRules.Spaced`; `:70`, `:79` `TextRules.For(context.Project.From)`),
  `Steps/ProjectSteps.cs:69` (`TextRules.For(project.From)`).
  **Verification:** build green (no caller left on the old signature); whole suite green, no scenario changed.

- [x] **3. `PdfPagesToParagraphs` replaces `PdfTextToParagraphs` (same behaviour per page).** New
  `public sealed record PdfParagraph(string Text, int Page)` and
  `PdfPagesToParagraphs(IReadOnlyList<string> pageTexts, TextRules rules)`: clean (bare 1–4 digit lines), full-line
  width per page, split per page with `rules.EndsSentence` / `rules.StartsParagraph` / `rules.SentenceGlue`; no
  header, heading or stitch logic yet. `ReadPdf` reads every page text first (empty ones included), then builds
  chapters by `PdfParagraph.Page` every `pagesPerChapter` pages and `pageStarts` (one entry per page: index of the
  first paragraph with `Page >= p`). `ReadingSteps`: the "a PDF page with the lines" step takes an optional `page`
  column (default 1) and calls `PdfPagesToParagraphs` with `TextRules.For(context.Project.From)`.
  **Verification:** the four existing `Reading.PdfParagraphs` scenarios, the `Reading.SourceTitle` PDF scenarios, the
  PDF chapter and bookmark scenarios (`PdfSteps`) all green unchanged.

- [x] **4. `Reading.PdfParagraphs`: watermark, soft hyphen, Chinese.** Remove `OceanofPDF.com` (case-insensitive)
  from any line, drop a line it emptied; de-hyphenate a line end `U+00AD` like `-`; Chinese lines joined without a
  space. Rule description updated to the approved wording. New scenarios: `"Some text OceanofPDF.com"` →
  `"Some text"`; a watermark line between two halves of a sentence → one paragraph; `"blei­"`, `"ben"` →
  `"bleiben"` (check the bytes of the feature file after writing, see memory "Unicode escapes get decoded");
  Chinese, three lines with a short middle one ending `。` → two paragraphs joined without a space (with
  "the project translates from Chinese to …").
  **Verification:** 4 new scenarios green; rules overview regenerated; `Meta` green.

- [x] **5. `Reading.PdfHeadings`.** Private working type with a heading flag; a line that starts a paragraph, is
  shorter than 50 % of full width, has no sentence end and does not end in `-` / `U+00AD` is a paragraph of its own.
  New rule block (approved wording) and the 5 scenarios of `spec.md` §5 (heading after an empty line, at the page
  start, after a short sentence end, `"A short-"` not a heading, a one-line page → 1 paragraph).
  **Verification:** 5 new scenarios green; existing `Reading.PdfParagraphs` green; overview regenerated.

- [x] **6. `Reading.PdfPageJoin`: the stitch.** For each page with paragraphs, join its first paragraph to the last
  paragraph so far when that one does not end a sentence and neither is a heading; glue = de-hyphenation or
  `rules.SentenceGlue`; the joined paragraph keeps the page of its first line; empty pages skipped. New rule block
  (approved wording) and the scenarios of `spec.md` §5 except the sparse-page one: `"there were"` ¦
  `"times that I felt."` → 1; `L.` ¦ `"Next one."` → 2; `"said to"` ¦ `"Freud that it was."` → 1; `"trans-"` ¦
  `"lation."` → `"translation."`; heading at a page end not joined → 3; empty page between → joined; Chinese
  `"他说"` ¦ `"了一句话。"` → `"他说了一句话。"`; source PDF `"Runs"` ¦ `"on."` ¦ `"Next."`, 1 page per chapter →
  chapters `["Runs on."]`, `["Next."]`. Plus the new `Reading.Toc` scenario: same PDF, bookmark on page 2, 15 pages
  per chapter → chapter 1, paragraph 2.
  **Verification:** 9 new scenarios green; whole suite green; overview regenerated.

- [x] **7. Sparse page width.** First pass over all cleaned pages: a page with fewer than 5 non-empty lines uses the
  median width of the pages with 5 or more, else its own value. Scenario under `Reading.PdfPageJoin`: a 5-line page
  plus a 2-line page whose short first line is a heading by the book's width.
  **Verification:** the new scenario green (and red without the fallback, checked once while writing it).

- [x] **8. `Reading.PdfRunningHeaders`.** After cleaning: the first and last non-empty line of each page, digit runs
  → `#`, white space collapsed, compared with the first (resp. last) non-empty line of the pages up to 2 before and
  2 after; equal lines dropped on both pages. New rule block (approved wording) and 4 scenarios:
  `"THE TWO PARADIGMS"` on two pages → gone from both; `"Introduction 137"` ¦ `"Introduction 138"` → gone;
  `"Chapter 1"` on page 1 and `"Chapter 2"` on page 5 → both kept; a header on pages 1 and 3 → gone.
  **Verification:** 4 new scenarios green; the join scenarios still green; overview regenerated.

## Reader version and drift

- [x] **9. Reader version in the fingerprint.** `BookReader.PdfReaderVersion = 2`,
  `BookReader.PdfReaderVersionFor(string sourceFile) : int?` (`.pdf`, case-insensitive). `RunFingerprint`: new
  `int? PdfReader = null`, set in `Create`; `Diff` adds `"PdfReader"` when `other.PdfReader is { } now &&
  (PdfReader ?? 1) != now`. `RunRestore.Matches`: comment that the PDF check never fires there by design.
  `Run.SettingsDrift`: append the approved sentence; new step "the run was read by the first PDF reader" in
  `DriftSteps` (removes `pdfReader` from `run.json`, asserts it was there). Scenarios: a source PDF, a run started,
  read by the first reader → changed `"PdfReader"`; an EPUB run without a reader version → no change.
  **Verification:** 2 new scenarios green; existing `Run.SettingsDrift` scenarios green; overview regenerated.

- [x] **10. Refuse work on a run of another reader.** `ITranslationSource.ReaderVersion` (`BookSource`:
  `PdfReaderVersionFor(project.SourceFile)` through the private constructor; `StringTableSource`: `null`).
  `EnsureSameLayout` throws "The PDF reader changed since the run started (new app version); reset the run." before
  the layout check. Scenarios under `Run.SettingsDrift`: rebuild and edit refused with `"reset the run"`; after
  "the run is reset at" → rebuild not refused.
  **Verification:** new scenarios green; whole suite green.

- [x] **11. Restore of an old PDF run.** `RunRestore`: one condition — layout changed, or
  `PdfReaderVersionFor(restored.SourceFile) is { } now && (was.PdfReader ?? 1) != now` — adds
  "The chunks of the source changed (new app version); reset the run." once. Scenario: restore of a run read by
  the first reader reports it once.
  **Verification:** new scenario green; the existing layout restore scenario still reports the message once.

## Closing

- [x] **12. Full check.** `dotnet build BookTranslator.slnx`, `dotnet test BookTranslator.slnx`, rules overview
  regenerated and unchanged by a second run, `Meta` green; no `PdfTextToParagraphs` left (`grep`).
  **Verification:** 0 failed tests; `git grep PdfTextToParagraphs` empty.

- [x] **14. Heading rule: a lower-case continuation (finding M1).** A short line followed by a line starting in lower
  case, on the same page or the next, is not a heading; rule wording and `spec.md` updated (user approved).
  **Verification:** 2 new scenarios green; 1021 tests green; Turning Point boundaries 25 → 7.

- [x] **13. Guided manual check (manual, with the user).** Prepare per `spec.md` §5: copies
  `holotropic-pdf-reading-old` (with the old `run.json`), `turning-point-pdf-reading` (new project from a copy of
  the Turning Point PDF), `antwort-auf-hiob-pdf-reading`; check `queue.json` first; write `manual-check.md`. Steps:
  the Holotropic copy shows `PdfReader` in the changed settings, Review refuses with "reset the run", "Re-run from
  scratch" archives the old chunks. Claude then measures from the source chunks: chunk ends without a sentence end
  (Holotropic far below 34 of 121, each left listed with its reason), no running header text in Turning Point, no
  `U+00AD` inside a word in Antwort auf Hiob, page ends still cut by a footnote, the longest paragraph of each book.
  **Verification:** `archive\<timestamp>\` exists in the Holotropic copy; the measurements recorded in
  `manual-check.md`; optional: no `Paragraph count` warning on retranslated `0002_0002`, `0004_0003`, `0013_0004`.
  Prepared 2026-12-13 (`manual-check.md`); finding M1 fixed (task 14); the app steps are next.

## Phase 4 follow-ups (`review.md`, accepted 2026-12-13)

- [x] **15. A line that starts in lower case is never a heading (F1).** In `SplitPage` the heading test also asks
  `!ContinuesIn(line)`. `Reading.PdfHeadings` wording updated to the text approved 2026-12-13 ("A single short line without a sentence end
  that starts a paragraph, does not itself start in lower case and is not followed by a line starting in lower case
  is a heading: it is a paragraph of its own and is never joined with the text after it or across a page."); `spec.md` §3 step 5 and the
  §5 table updated. Scenarios: under `Reading.PdfHeadings` "A short line that starts in lower case is not a heading"
  (one page: `L.`, empty line, `"the young Sigmund"`, `"Freud in Vienna."` → one paragraph after `L.`); under
  `Reading.PdfPageJoin` "A short lower-case line at the top of a page continues the sentence" (page 1 `L`, `L`, `L`,
  `L`, `"and the theory was developed further by"` ¦ page 2 `"the young Sigmund"`, `"Freud in Vienna."` → one
  paragraph). Overview regenerated.
  **Verification:** both scenarios red before the code change and green after; whole suite green; `Meta` green.
  Re-measured from the source chunks (as in `manual-check.md`): Turning Point, Holotropic and Hiob chunk boundaries
  without a sentence end and paragraphs starting in lower case, recorded in `manual-check.md`; no book worse than
  before.
  Done 2026-12-13: both scenarios red before, green after; 1023 tests green; re-measured (`manual-check.md`): Turning Point boundaries 7 → 6, lower-case paragraphs 40 → 39 (all across a page end after a footnote), Holotropic and Hiob unchanged.

- [x] **16. Cleanup (F4, F5).** Move the `CleanPage` `<summary>` from above `ContinuesIn` to `CleanPage`
  (`BookReader.cs`); `EnsureSameLayout` loads `run.json` once into a local (`TranslationSource.cs`).
  **Verification:** build green, no new warning; whole suite green, no scenario changed.
  Done 2026-12-13: 0 warnings, 1023 tests green, no scenario changed. `EnsureSameLayout` returns early when the source has neither a reader version nor a layout, so a non-PDF source without a layout still reads no `run.json`.

- [x] **17. Backlog (F7, F2, F3, M3).** `.doc/plans-issues.md`: remove "A page end of a PDF breaks paragraphs and
  sentences" (fixed by this feature); add to "PDF leftovers after the page-end fix": German closing quotes `“ ‘ « ‹`
  are no sentence end (F2), a `)` / `]` at a page end inside a sentence blocks the join (F3), a hyphen inside a line
  merged by the extractor stays (`ap- plied`, M3).
  **Verification:** `git grep "A page end of a PDF breaks"` finds only the feature folder; the three items are in the
  leftovers entry.
  Done 2026-12-13: entry removed; `git grep` finds it only in `001 issue.md` and `todo.md` of this folder.
## Phase 5 follow-ups (`test-quality.md`, accepted 2026-12-13)

Scenarios only; no production change is expected. A scenario that goes red is a bug found: stop and report it.

- [x] **18. Running footer and one-line header page (T1, T2).** Under `Reading.PdfRunningHeaders`: "A footer on two
  pages is dropped from both" (page 1 `"there were"`, `"THE TWO PARADIGMS 12"` ¦ page 2 `"times that I felt."`,
  `"THE TWO PARADIGMS 13"` → `"there were times that I felt."`); "A page of only a running header is emptied once"
  (pages 1 and 2 only `"THE TWO PARADIGMS"`, page 3 `"Text."` → `"Text."`).
  **Verification:** both green; each goes red when its line is disabled for a moment (`BookReader.cs:178`, and the
  `!(footer && first[i] == last[i])` guard on `:179`), then restored; overview regenerated, `Meta` green.
  Status 2026-12-13: both scenarios written and green; coverage shows the footer and one-line-page lines run. Done 2026-12-13: red check passed (footer drop off: 2 red; guard off: 1 red), restored.

- [x] **19. A heading followed by an empty line (T3).** Under `Reading.PdfHeadings`: `"A New Section"`, `""`,
  `"This line is long and fills the whole page width."` → `"A New Section"`, `"This line is long and fills the whole
  page width."`.
  **Verification:** green; red (exception) with the `line.Length > 0` guard of `ContinuesIn` removed for a moment;
  overview regenerated.
  Status 2026-12-13: scenario written and green, its guard now covered. Done 2026-12-13: red check passed (guard off: 1 red), restored.

- [x] **20. Sentence-end and paragraph-start characters (T4, T5).** Scenario Outline under `Reading.PdfPageJoin`: page
  1 `"<end>"` ¦ page 2 `"Next."` → two paragraphs, one row per mark of `TextRules.SpacedLineEnd` (`.`, `?`, `!`, `…`,
  `:`, `”`, `"`, `’`, `)`, `]`, `»`, `›`) and one Chinese row; Scenario Outline under `Reading.PdfParagraphs` for
  `SpacedParagraphStart` (a short line ending a sentence, then a line starting with `“`, `‘`, `'`, `"`, `-`, `–`, `—`
  → two paragraphs). "The watermark is removed from a line" becomes an outline with `"OceanofPDF.com"` and
  `"oceanofpdf.com"`.
  **Verification:** all rows green; removing one character from a set turns its row red; overview regenerated.
  Status 2026-12-13: outlines written and green. The straight quote cannot stand in a list cell, so `ListArg` reads `\u0022` (like `\u00A0`); no new step phrase. Done 2026-12-13: red check passed, every character of the two sets and `。` turns a row red, restored.

- [x] **21. Small scenario edits (T8, T9, T10).** Retitle "A run of another kind of book has no reader version" to "A
  run of a book that is not a PDF never reports the PDF reader" and use an EPUB source; a Gherkin comment above the
  soft-hyphen table (`# the first line ends in U+00AD (soft hyphen)`); new scenario under `Run.SettingsDrift`: a PDF run
  with another source layout and read by the first PDF reader → changed settings `"SourceLayout", "PdfReader"`.
  **Verification:** whole suite green; overview regenerated, `Meta` green.
  Done 2026-12-13: 1048 passed, 0 build warnings, overview regenerated.

## Phase 6 follow-ups (`dry-solid.md`, accepted 2026-12-13)

No behaviour change: no scenario is added or changed by these tasks.

- [x] **22. Small refactors (D1, D3, D4).** `RunFingerprint.ReadByOtherPdfReader(int? current)` (`current is { } now
  && (PdfReader ?? 1) != now`), used by `RunFingerprint.Diff`, `RunRestore.Restore` and
  `TranslationSources.EnsureSameLayout`, so `?? 1` is written once; `BookReader.Join` calls `ContinuesIn(next)`
  instead of `char.IsLower(next[0])`; the `Diff` parameter is renamed `other` → `current` and the comments on
  `RunFingerprint.cs:42` and `RunRestore.cs:24` shortened.
  **Verification:** `git grep -n "PdfReader ?? 1"` finds one line in `src/`; build 0 warnings; whole suite green, no
  scenario changed.
  Done 2026-12-13: `?? 1` in one line of `src/`, 0 warnings, 1048 passed, no scenario changed.

- [x] **23. Move the PDF reader to its own class (D2).** After tasks 18–21. New `src/BookTranslator.Core/Books/PdfBookReader.cs`
  (static class, like `EpubReader`) with `Read`, `PdfPagesToParagraphs`, the private PDF helpers, `PdfReaderVersion`
  and `PdfReaderVersionFor`; `PdfParagraph` moves with it. `BookReader.Read` dispatches `.pdf` to `PdfBookReader.Read`;
  `BookReader` keeps the dispatch and `HtmlToParagraphs`. Callers updated: `RunFingerprint.cs`, `RunRestore.cs`,
  `ChunkedBook.cs`, `tests/BookTranslator.Specs/Steps/ReadingSteps.cs`.
  **Verification:** `git grep -n "BookReader.PdfReaderVersion\|BookReader.PdfPagesToParagraphs"` finds nothing;
  `BookReader.cs` has no PDF code but the dispatch arm; build 0 warnings; whole suite green, no scenario changed.
  Done 2026-12-13: moved, 0 warnings, 1048 passed, no scenario changed. The `git grep` above also matches the new name
  `PdfBookReader.…` as a substring; with `-w`-style `\bBookReader\.` it finds nothing.
