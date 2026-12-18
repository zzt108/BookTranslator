# DRY and SOLID analysis — PDF footnotes and layout model (Phase 6)

Analysed 2026-12-18 on `git diff main -- src` (23 files) and the files it calls: `PdfBookReader`, `PdfBookMetrics`,
`PdfPageZones`, `PdfFootnotes`, `PdfFootnoteMarks`, `PdfHeadings`, `PdfBodyHeadings`, `PdfLineRows`, `PdfIndents`,
`PdfLayoutReader`, `PdfLayout`, `HeadingChapters`, `NoteCollector`, `SourceBlock`, and the plumbing in `Translation/`
and `Jobs/`. All of them were read in full. Analysis only: nothing was changed. Abbreviations: DRY = Don't Repeat
Yourself, SOLID = Single Responsibility (SRP), Open/Closed (OCP), Liskov Substitution (LSP), Interface Segregation
(ISP), Dependency Inversion (DIP); YAGNI = You Aren't Gonna Need It. `Q`/`C`/`F` ids refer to `test-quality.md` and
`review.md`.

## Summary & verdict

**No blocking finding; the design is sound.** The line model (`PdfLayout.cs`) is a clean seam: PdfPig types stop in
`PdfLayoutReader`, every rule below it is a small static class over plain records, and the "no fixed points" principle
holds. The findings are the usual leftovers of a feature grown over 12 commits: one piece of page-stack logic written
twice, one symbol set written three times, a utility dump inside `PdfBookReader` that the other classes depend on
(a dependency cycle), and a book-wide measure that lives in the wrong class.

9 findings: 0 high, 4 medium, 5 low. None changes behaviour when fixed; the refactorings are mechanical. All of them are
protected by the existing behaviour tests: `Reading.feature` (every rule runs real generated PDFs through
`PdfBookReader`), `PdfScaleInvarianceTests` and the seven `Units/Pdf*Tests.cs`; none of them asserts on the private
helpers that would move. Recommended: D1, D2, D3, D4 (cheap, measurable); D5–D9 only when the file is touched anyway.

## Findings

### D1 — Medium — DRY — The sorted line stack and the gap test exist twice, with a constant shared across classes

- Evidence: `PdfPageZones.cs:73-76` and `PdfFootnotes.cs:125-128` build the same stack
  (`Where(Text.Length > 0).OrderByDescending(Top).ThenBy(index)`). The gap test
  `Baseline[k-1] - Baseline[k] > GapPitches * LinePitch` is at `PdfPageZones.cs:78-80` and `PdfFootnotes.cs:129-131`;
  `PdfFootnotes` reads `PdfPageZones.GapPitches`. The rule "where does the page body end" is therefore known to two
  classes: change one tolerance or the empty-line rule and the zone and the footnote block disagree silently. The
  footnote block is by design "below the last gap" and the zone "above the first / below the last gap", so they must
  see the same gaps.
- Principle: DRY (one piece of knowledge, two places).
- Refactoring: a small `PdfPageStack` (internal sealed class or static helper) built from `(lines, linePitch)`:
  `Order` (the indices) and `Gaps` (the indices `k` where a clear gap starts). `Zones` takes `Gaps[0]` / `Gaps[^1]`,
  `Block` takes `Gaps[^1]`; `GapPitches` moves into it.
- Cost: low (about 30 lines move, two call sites). Benefit: one definition of a gap; the `linePitch > 0` guard is no
  longer written in two different shapes (`PdfPageZones.cs:79` inside the lambda, `PdfFootnotes.cs:124` up front).
- Protected: yes — `PdfPageZonesTests`, `PdfFootnotesTests`, `Reading.PdfFootnotes` / `PdfRunningHeaders` scenarios.
- Related, not worth merging: `PdfBookMetrics.cs:93` and `PdfLineRows.cs:39` order by `Baseline`, not by `Top`; they
  answer a different question (pitch, row), so they stay.

