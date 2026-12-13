# DRY and SOLID — PDF reading (Phase 6)

Branch `feature/pdf-reading` against `main` (PR #30), production code only: `Books/BookReader.cs`, `Books/TextRules.cs`,
`Translation/RunFingerprint.cs`, `RunRestore.cs`, `TranslationSource.cs`, `ChunkedBook.cs`, `Projects/ProjectStore.cs`,
`StringTables/StringTableSource.cs`, plus the code they call or repeat. Reviewed 2026-12-13.

Terms: DRY = Don't Repeat Yourself (one piece of knowledge lives in one place); SRP = Single Responsibility Principle;
OCP = Open/Closed Principle; LSP = Liskov Substitution Principle; ISP = Interface Segregation Principle; DIP = Dependency
Inversion Principle; YAGNI = You Aren't Gonna Need It (an abstraction with one user is not worth it).

## 1. Summary & verdict

**Verdict: sound; one piece of knowledge is repeated three times, and the PDF reader outgrew its host class.** The
feature keeps its one decision point where the spec wanted it (`BookReader.PdfReaderVersionFor` is the only place that
says "this is a PDF"), and the new interface member `ITranslationSource.ReaderVersion` is honoured by both
implementations. No finding blocks the merge.

| ID | Principle | Severity | Cost |
|---|---|---|---|
| D1 | DRY | MEDIUM | small |
| D2 | SRP | MEDIUM | medium (a move) |
| D3 | DRY | LOW | trivial |
| D4 | naming / hidden contract | LOW | trivial |
| D5 | DRY (pre-existing, grown by one) | LOW | small |

## 2. Findings

### D1 — MEDIUM (DRY): "a run without `PdfReader` was read by version 1" is written three times

- `RunFingerprint.cs:43` — `other.PdfReader is { } now && (PdfReader ?? 1) != now`
- `RunRestore.cs:34–35` — `PdfReaderVersionFor(...) is { } version && (was.PdfReader ?? 1) != version`
- `TranslationSource.cs:88` — `source.ReaderVersion is { } now && ... (run.Fingerprint.PdfReader ?? 1) != now`

Evidence: the same rule ("a stored run with no reader version is version 1; compare only when the current source has
a version") with the literal `1` in each copy. When the reader goes to version 3 nothing changes here, so it holds for
now; but a change of the rule itself (for example "a run of version 1 and 2 are compatible") has to be found in three
files, and a missed copy fences a run in one screen and not in the other (Review would refuse while Run tab says
"unchanged").

Proposal: one method on the stored fingerprint, used by all three:

```csharp
/// <summary>Whether this stored run was read by another PDF reader than <paramref name="current"/>.</summary>
public bool ReadByOtherPdfReader(int? current) => current is { } now && (PdfReader ?? 1) != now;
```

`Diff` calls `ReadByOtherPdfReader(other.PdfReader)`, `RunRestore` `was.ReadByOtherPdfReader(PdfReaderVersionFor(...))`,
`EnsureSameLayout` `run?.Fingerprint.ReadByOtherPdfReader(source.ReaderVersion) == true`. Cost: three call sites, no
behaviour change; covered by the four PDF scenarios of `Run.SettingsDrift`. Benefit: the rule and its `1` live once.

### D2 — MEDIUM (SRP): PDF reading lives inside `BookReader`, unlike every other format

`BookReader.cs` is 263 lines; about 200 of them are the PDF pipeline (extract, clean, running headers, full widths,
split, stitch, chapters, bookmarks) and its version constant. Every other format has its own class next to it
(`EpubReader`, `DocxReader`, `MarkdownReader`, `PlainTextReader`); `BookReader` is otherwise a dispatcher by extension
plus the XHTML fallback. So `BookReader` now changes for two unrelated reasons: a new format, or a PDF heuristic — and
the PDF heuristics are exactly what the backlog entry "PDF leftovers after the page-end fix" will keep changing.

Proposal: move `ReadPdf`, `PdfPagesToParagraphs` and the private PDF helpers, `PdfReaderVersion` and
`PdfReaderVersionFor` to a new `Books/PdfBookReader.cs` (static class, same pattern as `EpubReader`); `BookReader.Read`
calls `PdfBookReader.Read`. Name it `PdfBookReader`, not `PdfReader`: `RunFingerprint` already has a property
`PdfReader`, and a type of the same name in that file reads badly. Callers to update: `RunFingerprint.cs`,
`RunRestore.cs`, `ChunkedBook.cs` (`PdfReaderVersionFor`), `ReadingSteps.cs` (`PdfPagesToParagraphs`). Cost: a
mechanical move of ~200 lines, four call sites, no behaviour change; the 31 PDF scenarios cover it. Benefit:
`BookReader` back to a dispatcher; the PDF pipeline reads top to bottom in one file. Best done before the leftovers
work starts, not during it.

### D3 — LOW (DRY): `Join` repeats `ContinuesIn`

`BookReader.cs:137` — `EndsHyphenated(text) && char.IsLower(next[0])` is `ContinuesIn(next)` written out (the next
line is never empty there). Two spellings of "the next line goes on in lower case" can drift apart, for example when
F2/M3 work teaches `ContinuesIn` about a leading quote mark. Proposal: `EndsHyphenated(text) && ContinuesIn(next)`.
Cost: one line.

### D4 — LOW (hidden contract): `RunFingerprint.Diff` is asymmetric, its parameter name hides it

`Diff(RunFingerprint other)`: since this feature, `this` must be the stored run and `other` the current one (only the
current side decides whether the PDF reader is compared). Two comments compensate (`RunFingerprint.cs:42`,
`RunRestore.cs:24`), and `RunRestore.Matches` relies on the order on purpose. Proposal: rename the parameter to
`current` and shorten the comments accordingly. Cost: one parameter, no call site changes (positional calls).

### D5 — LOW (DRY, pre-existing): "collapse white space" is written six times

`Regex.Replace(x, @"\s+", " ").Trim()` in `BookReader.cs:49`, `:90`, `:227` (the new local `Collapsed`),
`MarkdownReader.cs:65`, `SourceTitle.cs:10`, and without `Trim` in `HeaderKey` (`:183`). The diff adds one copy. The
knowledge is small and stable, so the risk is low. Proposal: backlog — a shared `internal static string
CollapseWhiteSpace(string text)` in `Books` (and a compiled `Regex`) when the area is touched next; not in this PR.

## 3. Considered, not findings

- **OCP / YAGNI — `ReaderVersion` generic, `PdfReader` specific.** `ITranslationSource.ReaderVersion` is format-neutral,
  while the fingerprint field and the refusal message say "PDF". A second versioned reader (EPUB) would need a field
  rename. Only one reader has a version, so a general mechanism now would be YAGNI.
- **LSP / ISP — `StringTableSource.ReaderVersion => null`.** A one-line member whose `null` means "no reader to depend
  on", which is exactly the interface's documented meaning; `EnsureSameLayout` handles it. No forced, unused behaviour.
- **DIP — `Translation` calls the static `BookReader.PdfReaderVersionFor`.** `Translation` already depends on `Books`
  (`ChunkedBook` reads the book through `BookReader.Read`); the direction is unchanged and the function is pure.
- **Cohesion — `ContinuesIn` / `EndsHyphenated` in `BookReader`, `EndsSentence` / `StartsParagraph` in `TextRules`.**
  The line-start knowledge is split between two classes, but `ContinuesIn` has a single user and is correct for Chinese
  by construction (`char.IsLower` is false there). Moving it is worth it only when the F2 (German quotes) work needs a
  script-aware version.
- **`RunFingerprint.Create` takes the reader version from the file name, `EnsureSameLayout` from `source.ReaderVersion`.**
  Both come from `PdfReaderVersionFor`, so they cannot disagree; one source of truth.

## 4. Recommended follow-ups

1. D1 and D3, D4: one small refactoring task (no behaviour change, suite green, no scenario changed).
2. D2: a separate task after the Phase 5 scenarios (tasks 18–21), so the new scenarios guard the move.
3. D5: a backlog line, not this PR.

Decisions (2026-12-13): D1, D3, D4 as task 22; D2 as task 23 after tasks 18–21; D5 to the backlog
("One helper to collapse white space").
