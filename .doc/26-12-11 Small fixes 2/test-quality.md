# Small fixes 2 — test quality (Phase 5)

Scope: the scenarios and steps in `git diff main...HEAD -- tests` (branch `feature/small-fixes-2`), checked with the
test quality checklist (`test-review` skill, `process.md` §5). Only failing items are recorded.

## 1. Summary & verdict

Six scenarios are new or changed: four under `Run.RemainingTime` (`Run.feature`), two under `Tray.StatusTooltip` /
`Tray.TooltipLength` (`Tray.feature`). All are green (907/907, see `review.md`). The oracles are literal seconds and
literal tooltip texts, the clock is a `FakeTimeProvider`, and tray dates are parsed with `InvariantCulture` and a fixed
offset, so there is no wall-clock, culture or time-zone dependence. No near-duplicates, no thinking-aloud comments.

**Verdict: good; no `[BUG]` or `[HIGH]`.** Five `[LOW]` findings: one scenario only partly able to fail, two small
gaps in the spec's edge cases, one implicit step coupling, one missing done note. None blocks the merge.

The UI parts (the 1 s countdown in `JobPanel`, the "Unsaved changes" marker, the Stay / Discard question) have no
automated test, as agreed in `spec.md` §5 (no bUnit in the repo); they are covered by the manual check, todo task 9.

## 2. Findings per scenario

### `Run.RemainingTime` — "A repair estimates from the asked lines"

**T1 `[LOW]` — checklist 1 (can it fail?).** Same as `review.md` F1: the old repair estimate (wall-clock time since
the repair started) gives the same 10 seconds, because nothing outside the requests takes fake time. The scenario does
pin what the rule says about the repair (time per asked line) and the new `Finish`, so it is not empty; it only cannot
catch a return to wall-clock time in the repair. There is no seam today to make the reading and writing around a
request take fake time, and adding one only for this would be more code than the risk is worth.
**Proposal:** accept.

**T2 `[LOW]` — checklist 12 (declarative).** The setup reads as a script: `batch 1 is edited to "[1] Das ist ein
Test."` puts the German source back as the "translation", which is how the existing vocabulary makes a line open
again. A reader has to know that trick to see that two lines in two chunks are waiting for the repair. It reuses
existing steps (good, no new phrase), so a rewrite is not worth a new step.
**Proposal:** accept; if a "line {int} of batch {int} is left untranslated" phrase ever appears in the vocabulary,
switch to it.

### `Run.RemainingTime` — "The title proposal does not count"

**T3 `[LOW]` — checklist 10 (no logic in steps).** `GivenRequestDuration` gives the title duration to the *first*
model call of the scenario (`_timedCalls++ == 0`). That relies on the title proposal being the first request of a run.
If the run ever asked the title later, the 50 seconds would land on a chunk request and the scenario would go red
for a confusing reason (not silently green, so the risk is only a misleading failure). The XML comment on the step
states the assumption.
**Proposal:** accept. If it ever bites, key the duration on the request kind (the title prompt) instead of its
position.

### `Run.RemainingTime` — "Nothing is estimated before the first chunk is done"

**T4 `[LOW]` — gap against `spec.md` §4.** The scenario checks only the report sent before any chunk (report 0). Two
edge cases of the spec reach the same `translatedWords > 0` guard by another way and are not tested:
- a resumed run whose first chunk is already on disk: the report after chunk 1 has nothing translated in this session,
  so it must carry no estimate;
- a chunk of 0 words (spec: "no division by zero").

The guard is one line and visibly right, so this is a gap, not a suspected defect.
**Proposal:** one more example under the rule, with existing steps only:

```gherkin
Scenario: A chunk already on disk gives no estimate
  Given a book of 3 chunks
  And the chunks "1" are already translated
  And every request takes 10 seconds
  When the book is translated
  Then the report after chunk 1 has no remaining time and no finish time
```

The last line would be a new phrase (a variant of "the first reported progress has no remaining time and no finish
time"); the alternative is to generalise that phrase to "the report after chunk {int} …" and use chunk 0 for the
existing scenario. Rule wording unchanged.

### `Tray.StatusTooltip` — "A job with a finish time shows it instead of the time left"

**T5 `[LOW]` — checklist 10 (vocabulary, done note).** The new step phrase `it will be done at {}` has a reason in its
XML comment ("New input of the rule"), but todo task 5's done note does not name it, as `CLAUDE.md` asks for every new
phrase. The other three new phrases are named in task 2's done note.
**Proposal:** add one sentence to task 5's done note.

### Checked and passing (no finding)

- "The remaining time follows the words that are left": the finish oracle is the fake clock at the moment of the
  report plus a literal 100 seconds, not the production formula (checklist 2 passes).
- "The title proposal does not count": fails with the old code (60 seconds instead of 10), so it can fail.
- "A finish time on another day still fits, the title gives way": exact length (127) and exact ending; it proves that
  the title is cut and the finish time is not.
- Tray outline: exact texts, both the same-day and the other-day format; `Remaining` is set in both rows, so "instead
  of the time left" is really asserted.

## 3. Vocabulary, silent-green risks, declarative steps

- **New step phrases (4):** `the title proposal takes {int} seconds`, `the finish time after chunk {int} is {int}
  seconds after the chunk was done`, `the first reported progress has no remaining time and no finish time` (reasons in
  todo task 2), `it will be done at {}` (reason in the step's comment only, T5). The wording of the finish step differs
  from the todo draft ("after the chunk was done" instead of "after chunk {int} was done"); the done note records it.
- **Changed steps:** `the remaining time after chunk {int} is {int} seconds` now reads the reports of the last run or
  repair only (`_runFrom`), so a repair after a run is not mixed up with it; `Single` became `FindIndex`, which takes
  the first match. Within one run each `Completed` value is reported once, so this loses no strictness.
- **Silent-green cells:** none. Text cells are quoted, dates use `yyyy-MM-dd HH:mm` with `InvariantCulture` and a fixed
  offset, durations are parsed with `InvariantCulture`, the run numbers are integers.
- **Declarative:** all scenarios read as behaviour except the repair setup (T2). The `Rule:` description and its four
  scenarios agree.

## 4. Rules overview

`.doc/rules-overview.md` matches the diff: `Run.RemainingTime` new with 4 scenarios / 4 cases, `Run.TrialLimit`
5 → 4 (the moved scenario), `Tray.StatusTooltip` 13/33 → 14/35 (one outline with two rows), `Tray.TooltipLength`
4/8 → 5/9, totals ✅ 115 → 116. The `Meta` scenarios are green.

## 5. Recommended follow-ups

1. T4: add the "chunk already on disk" example under `Run.RemainingTime` (optional, small).
2. T5: one sentence in todo task 5's done note.
3. T1–T3: accept as they are.