### D2 — Medium — DIP / SRP — `PdfBookReader` is also the text-helper class, and the helpers depend back on it

- Evidence: `PdfBookReader` holds the facade (`Read`, `:29`), the bookmark table of contents (`AddBookmarks`, `:62`),
  the paragraph builder (`Paragraphs`, `:105`, `SplitPage`, `:251`) and nine string utilities: `Visible` (`:169`),
  `Join` (`:178`), `EndsHyphenated` (`:206`), `Collapsed` (`:209`), `WithoutWatermark` (`:200`), `CleanPage`,
  `ContinuesIn`. The low-level classes call back into it: `PdfPageZones.cs:25,107`, `PdfFootnotes.cs:100,108,111`,
  `PdfFootnoteMarks.cs:81` all use `PdfBookReader.*`, while `PdfBookReader` calls them. That is a cycle between the
  high-level orchestrator and its helpers (DIP: the details should not depend on the orchestrator).
- Duplicates that follow from it: `NoteCollector.Clean` (`NoteCollector.cs:53`) is `Visible` plus `Trim`;
  `PdfPageZones.HeaderKey` (`PdfPageZones.cs:107`) and `AddBookmarks` (`PdfBookReader.cs:67`) spell out
  `Regex.Replace(@"\s+", " ").Trim()` instead of `Collapsed`. The same whitespace collapse also lives in
  `BookReader.cs:36`, `MarkdownReader.cs:65`, `SourceTitle.cs:10` (older code, same assembly).
- Principle: SRP for `PdfBookReader` (facade + TOC + paragraph builder + string utils); DIP for the cycle; DRY for
  the collapse and the slot removal.
- Refactoring: (a) move `Visible`, `Join`, `EndsHyphenated`, `Collapsed`, `WithoutWatermark`, `ContinuesIn` to an
  internal static `PdfText`-style helper (the name `PdfText` is taken by the record at `PdfBookReader.cs:98`; use
  `PdfStrings`); the Pdf* classes then depend on it, not on the reader. (b) `NoteCollector.Clean` calls the shared
  slot removal; `HeaderKey` and `AddBookmarks` call `Collapsed`. (c) Optional: leave the other three `\s+` sites alone
  (outside this feature).
- Cost: low-medium (a move plus renames; `InternalsVisibleTo` tests call `PdfBookReader.Join` / `Visible`, so those
  tests need a rename). Benefit: removes the cycle and the helper dump; later PDF classes get no new reason to
  reference the reader.
- Protected: yes by `Reading.feature` (all string behaviour is reached through the reader); the direct unit calls to
  the helpers must be updated with the move.

### D3 — Medium — DRY / DIP — "Letters smaller than a share of the size" is written three times; the layout reader depends on the footnote classifier

- Evidence: `PdfFootnotes.IsMarkLine` (`PdfFootnotes.cs:64-69`) and `PdfLayoutReader.IsSmall`
  (`PdfLayoutReader.cs:105-109`) are the same test (all non-space letters, `Size > 0 && Size < MarkSizeRatio * size`);
  `PdfFootnoteMarks.IsRaisedDigit` (`PdfFootnoteMarks.cs:114-116`) repeats the size half of it. The adapter
  `PdfLayoutReader` (the PdfPig side of the seam) reads `PdfFootnotes.MarkSizeRatio` (`:108`): the lowest layer
  depends on a rule class above it.
- Principle: DRY; DIP (adapter → rule class).
- Refactoring: put the ratio and one predicate on the model: `PdfLetterInfo.IsSmallerThan(double size)` (or a
  `PdfWord.IsRaised(double size)`), with `MarkSizeRatio` next to it in `PdfLayout.cs`. `IsMarkLine` adds its
  `IsMarkChar` condition on top; `IsSmall` and `IsRaisedDigit` call the predicate.
