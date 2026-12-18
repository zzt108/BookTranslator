# Review — PDF footnotes and layout model (Phase 4)

Reviewed 2026-12-18: `git diff main` (43 files, 12 commits on `feature/pdf-footnotes`) against `spec.md`; build and
tests run; the production files read in full (`PdfBookReader`, `PdfPageZones`, `PdfFootnotes`, `PdfFootnoteMarks`,
`PdfLayoutReader`, `PdfBodyHeadings`) and the plumbing diffs (`Book`, `ChunkedBook`, `TranslationRun`, `JobRunner`,
`NoteCollector`, `HeadingChapters`, `SourceBlock`, `SourceTab.razor`).

## Summary & verdict

**Ready for Phase 5 / merge after three small follow-ups (F1–F3).** The code does what the spec says: footnotes leave
the body, marks become `[^n]`, headings come from sizes, chapters from headings, zones and indents by position, and
every rule falls back to the old behaviour when its evidence is missing. No logic error, no leak and no spec
deviation in behaviour was found. The open points are stale user-facing docs, a spec that lags behind the tuning, and
two checks of the manual run that were not completed.

- Build: `dotnet build BookTranslator.slnx` — 0 warnings, 0 errors.
- Tests: `dotnet test BookTranslator.slnx` — 1182 passed, 0 failed, 0 skipped.
- Guided manual check (T18, `manual-check.md`): ran on both real books. Footnotes M1 and M2 pass (Hiob 143 notes, 57
  linked; Turning Point 41 notes, 40 linked). Chapters and TOC: Hiob passes; Turning Point passes with known leftovers
  (run 3b: TOC 89 → 34 entries, the rest logged in `plans-issues.md`). Reading time 2.5 s and 6.2 s (M5 ok). Not
  shown: the Source tab label (F3) and the count of page ends cut by a footnote (M4, F3).

## Spec compliance checklist

| Spec item | Status |
|---|---|
| 3.1 line model, no PdfPig types | ✅ `PdfLayout.cs` |
| 3.2 layout reader, per-page fallback, log line naming the page | ✅ `PdfLayoutReader.ReadPage`; unit test in `PdfLayoutReaderTests` |
| 3.3 metrics: book-wide body size, size jitter, line pitch, steady left edge, no fixed points | ✅ `PdfBookMetrics`, `PdfScaleInvarianceTests` |
| 3.4 zones: page numbers, running headers (same size), footnote block (gap, size, label, continuation) | ✅ |
| 3.5 headings: levels, clusters, drop caps, row order, body-size headings | ✅ plus `PdfBodyHeadings` (see F2) |
| 3.6 notes, marks, pairing, loose notes, counts | ✅ marks in `PdfFootnoteMarks` (see F2) |
| 3.7 `SplitPage` on lines, `Visible`, slot-aware `Join`, indent rule, `PdfReaderVersion` 3 | ✅ |
| 3.8 chapters from headings or page groups, bookmark TOC by block position | ✅ |
| §2 plumbing: `ReadNote` in `Book`, `BookSource`, `TranslationRun`, `JobRunner` (log only) | ✅ |
| §2 `SourceTab.razor` label | ✅ "PDF pages per chapter (no headings)" |
| §2 docs: backlog | ✅ `plans-issues.md` updated |
| §2 docs: user guide on PDF sources | ❌ stale (F1) |
| §5 scenarios P0–P5, F1–F8, M1–M7, J1, H1–H10, C1–C5, R1–R8, ReadNote, fallback | ✅ all present in `Reading.feature` / `Units` |
| `.doc/rules-overview.md` regenerated, `Meta` green | ✅ |

## Findings

**F1 — Medium — FIXED in `cb858e8` — User docs still described the old PDF reader.** T19's verification says "no stale text"; these lines
are wrong now:
- `docs/user-guide.md`, "PDF books": "running headers and footers (a first or last line repeated on nearby pages)",
  "Headings: a short line…", "Table of contents: from the PDF's bookmarks. A PDF without bookmarks gets no contents",
  "What can go wrong: a footnote at the bottom of a page stays in the text and can split the paragraph around it".
- `README.md` (~lines 221–227): "PDF: bookmarks only, no footnotes" and "A footnote at the bottom of a page stays in the
  text and can split the paragraph around it."
