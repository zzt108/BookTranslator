# Review — PDF reading (Phase 4)

Branch `feature/pdf-reading` against `main` (3 commits, PR #30). Reviewed 2026-12-13.

## 1. Summary & verdict

**Verdict: ready to merge after the user's decision on F1.** The feature does what `spec.md` asks: page ends no longer
cut paragraphs, running headers go, headings stand alone, Chinese, watermark and soft hyphen are handled, and old PDF
runs are detected and fenced off until a reset. No logic error that breaks a tested path, no leak, no spec deviation
that was not agreed during the manual check (M1, M2 are recorded in `spec.md` and `manual-check.md`).

One medium finding (F1) is a gap in the heading rule that can still cut a sentence at a page top; it is a one-line
change but it touches approved rule wording, so it is the user's call. The rest is low.

Build and tests:
- `dotnet test BookTranslator.slnx`: **1021 passed, 0 failed**.
- `dotnet build BookTranslator.slnx`: Core and Specs build; the App's copy step failed only because the running app
  (`BookTranslator.exe`, PID 78728) locks `BookTranslator.Core.dll`. The App built into a scratch folder:
  **0 warnings, 0 errors**.

Guided manual check: **ran and passed** (2026-12-13, `manual-check.md`). The user saw `PdfReader` in the changed
settings, Review refused with "reset the run", the reset moved the 120 old chunks to `archive\20261213-002247\`.
Measured from the source chunks: Holotropic 7 of 128 chunk boundaries without a sentence end (was 34 of 121, all 7 a
section heading at a chunk end), Turning Point 7 of 274 (25 before M1), Antwort auf Hiob 8 of 70; no oversized chunk,
no `U+00AD` or watermark left. The optional retranslation of `0002_0002`, `0004_0003`, `0013_0004` did not run.

## 2. Spec compliance checklist

| Spec item | Status |
|---|---|
| §2 every listed file changed, no other caller of `BookReader.Read` / `new RunFingerprint` | ✅ |
| `PdfTextToParagraphs` gone, `PdfPagesToParagraphs` + `PdfParagraph(Text, Page)` | ✅ |
| Step 1 clean: watermark (case-insensitive), a line it emptied leaves no break, bare 1–4 digit lines | ✅ |
| Step 2 running headers: first/last line, digits → `#`, white space collapsed, ±2 pages, dropped on both | ✅ |
| Step 3 full width: 80th percentile; sparse page (< 5 lines) takes the median of full pages | ✅ |
| Step 4 split with `rules.EndsSentence` / `StartsParagraph` / `SentenceGlue`; de-hyphenation `-` and `U+00AD` | ✅ |
| Step 5 heading: starts a paragraph, < 50 %, no sentence end, no hyphen, not followed by a lower-case line | ✅ (gap: F1) |
| Step 6 stitch: skip empty pages, join unless sentence end or heading, joined paragraph keeps its first page | ✅ |
| Chapters by `PdfParagraph.Page`, `pageStarts` per page = first paragraph with `Page >= p` | ✅ |
| `TextRules.EndsSentence` / `StartsParagraph` with the spec's character sets | ✅ (gap: F2) |
| `PdfReaderVersion = 2`, `PdfReaderVersionFor` the one place deciding "is a PDF" | ✅ |
| `RunFingerprint.PdfReader`, `Diff` with stored null = 1, non-PDF never reports | ✅ |
| `RunRestore.Matches` comment; one "not restorable" message for layout or reader | ✅ |
| `ITranslationSource.ReaderVersion`; `EnsureSameLayout` refuses the reader first | ✅ |
| Run itself fenced: `TranslationRun.cs:278` (`EnsureSameLayout`), `JobRunner` / `JobService` (`EnsureNoDrift`) | ✅ |
| §5 scenarios for every example; rules overview regenerated, `Meta` green | ✅ |
| Guided manual check | ✅ passed |

## 3. Findings

### F1 — Medium: a lower-case first line of a page can be a heading and block the join

`BookReader.cs:244`. The heading test asks for "starts a paragraph" by position only (the first line of a page, after
an empty line or after a paragraph end); it does not ask that the line itself could start a paragraph
(`rules.StartsParagraph`). So a page that begins with the end of a sentence from the previous page, short and without a
sentence end, followed by a line that starts with a capital (a name, "I", a quote mark), is a heading:

```
page 1: "... the theory that was developed by"   (no sentence end)
page 2: "the young Sigmund"                       (short, lower case, no sentence end)
        "Freud in Vienna."
→ "... developed by" | "the young Sigmund" | "Freud in Vienna."   (expected: one paragraph)
```

The stitch then refuses the join (`!page[0].IsHeading`), and the sentence is cut twice. Confirmed with a scratch probe
of `PdfPagesToParagraphs` (two pages as above, `TextRules.Spaced`): three paragraphs, `"the young Sigmund"` alone on
page 2. It is likely in a PDF like
Turning Point, where the extractor merges lines and a normal line is below 50 % of the page's full width (M1). Not
measured: Turning Point still has 40 paragraphs that start in lower case, some of which may be this case.

Proposal: a line that starts in lower case (`ContinuesIn(line)`, Latin only) is never a heading. Rule wording of
`Reading.PdfHeadings` gets "that starts in a capital" or similar (the user owns the wording); one scenario under
`Reading.PdfPageJoin` with the example above; re-measure the 40 lower-case paragraphs of Turning Point.

### F2 — Low: German closing quotes are no sentence end

`TextRules.cs:18`. The Latin set `[.!?…:”"’)\]»›]` has the English closing quotes (`”` U+201D, `’` U+2019) and the
French closing guillemets (`»`, `›`), but not the German closing marks: `“` (U+201C, as in „Ja.“), `‘` (U+2018) and
`«` / `‹` (as in »Ja.«). In a German PDF a line ending in `.“` or `.«` does not end a sentence, so:
- at a page end the paragraph is joined with the first paragraph of the next page (two paragraphs merged; harmless for
  translation by the spec's principle, but chunks grow);
- inside a page a short last line of such a paragraph does not end it (same effect).

No sentence is cut, so it is low. "Antwort auf Hiob" is German; whether it uses these marks was not checked. Backlog
candidate; adding `“‘«‹` to the set needs care because `“` and `«` open a quote in English and French, and only a line
**end** is tested, where an opening mark is rare.

### F3 — Low: `)` and `]` end a sentence

`TextRules.cs:18`, as the spec decided. A citation at a page end inside a sentence (`… as shown by (Grof 1985)` ¦
`and later by …`) blocks the join and cuts the sentence. Not listed in `spec.md` §4. Accept, or note it in the backlog
entry "PDF leftovers after the page-end fix".

### F4 — Low (docs): the summary of `CleanPage` sits on `ContinuesIn`

`BookReader.cs:133–138`. The `<summary>` "The lines of a page without bare page numbers and the watermark …" is stacked
above the summary of `ContinuesIn`, so `ContinuesIn` has two summaries and `CleanPage` (`:145`) has none. Move it down
to `CleanPage`.

### F5 — Nit: `EnsureSameLayout` reads `run.json` twice

`TranslationSource.cs:86` and `:89` each call `RunManifest.Load(paths)`. One load into a local would do; the cost is a
second small file read per call, so it is a nit.

### F6 — Low (tests, for Phase 5): untested branches

- `DropRunningHeaders`: a one-line page whose only line is both a header and a footer (`!(footer && first[i] == last[i])`)
  has no scenario; without that guard it would remove two lines or throw.
- `spec.md` §3: "a run with a recorded layout whose reader changed reports both `SourceLayout` and `PdfReader`" has no
  scenario (it was not in the §5 examples either).
- "A run of another kind of book has no reader version" uses "a book of 2 chunks", not an EPUB as §5 says; the point
  (non-PDF) holds.

### F7 — Info: the backlog still lists the fixed bug

`.doc/plans-issues.md:139` "A page end of a PDF breaks paragraphs and sentences" is what this feature fixes. Remove it
(or mark it done) before the merge. M3 from the manual check ("ap- plied" inside a merged line) is not in the backlog
yet.

## 4. Recommended follow-ups

1. F1: decide; if yes, Phase 2 task (rule wording, scenario, code, re-measure Turning Point).
2. F4, F5: one small cleanup task.
3. F7: remove the fixed backlog entry; add M3 and F2 (and F3 if not accepted) to "PDF leftovers after the page-end fix".
4. F6: Phase 5 (test review) if run.

Decisions (2026-12-13): F1 fix accepted; F4, F5, F7 (with F2, F3, M3 to the backlog) as cleanup tasks; Phase 5 runs
after them. Tasks 15–17 in `todo.md`.

## 5. As-built diagrams

Deviation from the spec diagram: headings are marked while a page is split (not in a later step), and a heading at a
page end followed by a lower-case line on the next page is joined (M1).

```plantuml
@startuml
title ReadPdf as built
start
:Extract the text of every page\n(ContentOrderTextExtractor);
:Clean each page\n(watermark, bare page numbers);
:Drop running headers and footers\n(first/last line repeated within 2 pages);
:Full-line width per page\n(sparse page: median of full pages);
while (next page with text?) is (yes)
  :Split the page into paragraphs\nand mark headings;
  note right
    M1: a short line followed by a
    lower-case line is no heading.
    F1: a lower-case short line
    can still be one.
  end note
  if (last paragraph ends a sentence\nor first of the page is a heading\nor last is a heading not continued in lower case?) then (yes)
    :Keep the page break;
  else (no)
    :Join the first paragraph of the page\nto the last paragraph so far;
  endif
endwhile (no)
:Chapters every PdfPagesPerChapter pages\nby the page of a paragraph's first line;
:pageStarts and bookmarks;
stop
@enduml
```

```plantuml
@startuml
title An old PDF run after the update (as built)
actor User
participant "Run tab" as RunTab
participant "Review / Rebuild / Edit / Run" as UI
participant RunFingerprint
participant TranslationSources
participant "run.json" as Run
User -> RunTab : open the project
RunTab -> RunFingerprint : stored.Diff(current)
RunFingerprint --> RunTab : PdfReader (stored null counts as 1)
User -> UI : Review, rebuild, edit or start
UI -> TranslationSources : EnsureSameLayout(source)
TranslationSources -> Run : Fingerprint.PdfReader
Run --> TranslationSources : null (counts as 1)
TranslationSources --> UI : refused: PDF reader changed, reset the run
note right : checked before the layout hash,\nso runs without a layout are fenced too
User -> RunTab : Reset run
RunTab -> Run : chunks and run.json to archive
User -> UI : start the run
UI -> Run : new fingerprint, PdfReader = 2
@enduml
```