- Cost: low. Benefit: one definition of "raised mark size"; a ratio change cannot make the layout reader split lines
  by a different rule than the one that detaches marks (a real coupling: `ToLines` joins small words to the nearest row
  so that `DetachMarks` can find them later).
- Protected: yes — `PdfFootnotesTests`, `PdfFootnoteMarksTests`, `PdfLayoutReaderTests`, `Reading.PdfFootnoteMarks`.
  Q1/C1 (the baseline split is not run by any test) lowers the safety for the `IsSmall` call; do C1's seam first.

### D4 — Medium — SRP / DIP — The tolerance of a book's size lives in `PdfHeadings`, and `PdfBookMetrics` depends back on it

- Evidence: `PdfHeadings.ClusterWidth(bodySize, sizeJitter)` (`PdfHeadings.cs:84`) is a book measure (the size
  tolerance), called with the metrics' own two fields from `PdfPageZones.cs:55` and `PdfBodyHeadings.cs:32`
  (`PdfHeadings.ClusterWidth(metrics.BodySize, metrics.SizeJitter)`: feature envy, the caller passes what the owner
  holds). In the other direction `PdfBookMetrics.Jitter` (`PdfBookMetrics.cs:76-77`) reads
  `PdfHeadings.HeadingSizeRatio`. Metrics and headings reference each other. The book has three notions of "the same
  size as the body": the bin (`PdfBookMetrics.cs:63,86`), the jitter width (`ClusterWidth`) and the fixed ratios
  (`HeadingSizeRatio`, `FootnoteSizeRatio`, `MarkSizeRatio`); only the first two are book-measured.
- Principle: SRP (a measure of the book is computed in a rule class), DIP (cycle metrics ↔ headings).
- Refactoring: `PdfBookMetrics.SizeTolerance` (property: `Math.Max(SizeJitter, MinClusterWidthRatio * BodySize)`) and
  move `HeadingSizeRatio` and `MinClusterWidthRatio` next to it. `PdfHeadings.Find` keeps its `(bodySize, sizeJitter)`
  signature or takes the tolerance. Delete `IsBodySize` and its `Bin` helper use (C3; `Bin` is still used by
  `BodyLines` and `MostCommonSize`, so only `IsBodySize` goes).
- Cost: low. Benefit: metrics become a leaf (depends on nothing); two callers lose a parameter pair.
- Protected: yes — `PdfBookMetricsTests`, `PdfHeadingsTests`, `PdfScaleInvarianceTests`.

### D5 — Low — DRY — One symbol set for footnote labels and marks, written three times

- Evidence: the footnote symbols `* ** † ‡` appear in `PdfFootnotes.Label` (`PdfFootnotes.cs:28`), in
  `PdfFootnotes.IsMarkChar` (`:71`) and in `PdfFootnoteMarks.GluedSymbol` (`PdfFootnoteMarks.cs:22`). Adding one
  symbol (e.g. `§`) means three edits in two files; a miss makes a note that is detected but never linked.
- Principle: DRY (one piece of knowledge).
- Refactoring: one `const string Symbols = "*†‡"` (plus the doubled `**` rule) in `PdfFootnotes`, used to build the two
  regexes and `IsMarkChar`.
- Cost: low. Benefit: low-medium, but the symptom of a miss is silent. Protected: partly — `Reading.PdfFootnoteMarks`
  covers `*`, `†`; no scenario covers `‡` or `**` glued to a word, so verify before the change.

### D6 — Low — SRP — `Paragraphs` and `SplitPage` mix a pipeline with a state machine, the heading run with the text accumulator

