# Review — A stop during the process launch leaves `llama-server` running

Phase 4, 2026-12-06. Branch `bug/engine-stop-during-launch`, compared with its base `main` (`f73b90f`).
The change is uncommitted in the working tree (5 modified files, this folder untracked).

## 1. Summary & Verdict

`Session` gets `Launched` (`TaskCompletionSource<IRunningProcess?>`, `RunContinuationsAsynchronously`). `Launch` runs
everything after the session is published (the `Starting` event included) in one `try`/`finally` whose `finally`
completes `Launched` with the started process or `null`. After `launcher.Start` a session that is no longer current
returns `null` without registering `Exited`; a launch that throws after a stop only writes the error to the server
log. `EndAsync` awaits `session.Launched.Task` and kills that process, so the kill stays in one place and `_ending`
still covers the late server's exit. Rule `Engine.HealthStates` got the extended description and 4 scenarios.

Build: `dotnet build BookTranslator.slnx` green, 0 warnings, 0 errors (the App build that failed in task 4 because the
running app locked `Core.dll` now passes; the app is closed). Tests: `dotnet test BookTranslator.slnx` — 204 passed,
0 failed, 0 skipped (`Meta` included; `.doc/rules-overview.md` shows `Engine.HealthStates` ✅ 17 / 17, 13 before).

Extra checks in this review:
- **Red on the old code.** The new `Engine.feature` and `HealthSteps.cs` were run against an export of `main`
  (`git archive HEAD`, scratchpad, working tree untouched): the 3 new behaviour scenarios fail for the expected
  reasons (`Starting, Stopping, Stopped, Failed` — one `Failed` too many; `Launches` 1 instead of 2; the launched
  server still running), the guard "A server that cannot be launched has failed" passes. This closes the gap noted in
  the task 3 done note (never run red).
- **Flakiness.** `--filter "Description=Engine"` run 5 times in a row on the working tree: 37 / 37 green each time.

**Verdict: approved.** The implementation matches the spec; no leak or deadlock found. One narrow residual race
(F1) and one missing assertion (F2) are minor and may be fixed now or parked.

## 2. Spec Compliance Checklist

- [x] `Session.Launched` as in §3, with `RunContinuationsAsynchronously`; `Process` kept and set before `Launched`
      completes.
- [x] `Launch`: one `try`/`finally` from the `Starting` publish on; the `finally` completes `Launched`
      (`TrySetResult(session.Process)`), also when a `StatusChanged` subscriber or an unexpected exception type throws.
- [x] After `launcher.Start`, a session that is not current returns `null` without an `Exited` continuation (§3).
- [x] `launcher.Start` throws, session current → session cleared, log closed, `Failed` "llama-server did not start: …"
      (unchanged behaviour, now guarded by a scenario).
- [x] `launcher.Start` throws, session not current → the message goes to the server log, `null`, no publish; the log
      is closed by `EndAsync` after `Launched` completed (§3).
- [x] `EndAsync` awaits `session.Launched.Task` after taking the session, kills that process, waits at most 10 s,
      disposes it, closes the log, publishes, completes `ended` in the `finally` (§3).
- [x] `StartAsync`, `IProcessLauncher`, `IRunningProcess`, `ILlamaServerHost`, `JobObjectProcessLauncher` and the App
      untouched (§2, §3).
- [x] `FakeLauncher`: `DuringStart` hook (one-shot), `Fails` (throws `Win32Exception` after the hook), `Started` list.
- [x] Steps: the four new phrases of §5, with the 5-second guard; the existing vocabulary reused elsewhere.
- [x] Scenarios for examples 1–4 under `Rule: Engine.HealthStates`; the 13 existing scenarios unchanged and green.
- [x] Rule description extended with the exact sentence drafted in §5.
- [x] `.doc/rules-overview.md` regenerated; `.doc/plans-issues.md` marks the entry done and nothing else (§2).
- [x] `Dispose` in the gap left out of scope (§1).

## 3. Findings

| # | Severity | Finding |
|---|---|---|
| F1 | Low | In the `Launch` catch, "is the session still current?" and `_session = null` are two separate lock steps. A stop between them yields `Starting, Stopping, Failed, Stopped`. |
| F2 | Low | No scenario checks that a launch failing after a stop writes "llama-server did not start: …" to the server log (spec §3, "the error only goes to the server log"). |
| F3 | Resolved | Task 3's scenario was never run red (done note). This review ran it against `main`: red as expected (see §1). |
| F4 | Info | The window "stop after the `IsCurrent` check, before the `Exited` continuation is registered" (spec §4) is covered by reasoning only; no seam reaches it. |
| F5 | Info | `EndAsync` awaits `Launched` without a time-out (accepted in spec §3): a `launcher.Start` that blocks would block `StopAsync` too. |
| F6 | Info | Pre-existing: an exception type outside the catch filter (e.g. `UnauthorizedAccessException`) or a throwing `StatusChanged` subscriber leaves the session current in `Starting` with no process. |
| F7 | Info | `Engine.feature`, `HealthSteps.cs` and `rules-overview.md` are LF in the working copy, the other files CRLF (`core.autocrlf=true`). Git normalizes them; no diff impact. |

