# Todo — A stop during the process launch leaves `llama-server` running

Spec: `spec.md` (this folder). Branch: `bug/engine-stop-during-launch` (from `main`). Rule: `Engine.HealthStates`
(changed) in `tests/BookTranslator.Specs/Features/Engine.feature`; steps in
`tests/BookTranslator.Specs/Steps/HealthSteps.cs`. Production change only in
`src/BookTranslator.Core/Engine/LlamaServerHost.cs`.

- [x] **1. Test seams and the guard for today's launch failure.** In `HealthSteps.FakeLauncher` add: a hook
  `Action? DuringStart` that `Start` runs after `Launches++` and before returning or throwing; a switch
  `bool Fails` that makes `Start` throw a `Win32Exception` (after the hook); the list of every `FakeProcess` it
  returned. New steps: `Given the server cannot be launched` (sets `Fails`) and
  `Then no launched server is still running` (every returned process has exited). Add the scenario
  "A server that cannot be launched has failed": states `Starting`, `Failed`; failure `Unknown`; the failure says
  "did not start"; 1 launch.
  Rule: `Engine.HealthStates` (example 4) · Feature: `Engine.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Engine"` green, count not 0; the
  existing `Engine.HealthStates` scenarios pass unchanged; no production code changed (`git diff --stat src` empty).

- [x] **2. A stop during the launch kills the late server.** First the scenarios, then the fix.
  New steps: `When the engine is stopped while its server is being launched` (the hook starts `StopAsync` without
  blocking on it; the step awaits the start and the stop, 5-second guard) and
  `When the engine is stopped while its server is being launched, and started again before the old server has exited`
  (with `the first server process exits late`: a second `StartAsync` after the first returned; asserts 1 launch,
  exits the first process, awaits stop and both starts, 5-second guard). Scenarios:
  "A stop during the launch ends the server that was being launched" (`200`; 1 launch; no launched server is still
  running; states `Starting`, `Stopping`, `Stopped`) and
  "A start after a stop during the launch waits for the late server to exit" (`200`; first exits late; 2 launches;
  states `Starting`, `Stopping`, `Stopped`, `Starting`, `Ready`). Run them: both red on today's code.
  Then in `LlamaServerHost`: `Session.Launched` (`TaskCompletionSource<IRunningProcess?>`,
  `RunContinuationsAsynchronously`); in `Launch` one `try`/`finally` from the `Starting` publish on, the `finally`
  completes `Launched` with the process or `null`; after `launcher.Start` a session that is not current returns
  `null` without registering `Exited`; `EndAsync` awaits `session.Launched.Task` after taking the session and kills
  that process instead of `session.Process`. Extend the rule description with the approved sentence (spec §5).
  Rule: `Engine.HealthStates` (examples 1, 2) · Feature: `Engine.feature`.
  **Verification:** the two new scenarios red before the fix (output shown), green after;
  `--filter "Description=Engine"` green, count not 0.

- [x] **3. A launch that fails after a stop leaves the engine Stopped.** Scenario
  "A launch that fails after a stop during it leaves the engine stopped": the server cannot be launched; stopped
  while its server is being launched; 1 launch; states `Starting`, `Stopping`, `Stopped`. Run it: red (today a
  `Failed` follows `Stopped`). Then in the `Launch` catch: when the session is no longer current, write
  `llama-server did not start: …` to the server log and return `null` without clearing, closing the log or
  publishing; when current, unchanged.
  Rule: `Engine.HealthStates` (example 3) · Feature: `Engine.feature`.
  **Verification:** the scenario red before the fix, green after; the task 1 scenario still green;
  `--filter "Description=Engine"` green, count not 0.

- [x] **4. Overview, backlog and full suite.** Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  In `.doc/plans-issues.md` mark the entry "A stop during the process launch leaves `llama-server` running" done by
  this bug.
  Rule: `Engine.HealthStates` in `.doc/rules-overview.md` · Feature: `Meta.feature`.
  **Verification:** `dotnet build BookTranslator.slnx` green with no warnings; `dotnet test BookTranslator.slnx`
  green, `Meta` included; the overview shows `Engine.HealthStates` with 4 more scenarios than before.

## Follow-ups from `review.md` and `test-quality.md` (Phase 2, 2026-12-07)

Accepted: all open findings (`review.md` F1, F2; `test-quality.md` T1–T5). No rule wording changes and no new
scenarios, so the overview counts stay 17 / 17. Mutation checks run in a scratch copy (`git archive HEAD` plus the
working-tree files, under the session scratchpad), never in the working tree.

- [x] **5. The launch error after a stop is in the server log** (`review.md` F2, `test-quality.md` T3). Add
  `And the log view ends with "llama-server did not start: The file cannot be run."` to the scenario
  "A launch that fails after a stop during it leaves the engine stopped". Existing phrase, no C#.
  Rule: `Engine.HealthStates` (example 3) · Feature: `Engine.feature`.
  **Verification:** scratch mutant with `Log(session, message);` removed from the `Launch` catch → this scenario red;
  working tree green with `--filter "Description=Engine"`, count not 0.

- [x] **6. `no launched server is still running` cannot pass on an empty list** (T4). In `HealthSteps.ThenNoneRunning`:
  `_launcher.Started.Should().NotBeEmpty().And.OnlyContain(...)`. No Gherkin change.
  Rule: `Engine.HealthStates` (example 1) · Feature: `Engine.feature`.
  **Verification:** `--filter "Description=Engine"` green, count not 0; "A stop during the launch ends the server that
  was being launched" still green.

