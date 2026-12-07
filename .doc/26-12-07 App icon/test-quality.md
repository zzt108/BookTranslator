# Test quality — App icon, with a status tooltip in the tray

Scope: the tests in the diff, `tests/BookTranslator.Specs/Features/Tray.feature` (rules `Tray.StatusTooltip`,
`Tray.TooltipLength`) and `tests/BookTranslator.Specs/Steps/TraySteps.cs`. Checklist: `test-review` skill,
`process.md` §5. Only failing items are recorded. Findings already in `review.md` are referred to, not repeated.

## 1. Summary

The scenarios are declarative, use literal oracles, a fixed `Now` with an explicit offset, quoted text cells and
`(null)`; `reqnroll.json` sets `missingOrPendingStepsOutcome` to `Error`, so a step typo fails the run. Two
scenarios cannot fail for a bug class their rule names (TQ1, TQ2), one silent-green risk depends on the machine
culture (TQ3); the rest is small.

| ID | Severity | Checklist item | Finding |
|---|---|---|---|
| TQ1 | [MED] | 1 Can it fail? | Percent "rounded down" is not distinguished from rounding |
| TQ2 | [MED] | 1 Can it fail? / 4 Exact | Length scenarios check only the end: cutting a fixed part stays green |
| TQ3 | [LOW] | 6, 11 Culture | `HH:mm` relies on `InvariantCulture`; this machine's culture hides a regression |
| TQ4 | [LOW] | 8 Near-duplicates | Idle scenario duplicates the `Off` row; two length scenarios are one outline |
| TQ5 | [LOW] | 10 Vocabulary | Two phrasings per setup; no done note for the new phrases |
| TQ6 | [LOW] | 1 Can it fail? | `DurationText` boundaries (exactly 1 min, exactly 1 h) untested |
| — | [LOW] | 1 Can it fail? | Surrogate-safe cut untested: see `review.md` F2 |

## 2. Findings

**TQ1 [MED] — rounding down is not tested.** Spec §3: the percent is `completed * 100 / total`, rounded down. Every
progress row uses 42/180 = 23.33 %, which is 23 whether it is rounded down or to nearest. A change to
`Math.Round` would stay green, and the tooltip could show 100 % before the last chunk. Add one row to
*A translating job shows its progress* where the two differ:
`2 | 3 | (null) | "BookTranslator / Hiob: 2/3 chunks (66%)"` (66.67 % → 66; nearest would give 67), or
`359 | 360` (99.72 % → 99; nearest would give 100).

**TQ2 [MED] — the length scenarios assert only the tail.** `Tray.TooltipLength` says *only the book title is
shortened*. The three scenarios check the length (127) and how the text ends. A defect that cuts a fixed part
instead (drops the `BookTranslator` line, or the `Engine running` line in the outcome scenario) and shortens the
title less would still produce 127 characters with the same ending, and stay green. Add a start check, e.g.
`And the tooltip starts with "BookTranslator / Engine running / Finished x"` (" / " as the line break, as in
`the tooltip lines are`), or assert the whole text through a step that builds the expected title from a length
(`a <n>-character title shortened to <m>`). The first is cheaper and reuses the existing " / " convention.

**TQ3 [LOW] — culture silent-green.** `TrayStatus.Time` formats with `"HH:mm"` and `CultureInfo.InvariantCulture`;
in a .NET custom format `:` is the culture's time separator, not a literal. If `InvariantCulture` were dropped,
the scenarios would still pass on any machine whose culture uses `:` (hu-HU, en-US, de-DE). The existing step
`Given the system culture is "<name>"` (`MonitoringSteps`) can pin it: one scenario under a culture whose time
separator is not `:` (fi-FI is the usual example; confirm its separator under ICU when writing the scenario),
expecting `starts at 23:00`. The integer parts (`42/180`, `23%`, `20 min`) are culture-neutral with the default
format and need no guard.