Details:

- **F1.** Sequence: the catch sees the session as current; a stop now takes `_state`, publishes `Stopping`, and
  `EndAsync` takes the session and waits for `Launched`; the catch clears the (already empty) session, closes the log
  and publishes `Failed`; the `finally` completes `Launched`; `EndAsync` publishes `Stopped`. The end state is
  `Stopped` and nothing leaks (there is no process), so the stop still wins, but a `Failed` flashes in between.
  Before this change the same window ended in `Failed` after `Stopped`, so it got better, not worse. The window is a
  few instructions wide. Recommendation: make the check and the clear one step,
  `lock (_state) { current = _session == session; if (current) _session = null; }`, then branch on `current`. No
  scenario can reach the window without a new seam; a code-only fix is acceptable here.
- **F2.** The existing step `the log view ends with {}` (exact last line) would cover it: add
  `And the log view ends with "llama-server did not start: The file cannot be run."` to "A launch that fails after a
  stop during it leaves the engine stopped". Without it, dropping the `Log(session, message)` call stays green.
- **F4.** Reaching it would need a hook between `launcher.Start` returning and the check, i.e. a test seam inside
  production code. Not worth it; the reasoning in spec §4 holds against the as-built code (the `finally` completes
  `Launched` only after the continuation is registered, and `OnExited` returns early for a non-current session).
- **F5.** `Process.Start` returns or throws in practice; accepted risk, no action.
- **F6.** Unchanged by this bug, and slightly improved: `Launched` now completes, so a later stop still ends the
  session cleanly. Candidate for the backlog if it matters; out of this bug's scope.
- **F7.** Cosmetic. Leave it, or let the editor save these files with CRLF before the commit.

## 4. Recommended Follow-ups

1. F2 — add the log-line assertion (one step line, test only).
2. F1 — make the catch's check-and-clear atomic (a few lines in `Launch`, no new test).
3. Optional: a backlog entry for F6.
4. Commit scope: the fix, the scenarios, the regenerated overview and the backlog line fit one `fix:` commit; this
   folder (issue, spec, todo, review) goes with it as before.

## 5. Diagrams (as built)

Stop during the launch. Matches the spec's sequence; the only addition is the `finally` that completes `Launched` on
every path.

```plantuml
@startuml
participant "StartAsync\n(Launch)" as S
participant "StopAsync\n(EndAsync)" as T
participant "session.Launched" as Tcs
participant "IProcessLauncher" as L
S -> S : _session = session, _status = Starting
S -> S : try: publish Starting
S -> L : Start(...)
L -> T : (stop arrives in the gap)
T -> T : _session = null, _ending = ended, publish Stopping
T -> Tcs : await
L --> S : process
S -> S : not current: return null
S -> Tcs : finally: TrySetResult(process)
Tcs --> T : process (asynchronous continuation)
T -> L : Kill, wait for Exited (max 10 s), Dispose
T -> T : CloseLog, publish Stopped
T -> T : finally: complete _ending
@enduml
```

`Launch` after the session is published. Same flow as the spec's activity diagram; F1 marks the non-atomic step.

```plantuml
@startuml
start
:publish Starting;
:launcher.Start;
if (Start threw?) then (yes)
  if (session still current?) then (yes)
    :clear session, close log;
    note right: F1 - check and clear are two lock steps
    :publish Failed (did not start);
  else (no)
    :write the error to the server log;
  endif
  :finally: Launched = null;
  stop
else (no)
  if (session still current?) then (yes)
    :register Exited continuation;
    :finally: Launched = process;
    :return session;
  else (no)
    :finally: Launched = process;
    note right: EndAsync kills the process
    :return null;
  endif
endif
stop
@enduml
```

---

# Round 2 — follow-ups (tasks 5–10)

Phase 4, 2026-12-07. Same branch and base; still uncommitted (5 modified files, this folder untracked). Scope: the
changes of tasks 5–10 (`review.md` F1, F2; `test-quality.md` T1–T5), and the whole diff read again against `spec.md`.

## 6. Summary & Verdict

- **F1 (atomic check-and-clear):** done. The `Launch` catch decides "still current" and clears `_session` in one
  `lock (_state)` step and branches on the result; the not-current branch only logs and returns `null`, the current
  branch closes the log and fails, as before.