- [x] **7. Stopped is published only after the old server has exited** (T1). In both restart steps
  (`the engine is stopped and started again before the old server has exited` and
  `the engine is stopped while its server is being launched, and started again before the old server has exited`)
  remember `_host.Status.State` right before `_launcher.First!.Exit(-1)`. New phrase
  `Then the engine was {} until the old server had exited` (asserts the remembered state; reason: the order of the
  publish and the exit is not observable with the existing steps — goes into the done note). Add
  `And the engine was "Stopping" until the old server had exited` to "A start asked after a stop is not stopped by it"
  and to "A start after a stop during the launch waits for the late server to exit".
  Rule: `Engine.HealthStates` (examples 2 and the existing restart scenario) · Feature: `Engine.feature`.
  **Verification:** the T1 scratch mutant (`Publish(final)` moved before the kill in `EndAsync`) → both scenarios red,
  output shown; working tree green with `--filter "Description=Engine"`, count not 0.

- [x] **8. The launch count before the exit is visible in the scenario** (T2). Both restart steps remember
  `_launcher.Launches` right before `First.Exit(-1)` instead of asserting it inside the `When`. New phrase
  `Then the number of servers launched before the old server had exited is {int}`, built like the existing
  `the number of launched servers is {int}` (reason in the done note: the title's claim moves from the `When` into a
  visible `Then`). Add `And the number of servers launched before the old server had exited is 1` to the same two
  scenarios.
  Rule: `Engine.HealthStates` · Feature: `Engine.feature`.
  **Verification:** scratch mutant where `StartAsync` skips `await ending.WaitAsync(ct)` → both scenarios red on the
  new `Then` (not on the `When`); working tree green with `--filter "Description=Engine"`, count not 0.

- [x] **9. Atomic check-and-clear in the `Launch` catch** (`review.md` F1). In `LlamaServerHost.Launch`, replace
  `IsCurrent(session)` + `lock (_state) _session = null;` with one lock step
  (`lock (_state) { current = _session == session; if (current) _session = null; }`) and branch on `current`; the
  not-current branch (log, return `null`) and the current branch (close log, `Fail`) are otherwise unchanged. Code
  only: the window is not reachable without a production seam (accepted in `review.md` F1).
  Rule: `Engine.HealthStates` (examples 3, 4) · Feature: `Engine.feature`.
  **Verification:** `--filter "Description=Engine"` green, count not 0; "A server that cannot be launched has failed"
  and "A launch that fails after a stop during it leaves the engine stopped" still green.

- [x] **10. Done notes, overview and full suite** (T5). Add the reason for the four phrases of tasks 1–2 to their done
  notes (they need the seam inside `launcher.Start`, spec §5), and the reasons of tasks 7–8. Regenerate the overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  Rule: `Engine.HealthStates` in `.doc/rules-overview.md` · Feature: `Meta.feature`.
  **Verification:** `dotnet build BookTranslator.slnx` green with no warnings; `dotnet test BookTranslator.slnx` green,
  `Meta` included; `git diff .doc/rules-overview.md` shows no change beyond task 4 (still ✅ 17 / 17).

## Done notes (Phase 3)

- Task 1: green (34 + the new scenario), no production change.
- Task 2: both new scenarios red on today's code (Launches 1 instead of 2; late server not exited), green after the fix.
- Task 3: the Launch catch was written together with task 2's fix (same try/finally), so the task 3 scenario was never run red; it is green now. Not verified red.
- Task 4: overview regenerated (Specs 204 green, Meta included); backlog entry marked done. `dotnet build BookTranslator.slnx` fails only on copying Core.dll into the App folder: the running BookTranslator app (pid 157464) locks it. Core and Specs build; the App source is untouched. Rerun the solution build after closing the app.
- New step phrases of tasks 1–2 (reason): `Given the server cannot be launched`, `Then no launched server is still running`,
  `When the engine is stopped while its server is being launched` and `…, and started again before the old server has exited`
  all need a seam inside `launcher.Start` (the `FakeLauncher.DuringStart` hook and `Fails`), which no existing step offers:
  the stop has to arrive before `Start` returns the process.
- Task 5: scratch mutant without `Log(session, message)` in the `Launch` catch → "A launch that fails after a stop during it
  leaves the engine stopped" red (`RecentLog[^1]` differs); working tree 37 / 37 green.
- Task 6: `NotBeEmpty()` added; 37 / 37 green.
- Task 7: new phrase `the engine was {} until the old server had exited` (reason: the order of the `Stopped` publish and the
  exit of the old server is not observable with the existing steps). Scratch mutant with `Publish(final)` before the kill →
  both restart scenarios red (`_stateBeforeExit` differs); working tree green.
- Task 8: new phrase `the number of servers launched before the old server had exited is {int}` (reason: the title's claim
  moves from the `When` into a visible `Then`). Note: with only `StartAsync` skipping `ending.WaitAsync`, the scenarios were red
  on the existing `the number of launched servers is 2` (the fake `HoldsPort` guard refuses the early launch); with the fake
  guard also removed in the scratch copy they are red on the new `Then` (found 2, expected 1). Working tree green.
- Task 9: check-and-clear is one lock step now; code only, no seam reaches the window (`review.md` F1). 37 / 37 green.
