# Review — PDF endnotes, PR A (Phase 4, 2026-12-19)

Scope: `git diff main` of branch `feature/pdf-endnotes` (PR #35, 11 commits) against `spec.md`. PR B (superior-figure marks)
has not started and is not reviewed here.

## Summary & verdict

**Ready for merge as PR A**, with the follow-ups below recorded in the backlog (none blocks the merge).
`dotnet build BookTranslator.slnx`: 0 warnings, 0 errors. `dotnet test BookTranslator.slnx`: 1271 passed, 0 failed.

The guided manual check (T12) **ran**: Wallace *Attention Revolution* (122 of 122 notes linked, after fix F1) and Dream Yoga
(92 of 92, after fix F2); the user compared the note lists with the page images ("many matched, could not check all", no
mismatch). Controls unchanged: Magid, Schlütter, Beyond Belief. A third book with endnotes was **not** checked
by hand (the user closed T12 with two books); a library scan shows about 14 more books with linked endnotes (see
`handoff.md`), unverified against page images.

## Spec compliance

| Spec item | Status |
|---|---|
| §3.1-2 clean pages, page footnotes with the body-text guard, shared `Label` | done (T3) |
| §3.3 runs: reading order, column rejoin, edges per page, run end | done (T4, `PdfEndnotes.FindRuns`) |
| §3.4 note extent, stray glyph lines, label gap rule (D4) | done (T5) + row piece (T13) + indented paragraphs (T14), both added after the manual check; spec §3 point 4 updated |
| §3.5 pre-scan, restart rule | done (T6) |
| §3.6 pairing: one to one, nearest run, 80% both ways, size-5 rule (D2) | done (T7), greedy; a whole-matching variant was tried and **dropped** (below) |
| §3.7 section heading drop (Q2) | done (T9) |
| §3.9 `ReadNote` appends the endnote counts and rejections | done (T8) |
| `PdfReaderVersion` +1, user guide, rule descriptions, rules overview | done (version 5; T10; descriptions of `Reading.PdfFootnotes` and `Reading.PdfFootnoteMarks` carry the endnote wording) |
| Backlog entries | done (T11, plus the findings below) |
| PR B items (B1-B5) | not in this PR, by plan |

Deviations from the spec text (all small, none changes the design):
- A new file `PdfEndnoteLinking.cs` holds the book-level linking (`Build`, `ForPage`, `Finish`); the spec §2 listed the
  logic in `PdfEndnotes.cs` only. `PdfEndnotePairs.cs` also holds the group and mark types.
- Two rules were added by the manual check (row piece, paragraph indent); both have unit tests that were red first.
- The `Reading.PdfEndnoteGroups` examples 1-7 and `Reading.PdfEndnoteEnd` examples 1, 2, 4, 5, 6 are **unit tests**, not
  Reqnroll scenarios (the feature file has end-to-end scenarios for examples 1, 2, the read note, a rejection and the
  heading rule). Phase 5 should decide whether the Gherkin rules need more scenarios.

## Findings

| # | Severity | Finding | Status |
|---|---|---|---|
| F1 | high | Wallace: a piece of a split line (`Sutta.`) ended the run at note 37 | fixed (T13) |
| F2 | high | Dream Yoga: an indented paragraph inside a note ended the run; a full-width indented line looked centred | fixed (T14) |
| F3 | medium | **Pairing can take a far run** when the group's own run is damaged (Dream Yoga while F2 was open; Wallace *Dreaming Yourself Awake* with the OCR dot). Greedy "nearest fitting run" has no distance limit | open, backlog |
| F4 | low | OCR middle dot (`4·`) is not a label; accepting it exposed F3, so it stays out | open, backlog |
| F5 | info | **T15 was tried and dropped:** matching all groups and runs as a whole (most linked notes) fixes F3's hand-made case, but on 15 library books it gave +9 and -6 linked notes; Suzuki *Lankavatara* 29 → 24 lost a chain of five small pairs. Counting pairs first, or matching only large pairs, did not help (one existing test broke). The objective needs a page-distance term | recorded in `plans-issues.md` |
| F6 | info | Thresholds (80%, gap 2, size 5) were tuned on three books; the manual check added two more, with no mismatch found, but 10-note spot checks do not prove the 80% rule on other layouts | accepted |

No memory leak, quadratic loop or null-handling issue found in the new code: runs are found once, the pairing is
linear in groups and runs, endnote keys have their own prefix `e{page}:{label}:{k}` and cannot collide with page notes.

## Recommended follow-ups

1. Backlog F3 (page-distance limit for a skipped run) before accepting the OCR dot (F4); it needs a measured example, and
   the Wallace *Dreaming Yourself Awake* scan is one.
2. PR B (superior-figure marks, Schlütter) after this PR is merged.
3. Phase 5 (test review): the examples that exist only as unit tests; coverage of `PdfEndnotes.cs`, `PdfEndnotePairs.cs`
   and `PdfEndnoteLinking.cs`.

## As-built diagram

```plantuml
@startuml
start
:PdfBookReader: clean pages, detach raised marks;
:PdfFootnotes: bottom block, needs body text above;
partition "PdfEndnoteLinking.Build (once per book)" {
  :PdfEndnotes.FindRuns\nlabel runs, edges per page, row pieces (T13),\nindented paragraphs (T14), label gaps (D4);
  :PdfFootnoteMarks.PreScan\nmarks outside the runs -> groups (restart rule);
  :PdfEndnotePairs.Pair\ngreedy: nearest following run, 80% both ways,\nsize under 5 needs a large pair nearby;
}
if (pair accepted?) then (yes)
  :ForPage(i): marks become reference slots\n(keys e{page}:{label}:{k});
  :Finish: linked notes leave their pages;
  if (every note of the run linked?) then (yes)
    :heading lines above the run dropped;
  endif
else (no)
  :both stay text, rejection goes into ReadNote;
endif
:PdfText.EndNotes + Notes -> NoteCollector;
:[^n] in the text, note at the chapter end;
stop
@enduml
```

Difference to the spec diagram: the three build steps live in one new class `PdfEndnoteLinking`, and the per-page
`ForPage` / `Finish` split exists because only notes whose marks were actually consumed may leave their page.