- Evidence: `PdfBookReader.Paragraphs` (`:105-158`, 54 lines) does two things: the preparation pipeline
  (`:111-121`: detach marks, clean zones, split notes, link marks, join drop caps, find headings, measure widths) and
  the page join with its loose-note placement (`:123-157`, state `lastIsHeading`, `lastIsSizeHeading`, `pending`).
  `SplitPage` (`:251-331`, 80 lines) closes four local functions over `sb`, `references`, `prev`, `paragraphs`; its
  heading-run block (`:289-303`) is a separate step (collect equal-level lines, put them in row order, join the rows).
  This is the "real responsibility mix" the brief names, but only mildly: each part is linear and commented, the
  review's as-built diagram maps them one to one.
- Principle: SRP.
- Refactoring: (a) `Paragraphs` → `Prepare(layout, metrics, rules)` returning the cleaned pages, the notes, the linked
  set and the headings, and `JoinPages(...)` for the second loop. (b) `HeadingRun(lines, ref i, ...)` out of
  `SplitPage`. No new class: private static methods. Not a `PageSplitter` class: one user, YAGNI.
- Cost: medium (state variables have to be passed); benefit: lower, the code reads today. Do it only if a later feature
  edits either method. Protected: yes, heavily (`Reading.PdfParagraphs`, `PdfHeadings`, `PdfPageJoin` rules).
- Same area, minor: `fullWidth * 0.5` (`:264`) and `* 0.75` (`:309`), and the `0.8` percentile (`:231`) are
  unnamed numbers, while every other threshold of the feature is a named ratio constant. Name them
  (`ShortLineShare`, `ShortPrevShare`, `FullWidthPercentile`).

### D7 — Low — DRY — The basis letters of a line are computed twice in the layout reader

- Evidence: `PdfLayoutReader.ToLine` (`:121-124`) builds `sized`/`basis` (letters with `Size > 0`, else all) and then
  calls `DominantSize(letters)`, which builds the same `sized`/`basis` again (`:112-116`). `ToLines` calls
  `DominantSize` once more on the words' letters (`:80`).
- Principle: DRY. Refactoring: `DominantSize` takes the already chosen basis, or one `BasisLetters(letters)` helper
  returns it. Cost: trivial; benefit: trivial. Protected: `PdfLayoutReaderTests` (note C1: the split path is not
  executed by any test).

### D8 — Low — DRY — The chapter position `(int Chapter, int Paragraph)` is spelled out in six signatures

- Evidence: `HeadingChapters.cs:9`, `NoteCollector.cs:12,21`, `PdfBookReader.cs:40,63` (`(int Page, (int Chapter, int
  Paragraph) Position)`), and the `TocEntry` constructor takes the same two numbers. `DocxReader.cs` and
  `MarkdownReader.cs` discard the new third tuple element (`var (chapters, toc, _) = …`), so two callers pay for a
  result only PDF uses.
- Principle: DRY, with a small ISP flavour (a return value wider than most callers need).
- Refactoring: `readonly record struct ChapterPosition(int Chapter, int Paragraph)` and a `PlacedBook` result record for
  `HeadingChapters.Build` (`Chapters`, `Toc`, `Positions`). Cost: low-medium (touches the DOCX and Markdown readers);
  benefit: readability. Skip unless a fourth consumer of positions appears. Protected: yes (chapter/TOC scenarios of
  all formats).

### D9 — Low — Mixed in-place and returning styles in the line pipeline

- Evidence: `PdfFootnotes.DetachMarks` (`:36`) and `PdfHeadings.JoinDropCaps` (`:102`) return a new list;
  `PdfPageZones.Clean` (`:28`), `PdfFootnotes.SplitNotes` (`:80`) and `PdfFootnoteMarks.Link` (`:28`) mutate the page
  lists in place (the doc comments say so). `Paragraphs` therefore has both `pages[i] = Detach(...)` and unassigned
  in-place calls (`:111-119`). The order of the steps is load-bearing (the review documents it) and nothing in the
  signatures shows it.
- Principle: none breached (no LSP/ISP issue); a consistency and readability point.
- Refactoring: only if D6 is done — then `Prepare` can state the order in one place with a comment. No separate change.

## Looked at, no finding