- Proposal: rewrite both: footnotes become `[^n]` notes at the chapter end (a note whose mark the scan lost is kept
  without a link); headings by size start chapters; the TOC is the bookmarks, else the headings; "PDF pages per
  chapter" only applies without headings; what can still go wrong (OCR marks on the baseline unlinked, cover lines in
  the TOC, tables and columns read as lines).

**F2 — Low — The spec lags behind the code.** Added during Phase 3 and not in §2 / 3.x: `PdfBodyHeadings.cs`,
`PdfLineRows.cs`, `PdfIndents.cs`, `PdfFootnoteMarks.cs` (marks were planned inside `PdfFootnotes`), `PdfBookMetrics`
`SizeJitter` use in zones, `PdfLayoutReader.LineSplitRatio`, `InternalsVisibleTo` for the Specs project. The
behaviour is described in 3.5 and the todo notes, so this is bookkeeping only. Proposal: add these files to §2 and
the component diagram, or leave the spec as the record of the design and let this review be the as-built record.

**F3 — Low — T18 is ticked, but two checks are open.**
- The Source tab label ("PDF pages per chapter (no headings)", spec §2) was not reported by the user in runs 3 and
  3b; only the build compiles it.
- M4 ("0 page ends still cut by a footnote") was never counted. The log line `PDF footnotes: …` is written only at
  the end of a translation run, so the Save in the app shows nothing; the read note was taken with the diagnostic
  tool instead.
- Proposal: one short look at the label (user opens the app, one sentence), and accept M4 as covered by the M1 reading
  of p20/p22 and by scenarios F1/J1, or count it with the diagnostic tool.

**F4 — Low (accepted risk) — OCR marks on the baseline stay unlinked.** Hiob links 57 of 143 notes; the other 86 are
loose notes at the chapter end, no sentence is cut. Already in `plans-issues.md`. Needs a spec decision (a digit
after a word is a mark when the page has a note with that label?), so it is not a bug of this change.

**F5 — Low (accepted risk) — A continued note whose first words look like a label.** `PdfFootnotes.Label` accepts
`\d{1,3}` followed by `.` or a space, so a continuation block that starts `10 Jahre später …` on the next page is
read as a new note 10, not as the rest of the open note. Only inside a block that is already small, below a gap, at the
page bottom, after an unfinished note: rare; the text is kept either way. No change proposed.

**F6 — Info — Performance.** Layout analysis adds about 0.3 s per book on top of the old reading (Hiob 2.5 s, Turning
Point 6.2 s). `ProjectStore.EnsureBook` reads the whole book at import, so a 400-page book costs a few seconds once;
the "read only the first pages" fallback of the spec was not needed.

No memory leak found: the layout is local to `Read` and dropped afterwards. Null safety: size-0 letters, null font
names and missing geometry are handled (`HasGeometry`, `IsMarkLine`, `DominantSize`).

## Recommended follow-ups

1. ~~F1: fix `docs/user-guide.md` and `README.md`~~ done in `cb858e8`.
2. F3: user checks the label in the app; decide on M4.
3. F2: add the new files to `spec.md` §2 (optional).

## As-built design

Deviation from the spec flow: the marks are detached **before** the zones, the notes are split **after** them, the
marks are linked in a **separate** step (`PdfFootnoteMarks`), and drop caps are joined **before** the headings are
found. `PdfBodyHeadings`, `PdfIndents` and `PdfLineRows` are helpers of `SplitPage`.

```plantuml
@startuml
start
:PdfLayoutReader: pages to lines\n(per-page fallback to plain text);
:PdfBookMetrics: body size, size jitter,\nline pitch, steady left edge;
:PdfFootnotes.DetachMarks: raised marks\nonto their body line;
:PdfPageZones.Clean: page numbers,\nrunning headers and footers;
:PdfFootnotes.SplitNotes: footnote blocks leave the page\n(continuations joined);
:PdfFootnoteMarks.Link: marks become slots,\nk-th mark <-> k-th note;
:PdfHeadings: drop caps joined,\nsize levels;
:SplitPage per page\n(PdfLineRows, PdfBodyHeadings, PdfIndents);
:page join over body blocks\n(loose notes to the last block of their page);
if (some block has a heading level?) then (yes)
  :HeadingChapters.Build;
else (no)
  :page groups of N pages + NoteCollector;
endif
:TOC: bookmarks by block position, else headings;
:Book (chapters, TOC, ReadNote);
stop
@enduml
```
