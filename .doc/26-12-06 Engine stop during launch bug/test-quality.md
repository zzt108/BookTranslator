# Test quality — A stop during the process launch leaves `llama-server` running

Phase 5, 2026-12-07. Scope: the test changes of branch `bug/engine-stop-during-launch` against `main` (uncommitted):
4 new scenarios under `Rule: Engine.HealthStates` in `tests/BookTranslator.Specs/Features/Engine.feature`, the
`FakeLauncher` seams and 4 new steps in `tests/BookTranslator.Specs/Steps/HealthSteps.cs`. Checklist: `process.md` §5
of the `test-review` skill; only failing items are recorded.

## 1. Summary

The four scenarios can fail: on `main`'s code the three behaviour scenarios are red for the expected reasons and the
guard is green (`review.md` §1), and they were 5 / 5 green on the working tree. Cells are quoted, the state list is
compared exactly (`Should().Equal`), and the new steps fail loudly when the seam did not fire
(`stop.Should().NotBeNull(...)`) or the host hangs (5-second guard).

One real gap: the clause the rule description adds, "the engine is Stopped only after that server has been killed and
has exited", is not pinned by any scenario (T1, shown by a mutant). The rest is minor.

## 2. Findings

| # | Severity | Scenario / step | Finding |
|---|---|---|---|
| T1 | [MED] | Rule `Engine.HealthStates` (all scenarios) | Can it fail? The new description clause "Stopped only after that server has been killed and has exited" has no check. A mutant that publishes `Stopped` before the kill and the exit wait stays green. |
| T2 | [LOW] | "A start after a stop during the launch waits for the late server to exit" | Name vs. visible assertion: the waiting is asserted only inside the `When` step (`Launches.Should().Be(1)` before `First.Exit`); the scenario text shows no `Then` for it. |
| T3 | [LOW] | "A launch that fails after a stop during it leaves the engine stopped" | Same as `review.md` F2: no check that the error reaches the server log; dropping `Log(session, message)` stays green. |
| T4 | [LOW] | Step `Then no launched server is still running` | Reads as "for all", so it can pass with nothing launched; today it is guarded only because the scenario asserts `the number of launched servers is 1` first. |
| T5 | [LOW] | Steps (vocabulary) | The 4 new phrases are justified in spec §5 ("each needs the test seam inside `launcher.Start`"), not in the task done notes as §4 of the process asks. |

Details:

- **T1.** Mutant, run in a scratch copy only (working tree untouched): in `EndAsync`, `Publish(final)` moved to right
  after `await session.Launched.Task`, before `Kill` and the exit wait; `ended` still completes in the `finally`.
  Result: `--filter "Description=Engine"` 37 / 37 green. Scenario 2 cannot see it because the second start waits for
  `_ending`, not for `Stopped`; its state list is the same in both orders. The existing scenario "the engine is stopped
  and started again before the old server has exited" has the same blind spot, so this is not only new code.
  Recommendation: in the step `…, and started again before the old server has exited`, remember the engine state just
  before `First.Exit(-1)`, and add a visible `Then`, for example
  `And the engine was "Stopping" until the old server had exited` (one new phrase; reason: the order of the publish and
  the exit is not observable with the existing steps). The same step can serve the older restart scenario. The rule
  wording itself stays as it is.
- **T2.** Acceptable as it mirrors the existing step `the engine is stopped and started again before the old server
  has exited`, which asserts the same way. If T1 adds a visible `Then`, consider a second one for the launch count
  (`And only 1 server was launched before the old server had exited`) so the title's claim is readable in Gherkin; or
  leave it.
- **T3.** Fix as in `review.md` F2: `And the log view ends with "llama-server did not start: The file cannot be run."`
  (existing phrase, exact last line).
- **T4.** Make the step self-guarding: `_launcher.Started.Should().NotBeEmpty().And.OnlyContain(...)`. No change to
  the Gherkin.
- **T5.** Documentation only; a one-line note under task 1 and task 2 closes it.

## 3. Vocabulary, silent-green risks, declarative steps

- **Vocabulary.** New phrases: `Given the server cannot be launched`, `Then no launched server is still running`,
  `When the engine is stopped while its server is being launched`,
  `When the engine is stopped while its server is being launched, and started again before the old server has exited`.
  All four need the seam inside `launcher.Start`, which no existing step offers (see T5). The steps stay thin:
  they set fake state, call `StartAsync` / `StopAsync` and assert; the only logic is the one-shot hook in
  `FakeLauncher.Start`.
- **Edge whitespace / null.** No free-text cells with edge whitespace and no nulls; every text cell is quoted
  (`"200"`, `"Starting"`, `"did not start"`). `Unknown` is an enum word (`{word}`), parsed with `Enum.Parse`, so a typo
  throws.
- **Culture.** Not involved: the steps parse `int` codes and enum names; no formatting of dates or numbers.
- **Wall clock.** The 5-second `WaitAsync` guards are real time, as in the existing restart step; they only turn a
  hang into a failure. The 10-second `Task.Delay` in `EndAsync` is never reached in these scenarios (the processes exit
  on `Kill` or by the step).
- **Declarative.** The scenarios read as behaviour. The long `When … and started again before the old server has
  exited` is a compound step, but it follows the existing restart step's pattern. Rule description and scenarios agree,
  except for the unpinned clause (T1).
- **Near-duplicates.** "A stop during the launch ends the server…" and "A launch that fails after a stop…" differ in
  their `Then` lines as well, so they stay separate scenarios, not an outline.

## 4. Rules overview

`.doc/rules-overview.md` matches the diff: the `Engine.HealthStates` row has the extended description word for word as
in `Engine.feature`, status ✅, 17 scenarios (13 before + 4), feature `Engine.feature`. No other row changed. `Meta`
green in the full run (204 / 204).

## 5. Recommended follow-ups (for Phase 2)

1. T1: make the "Stopped only after the exit" order visible and checked (step state capture + one `Then`); verify
   with the mutant above that it goes red.
2. T3 / `review.md` F2: the log-line assertion.
3. T4: `NotBeEmpty()` in `ThenNoneRunning`.
4. `review.md` F1: atomic check-and-clear in the `Launch` catch (code only).
5. T2, T5: optional.