**TQ4 [LOW] — near-duplicates.**
- *An idle app shows only its name* has the same input (no job, engine off, no outcome) and the same expected text
  as the `Off` row of *Without a job the engine state is shown*. Keep one; the outline row is enough.
- *A long title of a running job is shortened* and *A title that fits exactly is kept* differ only in the title
  length and the ending: one Scenario Outline (`length | ending`) with rows 200 → `"…: 42/180 chunks (23%)"` and
  91 → `"x: 42/180 chunks (23%)"`. A third row, 92 (one over), would pin the boundary from the other side.

**TQ5 [LOW] — vocabulary.** All Tray steps are new; a new area needs its own phrases, but the todo has no done note
giving the reason (process §4). Two setups have two phrasings each:
- `a job for "<title>" in phase <phase>` and `a book with a <n>-character title is in phase <phase>`;
- `the last job for "<title>" <outcome> at <time>` and `a book with a <n>-character title <outcome> at <time>`.

The length variants exist because a 200-character title does not fit a table cell. One option: a title transform
that accepts `(<n> characters)` as a cell form (beside quoted text and `(null)`), so the length scenarios reuse
`a job for …` and `the last job for …`. Also, `Given the engine is Running` (the tooltip input enum) reads like
the existing `When the engine is started` / `stopped` (the real engine host); the keyword keeps them apart in
Reqnroll, but `Given the engine state is Running` would avoid the confusion for a reader. Proposals only.

**TQ6 [LOW] — `DurationText` boundaries.** The four spec values (30 s, 20 min, 1 h 20 min, 26 h 5 min) pass, but
the switch boundaries are not hit: `00:01:00` → `"1 min"` and `01:00:00` → `"1 h 0 min"`. A `<=` slip at either
boundary would stay green. Two rows in the progress outline cover them. (Behaviour is unchanged from the old
`JobPanel` code, so this is cheap insurance, not a found defect.)

## 3. Silent-green risks

| Risk | Status |
|---|---|
| Edge whitespace | covered: blank title is the quoted cell `"   "`; titles are quoted |
| Null versus empty | covered: `(null)` for start time and remaining; an empty title `""` is not tested but goes through the same `IsNullOrWhiteSpace` branch |
| Culture | gap: TQ3 |
| Dates and durations | covered: `yyyy-MM-dd HH:mm` parsed with `ParseExact`, durations split and parsed with `int.Parse` (a malformed cell throws) |
| Wall clock | covered: `Now` is a fixed value with an explicit `+01:00` offset |
| Step typo | covered: `missingOrPendingStepsOutcome` = `Error` |
| Enum cells | covered: unknown values fail the conversion |

## 4. Declarative steps

All scenarios read as behaviour (input state → *the tooltip is composed* → expected text). The `Rule:` descriptions
and the scenarios agree, with the one weakness of TQ2 (*only the title is shortened* is checked from the end only).
The step definitions are thin; the `outcome` word → `(Succeeded, Cancelled)` switch in `GivenLastJob` is a
transformation that throws on unknown words, which is acceptable.

## 5. Rules overview

`.doc/rules-overview.md` matches the diff: `Tray.StatusTooltip` 8 scenarios / 23 cases
(1 + 3 + 4 + 6 + 3 + 4 + 1 + 1), `Tray.TooltipLength` 3 / 3, both ✅; the totals line moved from 45 to 47 ✅.
The `Meta` scenarios are green in the Phase 4 run (294 passed).

## 6. Recommended follow-ups

1. TQ1: add a rounding row (`2 | 3` → `66%`).
2. TQ2: add a start check to the three length scenarios.
3. TQ3: one scenario under a culture whose time separator is not `:`.
4. TQ6: two boundary rows for `DurationText`.
5. TQ4, TQ5: merge the duplicates; decide on the title-length cell form and the `engine state` wording (rule
   wording and vocabulary are the user's call).
6. `review.md` F2: the surrogate-pair scenario.
