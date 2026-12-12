# Test review — A book run never stops on one bad answer

Phase 5, 2026-12-12. Branch `bug/book-cut-off-chunk` against `main`, implementation uncommitted. No code was changed.

## 1. Summary & verdict

**Verdict: the scenarios are sound, but they leave seven behaviours of the new code unchecked. One of them matters.**

- 985 tests pass. No scenario in the diff pins a defect as expected behaviour; names match assertions.
- Every changed line runs during the tests, yet 7 deliberate defects in those lines leave the suite green (§3).
- `.doc/rules-overview.md` matches the diff: `Run.BadAnswer` 9 scenarios, `Run.Resume` 7,
  `Translation.PreviousContext` 8, `Translation.Retry` wording only. The `Meta` scenarios are green.

## 2. How the gaps were measured

Each mutant is one deliberate defect, applied to a copy of the repository outside the working tree, followed by
`dotnet test tests/BookTranslator.Specs`. "Survived" means all 985 tests stayed green.

Control: removing `state.FailedInARow = 0` after a usable answer turns `AUsableAnswerStartsTheCountAgain` red, so the
harness does see a defect the suite checks.

## 3. Findings

| ID | Severity | Mutant that survived | What a user would see | `review.md` |
|---|---|---|---|---|
| T1 | `[HIGH]` | A successful re-ask leaves the old `Not translated` warning | The translated chunk is still marked, and every later run asks it again and overwrites it | new |
| T2 | `[MED]` | Only a cut-off answer drops the previous passage, an empty one does not | An empty answer is retried with the same request that failed | new |
| T3 | `[MED]` | A chunk read from disk resets the in-a-row count | A broken profile is not stopped after three failures on a resumed book | F3 |
| T4 | `[LOW]` | A server failure after a bad answer brings the passage back | The third attempt can loop on the passage again | F4 |
| T5 | `[LOW]` | The title condition ignores `Kept` | A second title request after a kept first chunk | F1 |
| T6 | `[LOW]` | The kept-chunk note is not reported | The log does not say which chunk kept its source | F2 |
| T7 | `[LOW]` | The remaining-time estimate ignores kept chunks | Too short an estimate on a run that asks them again | F5 |

### Proposed scenarios

Existing step vocabulary only; no new step phrase is needed.

| ID | Rule · feature file | Scenario (input → expected) |
|---|---|---|
| T1 | `Run.Resume` · `Run.feature` | add `And the run does not need the model` to "A chunk that kept its source text is asked again" |
| T2 | `Translation.PreviousContext` · `Translation.feature` | answer `""`, then a good one → request 2 does not hold "PREVIOUS PASSAGE" |
| T3 | `Run.BadAnswer` · `Run.feature` | 4 chunks, chunk 3 stored, 9 cut-offs → the run fails at chunk 4 |
| T4 | `Translation.PreviousContext` · `Translation.feature` | cut off, "down", then an answer → request 3 does not hold "PREVIOUS PASSAGE" |
| T5 | `Translation.Title` · `Translation.feature` | no translated title, title request fails 3 times, chunk 1 cut off 3 times → 7 requests for 2 chunks |
| T6 | `Run.BadAnswer` · `Run.feature` | chunk kept → the notes are: two retries, then the kept note |
| T7 | `Run.RemainingTime` · `Run.feature` | timed requests, one kept chunk left to ask → the estimate counts its words |

## 4. Checklist items that fail

Only failures are listed.

| Severity | Scenario | Checklist item | Evidence |
|---|---|---|---|
| `[HIGH]` | A chunk that kept its source text is asked again | 1 (can it fail) | rule and spec say the warning is replaced; nothing asserts it (T1) |
| `[LOW]` | A trial keeps the source text too | 3 (name matches assertion) | asserts only the summary, not the stored text or the warning |
| `[LOW]` | Three chunks in a row without an answer fail the job · the trial variant | 4 (exact assertions) | the message is checked by a part: the "Reset run" advice and the trial's "Re-run from scratch" sentence can be lost unnoticed |
| `[LOW]` | the new steps as a whole | 10 (vocabulary) | tasks 3–5 of `todo.md` added step phrases without a done note (`review.md` F6) |

Silent-green cells (item 11): text cells are quoted, `""` is used for the empty answer, no culture, date or number
format is involved. Declarative steps (item 12): the scenarios read as behaviour and agree with their rules.

## 5. Coverage

```powershell
dotnet test BookTranslator.slnx --collect "Code Coverage;Format=cobertura" --results-directory <out folder>
pwsh -File <skill>\templates\coverage\Get-CoverageSummary.ps1 -Path <out folder> -Base main
```

| Assembly | Lines | Branches |
|---|---|---|
| BookTranslator.Core | 90.3 % (4195/4646) | 83.8 % (2414/2881) |

| Changed file | Lines | Branches |
|---|---|---|
| `TranslationRun.cs` | 99.6 % (251/252) | 94.4 % (134/142) |
| `ChunkedBook.cs` | 100.0 % (137/137) | 91.1 % (51/56) |

No changed source file lacks coverage data. No earlier report to compare with: these totals are the baseline.

**All changed lines and branches of this diff are covered.** What follows is older code in the two changed files.

| Location | What the code does | Risk if it is wrong | Severity | Proposal |
|---|---|---|---|---|
| `TranslationRun.cs:173-174` | refuses "from scratch" on a full run | finished chunks could be deleted; the UI does not offer it | `[MED]` | scenario under `Run.TrialLimit` |
| `TranslationRun.cs:277-278` | "Translate again": unknown chunk id, trial skips the layout check | a trial re-translation is refused or writes the wrong place | `[LOW]` | accept: the ids come from the chunk list |
| `TranslationRun.cs:308, 335, 342-348` | optional progress and note callbacks are absent | none: null-conditional calls | `[LOW]` | accept |
| `TranslationRun.cs:358` | compares the stored settings fingerprint | covered by `Run.SettingsDrift` for both outcomes; one compiler branch is left | `[LOW]` | accept |
| `ChunkedBook.cs:52, 183` | book without a table of contents, title and author fallbacks | wrong output title or author | `[LOW]` | accept: not touched here |
| `ChunkedBook.cs:103` | refuses saving an empty edited translation | an empty edit overwrites a translation | `[MED]` | backlog: scenario under the edit rule |
| `ChunkedBook.cs:166` | writes no output when no chunk is stored | an empty book file is written | `[LOW]` | accept |
| `ChunkedBook.cs:212` | filter on a failed delete of an old output file | another error type is swallowed or a locked file fails the run | `[LOW]` | accept |

## 6. Follow-up status (2026-12-12)

T1–T7 are done (`todo.md` tasks 8–14). Sections 1–5 describe the state before them.

- 991 tests pass; the build has 0 warnings; the overview is regenerated (`Run.BadAnswer` 11, `Run.Resume` 7,
  `Run.RemainingTime` 6, `Translation.PreviousContext` 10, `Translation.Title` 17 scenarios).
- All seven mutants were run again: each turns exactly one scenario red, the one written for it.
- No production code and no new step phrase.
- Still open: the three `[LOW]` checklist rows other than the T1 one (§4), and the older-code coverage risks (§5).
  Coverage was not measured again: no production line changed.

## 7. Recommended follow-ups

1. T1, T2 and T3: add to `todo.md` (Phase 2 → 3). T1 is one line in an existing scenario.
2. T4–T7: cheap, same feature files; take them in the same round or accept them here.
3. The two `[MED]` coverage rows are older code: backlog, not this PR.