- **F2 / T3 (log line):** done. The scenario "A launch that fails after a stop during it leaves the engine stopped"
  ends with `And the log view ends with "llama-server did not start: The file cannot be run."`.
- **T4:** `ThenNoneRunning` is `NotBeEmpty().And.OnlyContain(...)`.
- **T1 / T2:** both restart steps capture `_launchesBeforeExit` and `_stateBeforeExit` right before
  `First.Exit(-1)`; the old in-`When` assertion is gone. Two new `Then` phrases, used by "A start asked after a stop is
  not stopped by it" and "A start after a stop during the launch waits for the late server to exit".
- **T5:** the reasons for the six new phrases are in the done notes.

Build: `dotnet build BookTranslator.slnx` green, 0 warnings, 0 errors. Tests: `dotnet test BookTranslator.slnx`
204 passed, 0 failed, 0 skipped (`Meta` included). `--filter "Description=Engine"` run 5 times: 37 / 37 green each time.
`.doc/rules-overview.md`: no change beyond task 4 (`Engine.HealthStates` ✅ 17 / 17); the follow-ups added steps, not
scenarios.

Extra check in this round: the T1 mutant (`Publish(final)` moved to right after `await session.Launched.Task`, before
the kill and the exit wait), in a scratch copy (`git archive HEAD` + the 3 working-tree files), run 10 times with both
restart scenarios: 10 / 10 red, both on `And the engine was "Stopping" until the old server had exited` (actual
`Stopped`). The working tree was not touched.

**Verdict: approved.** All accepted findings are fixed and verified. No new defect found; what remains is
informational (R1, R2 and the round-1 Info items F4–F7).

## 7. Spec Compliance Checklist (round 2)

- [x] Everything in §2 still holds (re-read against the current diff).
- [x] F1 fix stays inside the catch; the success path, `EndAsync`, `StartAsync` and the interfaces are unchanged.
- [x] No production seam added (F1 and F4 remain covered by reasoning, as accepted).
- [x] No rule wording change, no new scenario: overview counts unchanged.
- [x] New step phrases justified in the done notes (tasks 1–2, 7, 8).
- [x] Mutation checks were run in scratch copies only (todo, tasks 5, 7, 8; this review, T1).

## 8. Findings (round 2)

| # | Severity | Finding |
|---|---|---|
| F1 | Resolved | Check-and-clear in the `Launch` catch is one lock step (task 9). |
| F2 | Resolved | The log-line assertion is in place and kills the "no `Log` call" mutant (task 5). |
| R1 | Info | In "A start after a stop during the launch…" the T1 mutant is caught through timing: `EndAsync`'s continuation after `Launched` runs on the thread pool (`RunContinuationsAsynchronously`), and the step reads `Status` on its own thread. The real code is deterministic (`Stopped` is published only after the exit, so the green run cannot flicker); only the mutant's red is scheduling-dependent. Measured 10 / 10 red; the older restart scenario catches the same mutant deterministically (its `Launched` is already complete, the `await` does not yield). |
| R2 | Info | `the engine was {} until the old server had exited` checks one snapshot taken right before `Exit(-1)`, not the whole interval. Enough for the claim (nothing publishes between the snapshot and the exit in these steps); the wording is a slight overstatement. |
| F4–F6 | Info | Unchanged from round 1. F6 (exception outside the catch filter or a throwing subscriber leaves the session in `Starting`) is still not in the backlog; round 1 left that optional. |
| F7 | Info | `Engine.feature`, `HealthSteps.cs`, `rules-overview.md` still LF in the working copy (git warns it will normalize to CRLF). No diff impact. |

## 9. Recommended Follow-ups (round 2)

1. None required for this bug.
2. Optional: a backlog entry for F6 in `.doc/plans-issues.md`.
3. Commit scope: unchanged from round 1 (§4.4) — one `fix:` commit with the code, the scenarios and steps, the
   regenerated overview, the backlog line and this folder.

## 10. Diagram (as built, round 2)

`Launch` after the session is published. F1's non-atomic step is gone; otherwise as in §5.

```plantuml
@startuml
start
:publish Starting;
:launcher.Start;
if (Start threw?) then (yes)
  :lock: current = (session is current);\nif current: clear session;
  if (current?) then (yes)
    :close log;
    :publish Failed (did not start);
  else (no)
    :write the error to the server log;
    note right: EndAsync closes the log, publishes Stopped
  endif
  :finally: Launched = null;
  stop
else (no)
  if (session still current?) then (yes)
    :register Exited continuation;
    :finally: Launched = process;
  else (no)
    :finally: Launched = process;
    note right: EndAsync kills the process
  endif
endif
stop
@enduml
```
