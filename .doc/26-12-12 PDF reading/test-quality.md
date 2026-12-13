# Test quality — PDF reading (Phase 5)

Branch `feature/pdf-reading` against `main` (PR #30), after the Phase 4 follow-ups (tasks 15–17). Reviewed 2026-12-13.

## 1. Summary & verdict

**Verdict: good tests, one real hole.** The 31 new scenarios (27 in `Reading.feature`, 4 in `Run.feature`) assert exact
paragraph lists with literal expected values, can fail, and read as behaviour. Every rule example of `spec.md` §5 has a
scenario. The checklist (`process.md` §5) found nothing worse than LOW in the scenarios themselves.

The hole is what no scenario runs: **dropping a running footer** (`BookReader.cs:178`) is never executed, although
`Reading.PdfRunningHeaders` states "first or last line". Deleting that line leaves the whole suite green (T1, HIGH).
Two guards against a crash are also unexercised (T2, T3, MEDIUM), and the sentence-end and paragraph-start character
sets are pinned by one character each (T4, MEDIUM).

Run: `dotnet test BookTranslator.slnx`: **1023 passed, 0 failed** (Meta scenarios included).

## 2. Findings

### T1 — HIGH: a running footer is never dropped by any scenario

`BookReader.cs:178` (`if (footer) pages[i].RemoveAt(last[i]);`): the `true` branch has no coverage. All four
`Reading.PdfRunningHeaders` scenarios repeat the **first** line of a page; none repeats the last one. A wrong footer
index, or the line deleted, passes every test, and a book with page footers ("Chapter 3 · The Two Paradigms" at the
bottom) gets the footer glued into a sentence at every page end, which also blocks the page join.

Proposal: scenario under `Reading.PdfRunningHeaders`, e.g. "A footer on two pages is dropped from both": page 1
`"there were"`, `"THE TWO PARADIGMS 12"` ¦ page 2 `"times that I felt."`, `"THE TWO PARADIGMS 13"` → `"there were
times that I felt."` (also proves the footer is gone before the stitch).

### T2 — MEDIUM: a one-line page that is both header and footer (refers to review F6)

`BookReader.cs:179`, branch `footer && first[i] == last[i]` never `true`. Without that guard a page whose only line is
repeated as both first and last line nearby has the same line removed twice: the second `RemoveAt` removes a wrong
line or throws `ArgumentOutOfRangeException`, which fails the whole book read. Already listed in `review.md` F6.

Proposal: scenario under `Reading.PdfRunningHeaders`, "A page of only a running header is emptied once": pages 1
and 2 each hold only `"THE TWO PARADIGMS"`, page 3 `"Text."` → `"Text."` (no exception, header gone).

### T3 — MEDIUM: a heading candidate followed by an empty line

`BookReader.cs:134` (`ContinuesIn`, `line.Length > 0`): the `false` branch never runs. The heading test calls
`ContinuesIn(lines[i + 1])`, and `CleanPage` keeps empty lines, so a short title followed by a blank line reaches it
with `""`. No scenario has that shape (every heading scenario is followed by text). Without the guard `line[0]` throws
`IndexOutOfRangeException` and the book cannot be read: a cheap guard to lose in a refactoring.

Proposal: scenario under `Reading.PdfHeadings`, "A heading followed by an empty line": `"A New Section"`, `""`,
`"This line is long and fills the whole page width."` → `"A New Section"`, `"This line is long and fills the whole page
width."`.

### T4 — MEDIUM: the character sets of a sentence end and a paragraph start are pinned by one character each

`TextRules.cs` `SpacedLineEnd` (`.!?…:”"’)]»›`), `ChineseLineEnd` (`。！？…」』”’）》`) and `SpacedParagraphStart`
(upper case, `"“‘'-–—`). The scenarios use only `.` and `。` as a sentence end and only upper-case letters as a
paragraph start. Line coverage is 100 % because a regex is one line; a typo in the set or a lost character stays
green. Review F2 and F3 show the set is exactly where the next bugs are expected.

Proposal: one Scenario Outline under `Reading.PdfPageJoin`: page 1 `"<end>"` ¦ page 2 `"Next."` → two paragraphs, one
row per mark (`"Did it end?"`, `"It did!"`, `"And then…"`, `"As follows:"`, `"He said “yes.”"`, `"(see above)"`,
`"»Ja.«"`…), and a second outline under `Reading.PdfParagraphs` for the paragraph starts (a short line ending a
sentence, then a line starting with `“`, `—`, `'`). When F2 is fixed later, it only adds rows.

### T5 — LOW: the watermark is removed case-insensitively, but no example shows it

`BookReader.cs:154` has `RegexOptions.IgnoreCase` (spec §3 step 1: "case-insensitive"). Both watermark scenarios use
`OceanofPDF.com` exactly; dropping `IgnoreCase` stays green. The rule wording does not mention case, so the spec and
the rule differ slightly.

Proposal: turn "The watermark is removed from a line" into a Scenario Outline with the rows `"OceanofPDF.com"` and
`"oceanofpdf.com"`. Rule wording unchanged (the user's call).

### T6 — LOW: `PdfReaderVersionFor` with an upper-case `.PDF`

`BookReader.cs:19` uses `OrdinalIgnoreCase`, `Read` uses `ToLowerInvariant`; every scenario names the file `*.pdf`.
If the two ever disagree, a `Book.PDF` is read by the new reader but its run is not fenced. Proposal: **accept** — one
framework call, and the case sits next to the extension switch in the same file.

### T7 — LOW: `EnsureSameLayout` early return never runs

`TranslationSource.cs:85`: no source has both `ReaderVersion` and `LayoutHash` null (books and string tables always
have a layout), so the early return added in task 16 is unexercised. The checks after it are null-safe, so the only
effect is a skipped file read. Proposal: **accept**.

### T8 — LOW (declarative): the non-PDF scenario reads oddly (refers to review F6)

"A run of another kind of book has no reader version" uses "Given the run was read by the first PDF reader" on a book
that is not a PDF; for that book the step removes a field that is already `null`. The scenario does fail if non-PDF runs
were reported (the receiver's `PdfReader` is `null`), so it is valid, but a reader has to know the step's code to see
why. Proposal: retitle to "A run of a book that is not a PDF never reports the PDF reader", and (review F6) use an EPUB
as the spec's example says.

### T9 — LOW (silent-green): the soft hyphen in "A soft hyphen joins a word" is invisible

The cell `"blei­"` ends in `U+00AD` (bytes `C2 AD` checked). If an editor strips it, the scenario goes red (`"blei
ben"`), so it cannot pass silently, but nobody reading the file sees what is tested. The cell syntax only knows `\n`.
Proposal: a Gherkin comment above the table: `# the first line ends in U+00AD (soft hyphen)`.

### T10 — LOW: layout and reader changed together (refers to review F6)

`spec.md` §3 says a run whose layout **and** reader changed reports both `SourceLayout` and `PdfReader`; no scenario
shows it (the branches are covered one at a time). Proposal: one scenario under `Run.SettingsDrift` with "the run was
started with another source layout" plus "the run was read by the first PDF reader" on a PDF →
`"SourceLayout", "PdfReader"`.

## 3. Checklist notes (passed, for the record)

- Can fail / independent oracle / exact: every `Then` compares the full paragraph list with literals
  (`Should().Equal`); task 15 recorded both new scenarios red before the code change.
- Name matches assertion: yes for all 31; "Chapter openers far apart are kept" is a negative test of the ±2 page reach
  and does fail if the reach grows to 4.
- No shared paths, no environment dependence: page numbers parsed with `CultureInfo.InvariantCulture`; source PDFs in
  the per-scenario temp folder.
- No change detectors, no thinking-aloud comments.
- Near-duplicates: none worth merging today; T4 and T5 are the places where an outline pays off.

## 4. Vocabulary and steps

- New phrase: "the run was read by the first PDF reader" (`DriftSteps.cs`), reason recorded in `todo.md` task 3. Its
  `Remove("pdfReader").Should().BeTrue()` is a precondition guard, not logic.
- Extended, not new: "a PDF page with the lines:" takes an optional `page` column (a missing page number = an empty
  page). The step only groups lines by page; `When the page is split into paragraphs` now calls
  `PdfPagesToParagraphs` with the project's `TextRules`.
- Silent-green cells: no edge white space in cells, no `null`, no culture-formatted values; the Chinese cells are plain
  text. Only the invisible soft hyphen (T9).

## 5. Rules overview

`.doc/rules-overview.md` matches the diff: 125 → 128 rules (new `Reading.PdfRunningHeaders`, `Reading.PdfHeadings`,
`Reading.PdfPageJoin`); `Reading.PdfParagraphs` 4 → 8 scenarios, `Reading.Toc` 13 → 14, `Run.SettingsDrift` 18 → 22;
the new wording of `Reading.PdfParagraphs`, `Reading.PdfHeadings` and `Run.SettingsDrift` is in. `Meta` scenarios
green.

## 6. Coverage

Command:

```powershell
dotnet test BookTranslator.slnx --collect "Code Coverage;Format=cobertura" --results-directory <scratch>\cov
pwsh -File ~\.claude\skills\test-review\templates\coverage\Get-CoverageSummary.ps1 -Path <scratch>\cov -Base main
```

Totals (baseline, no earlier report to compare with):

| Assembly | Lines | Branches |
|---|---|---|
| BookTranslator.Core | 90.4 % (4269/4720) | 84.2 % (2518/2989) |

Changed production files:

| File | Lines | Branches |
|---|---|---|
| `Books/BookReader.cs` | 98.7 % | 94.4 % |
| `Books/TextRules.cs` | 100 % | 88.7 % |
| `Translation/RunFingerprint.cs` | 100 % | 70.6 % |
| `Translation/RunRestore.cs` | 100 % | 100 % |
| `Translation/TranslationSource.cs` | 100 % | 93.3 % |
| `Translation/ChunkedBook.cs` | 100 % | 92.9 % |
| `Projects/ProjectStore.cs` | 93.2 % | 73.0 % |
| `StringTables/StringTableSource.cs` | 98.3 % | 89.1 % |

Risks in the changed code (the other uncovered ranges of these files are on lines this feature did not touch):

| Location | What the code does | Risk if it is wrong | Severity | Proposal |
|---|---|---|---|---|
| `BookReader.cs:178` | drops a repeated last line (footer) | footers glued into sentences at every page end, page join blocked | `[HIGH]` | T1 scenario under `Reading.PdfRunningHeaders` |
| `BookReader.cs:179` | does not drop a one-line page twice | exception, the book cannot be read | `[MED]` | T2 scenario under `Reading.PdfRunningHeaders` |
| `BookReader.cs:134` | `ContinuesIn` of an empty line | `IndexOutOfRangeException` on a title before a blank line | `[MED]` | T3 scenario under `Reading.PdfHeadings` |
| `BookReader.cs:158` | `EndsHyphenated("")` | none: never called with empty text (lines and paragraphs are non-empty) | `[LOW]` | accept: guard for an impossible state |
| `TranslationSource.cs:85` | early return when a source has no reader and no layout | none: the checks below are null-safe | `[LOW]` | T7 accept |

Pre-existing partial branches outside the diff's lines (not in scope): `BookReader.cs:22, 29–30, 90–91` (unsupported
extension, bookmark page range), `RunFingerprint.cs:19, 30–37` (other settings fields), `TextRules.cs:74, 79`
(Chinese word count), `ChunkedBook.cs:54, 106, 186, 215`, `TranslationSource.cs:107`.

Changed files without coverage data: **none** (the diff does not touch `BookTranslator.App`).

## 7. Recommended follow-ups

1. T1 (HIGH), T2, T3 (MEDIUM): three scenarios, no production change expected; if one goes red, that is a bug found.
2. T4 (MEDIUM): two Scenario Outlines for the character sets.
3. T5, T8, T9, T10 (LOW): small scenario edits; can ride with the tasks above.
4. T6, T7: accept, as written.

Decisions (2026-12-13): T1–T5 and T8–T10 accepted as tasks 18–21 in `todo.md`; T6, T7 accepted as written. Phase 6
runs.