- **OCP:** `Paragraphs` hard-wires the step order, so a new zone or note rule means editing it. One pipeline, one
  user: an interface or a list of `IPageStep` would be speculative (YAGNI). Not a finding.
- **LSP / ISP:** no new inheritance. `ITranslationSource.ReadNote` (`TranslationSource.cs:45`) is a default interface
  member returning null, so `StringTableSource` and other implementers are untouched; the member is used by one reader
  (PDF) but costs them nothing. Not a finding.
- **`ReadNote` plumbing:** `Book.ReadNote` → `BookSource.ReadNote` → `RunResult.ReadNote` → `JobRunner` log line
  (`JobRunner.cs:96-97`). The sentence is built in the reader (`PdfBookReader.cs:55`), so a later UI that wants the
  numbers would parse text. Acceptable for a log-only note today (YAGNI); `RunResult` now has 11 positional
  parameters, the default values keep callers stable.
- **Static classes, no interfaces for `PdfFootnotes`, `PdfPageZones`, `PdfHeadings` etc.:** pure functions over
  records, tested directly; an abstraction would have one implementation. Fine.
- **`PdfHeadings` instance vs the other static classes:** it holds computed clusters, which is real state. Fine.
- **`PdfLineRows.ShareRow` and `PdfIndents.StartsParagraph`:** each has one definition and is used in all places that
  need it (`PdfBodyHeadings.cs:21`, `PdfBookReader.cs:297,307`). No duplicate.
- **Neighbour searches:** `PdfBodyHeadings.Neighbour` (`:35`), `PdfLineRows.HasRowNeighbour` (`:22`),
  `PdfHeadings.JoinDropCaps` lookahead (`:110`) and `SplitPage`'s `lines[i + 1]` look similar but ask different
  questions (nearest non-empty line, same row, beside a cap, next line). Merging them would need a parameter per
  case. The repeated `Text.Length > 0` filter (about eight sites) could be `PdfLine.IsBlank`, but that is a one-token
  expression; not worth a finding.
- **`HeadingChapters.Build` and `AddBookmarks` both build `TocEntry` lists:** the inputs differ (heading blocks vs
  page-numbered bookmarks), the shared part is one constructor call.
- **`PdfIndents` / `PdfBookMetrics.EdgeToleranceRatio`:** the tolerance is defined once in the metrics and used from
  there. Good.
- **Dead code:** `PdfBookMetrics.IsBodySize` is C3 in `test-quality.md`; covered under D4, not repeated.

## Structure: before and after (D2 + D4)

```plantuml
@startuml
skinparam componentStyle rectangle
title Before: cycles
[PdfBookReader] --> [PdfFootnotes]
[PdfFootnotes] --> [PdfBookReader] : Join, Collapsed
[PdfPageZones] --> [PdfBookReader] : Visible
[PdfBookMetrics] --> [PdfHeadings] : HeadingSizeRatio
[PdfHeadings] --> [PdfBookMetrics]
[PdfPageZones] --> [PdfHeadings] : ClusterWidth
@enduml
```

```plantuml
@startuml
skinparam componentStyle rectangle
title After: leaves at the bottom
[PdfBookReader] --> [PdfFootnotes]
[PdfBookReader] --> [PdfPageZones]
[PdfFootnotes] --> [PdfStrings]
[PdfPageZones] --> [PdfStrings]
[PdfPageZones] --> [PdfBookMetrics] : SizeTolerance
[PdfHeadings] --> [PdfBookMetrics]
[PdfBookReader] --> [PdfStrings]
@enduml
```

## Recommended order

1. D4 together with C3 (delete `IsBodySize`): smallest, removes the metrics ↔ headings cycle.
2. D2, then D1 and D3: D2 first so that D1's new `PdfPageStack` does not call `PdfBookReader`; D3 after the C1 seam
   from `test-quality.md`.
3. D5–D9 only on contact.
