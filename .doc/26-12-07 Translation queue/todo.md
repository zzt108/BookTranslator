# Todo: Translation queue

Spec: `spec.md` (approved 2026-12-07). Branch: `feature/translation-queue`.
Test commands: `dotnet build BookTranslator.slnx` · `dotnet test BookTranslator.slnx` ·
feature only: `dotnet test tests/BookTranslator.Specs --filter "Description=Queue"` (check that the count is not 0).

## Core

- [x] 1. `TranslationQueue` with `QueueEntry`, `QueueEntryState`, `QueueStep`, `QueueAddResult`
  (`src/BookTranslator.Core/Translation/TranslationQueue.cs`): `Add`, `Remove`, `MoveUp`, `MoveDown`, `Next`,
  `Succeeded`, invariants (one `Running`, slug once). New `Queue.feature` with the `Queue.Order` rule block and its
  six examples; new `tests/BookTranslator.Specs/Steps/QueueSteps.cs` (new area, new step vocabulary: reason in the
  done note).
  **Verification:** `Queue.Order` scenarios green; full test suite green.
  **Done:** new step phrases in `QueueSteps.cs` because no queue vocabulary existed; the two yield run steps are in
  `RunSteps.cs`, which owns the fake model.
- [x] 2. `Failed`, `Retry`, `Add` of a failed entry (`Retried`); `Next` skips failed entries. Rule `Queue.Failure`
  (`Queue.feature`), four examples.
  **Verification:** `Queue.Failure` scenarios green.
- [x] 3. `Pause`, `Resume`, `Interrupted(slug, pause)`, "never paused without a waiting entry", `Remove` of the
  running entry. Rule `Queue.Pause` (`Queue.feature`), four examples.
  **Verification:** `Queue.Pause` scenarios green.
- [x] 4. `Schedule(at)`, `StartAt`, `Next(now)` → `WaitUntil` / start with the time cleared, schedule ends a pause.
  Rule `Queue.Schedule` (`Queue.feature`), four examples. `Run.ScheduledStart` unchanged.
  **Verification:** `Queue.Schedule` and `Run.ScheduledStart` scenarios green.
- [x] 5. `QueueFile.Save` / `Load(path, now)` (`src/BookTranslator.Core/Translation/QueueFile.cs`) with the restore
  rules, `AtomicFile`, `queue.json.bad` for an unreadable file. Rule `Queue.Restore` (`Queue.feature`), five
  examples (round trip through a temp folder).
  **Verification:** `Queue.Restore` scenarios green.
- [x] 6. Yield in `TranslationRun.ExecuteAsync(..., CancellationToken yieldAt = default)` and
  `RunYieldedException`: checked only before an untranslated chunk, never passed to the model call, no output
  written. Rule `Queue.Yield` (`Queue.feature`): the two run examples (reusing "a book of N chunks", "the model was
  asked N times") and the `Interrupted(..., pause: false)` example.
  **Verification:** `Queue.Yield` scenarios green; `Run.*` scenarios still green.
- [x] 7. Regenerate `.doc/rules-overview.md`
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  **Verification:** the overview lists the six `Queue.*` rules as ✅; `Meta` scenarios green.

## App

> The App icon feature landed first, so the tray tooltip is extended here (user's decision, 2026-12-07): the queue's
> state is shown, `Tray.StatusTooltip` has a new description and scenarios, and `TrayJobPhase.Waiting` is gone.
> Done with task 9.
>
> Tasks 8-14 were built and verified together: removing `JobPhase.Waiting` breaks the UI until it is updated, so the
> temporary `Start(slug, at)` wrapper of task 8 was never needed.

- [x] 8. `AppPaths.QueueJson`; `JobService` holds a `TranslationQueue` (loaded with `QueueFile.Load`, saved after
  every change under `_lock`, a failed save logged) and offers `AddToQueue` (drift check), `Schedule`,
  `RemoveFromQueue`, `MoveUp`, `MoveDown`, `Retry`, `ResumeQueue`, `PauseQueue`, `Queue` (snapshot), `Forget`.
  The old `Start(slug, at)` stays as a thin wrapper until task 13.
  **Verification:** build green; full test suite green.
- [x] 9. Worker loop driven by the queue: wake-up `Channel<bool>` (capacity 1), `Next(now)` → start / nap toward
  `StartAt` (15 s) / idle; project, profile and title read at start; outcomes mapped to `Succeeded`, `Failed`,
  `Interrupted(pause: true)` ("Paused."), Remove ("Removed from the queue."). Sleep blocker also while a start time
  waits with waiting entries. `JobPhase.Waiting` and `JobState.StartAt` removed.
  **Verification:** build green; fake model by hand: three books added, they run one after another.
- [x] 10. Interactive jobs: one pending trial / retranslate, yield token set on the running full run
  (`JobPhase.Yielding`), engine start cancelled by a yield, `RunYieldedException` → `Interrupted(pause: false)`
  without `LastOutcome`, `Stop()` (`JobPhase.Cancelling` → `Stopping`), `IsInteractiveBusy`; refused only while an
  interactive job is pending or running.
  **Verification:** build green; fake model by hand: a trial during a full run waits for the chunk, runs, the full
  run continues.
- [x] 11. `ProjectService.Delete` calls `Forget`; `UnfinishedRuns` leaves out queued slugs; `NeedsExitConfirmation`
  wired into `TrayIcon` / `Program.cs` with the message naming the case.
  **Verification:** build green; by hand: deleting a queued project removes its row; exit while a start time waits
  asks for confirmation.

## UI

- [x] 12. `Components/Shared/QueuePanel.razor` on the Dashboard under `JobPanel`: rows with ↑, ↓, Remove, Retry,
  state and message; Resume queue / Start now / Pause queue / Start the queue at [time]; "The queue is empty.".
  Unfinished-run "Resume" → "Add to queue"; engine Start / Stop disabled only by `IsRunning`.
  **Verification:** build green; by hand on the Dashboard with the fake model.
- [x] 13. Run tab: "Add to queue", "Schedule" only when no queue job runs, current start time shown, "In the queue,
  position N of M" / "failed: message" with Remove; Restore / Reset by `IsBusyWith`. Remove the old
  `Start(slug, at)`.
  **Verification:** build green; by hand on the Run tab.
- [x] 14. `JobPanel`: "Pause" for a full run (new hint text), "Stop" for a trial / retranslate, `Yielding` and
  "Queue starts at ddd HH:mm" shown. Trial tab and Review tab buttons disabled by `IsInteractiveBusy`.
  **Verification:** build green; full test suite green; by hand.

## Close

- [ ] 15. Manual checks of spec §5 (fake model, `"fakeModel": true`, except the engine-start case): reorder and
  remove; trial and Translate again during a full run; Pause and Resume; Stop on a trial; a drifted book fails and
  the next starts; Schedule and restart before / after the time; exit confirmation; delete a queued project.
  The engine-start yield needs the real model: ask the user first.
  **Verification:** each check noted here with its result.
  **Results (2026-12-07, fake model, own data folder, driven through the browser):**
  - reorder; the next book starts without a click: OK.
  - trial during a full run (another book): trial ran, the full run continued: OK.
  - "Translate again" on the running book: OK.
  - Pause, then Resume queue: OK. Stop on a trial: the queue went on: OK.
  - drifted book fails in its row, the next one runs: OK.
  - Schedule: found a bug (the book started at once, because add and start time were two changes); fixed, then OK.
  - restart before the start time keeps it; a start time in the past loads paused: OK.
  - delete a queued project: its row disappears: OK.
  - **Not done:** exit confirmation from the tray (needs a click on the tray icon); the engine-start yield (needs
    the real model, ask the user first).
- [x] 16. `.doc/plans-issues.md`: entry to *Done* (or *Waiting for a manual check*), one line with rules and branch.
  **Verification:** the backlog reads correctly.

## Review follow-ups (review.md, 2026-12-09)

- [x] 17. F1 scenarios first (red): rule `Queue.Restore` in `Queue.feature`, description updated to the wording the
  user approved; new scenarios "A queue whose book stepped aside is loaded paused" (queue "dune", "hobbit", "dune"
  started, then interrupted by a yield → saved and loaded → paused, both waiting) and "A queue paused by the user is
  loaded paused" (F7: `Given the queue is paused` → paused). Existing steps only.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Queue"`: the step-aside scenario
  fails, the paused one passes; count not 0.
  **Done:** 29 run, 1 failed (`AQueueWhoseBookSteppedAsideIsLoadedPaused`: paused expected, found not paused); no
  new step phrase.
- [x] 18. F1 fix in `QueueFile.Load`: without a `Running` entry, a queue that is not paused and has no start time
  still ahead is loaded paused (`TranslationQueue.Pause` keeps it unpaused when nothing waits). Doc comment of
  `Load` updated.
  **Verification:** `dotnet build BookTranslator.slnx` 0 warnings; `dotnet test BookTranslator.slnx` all green,
  including the other `Queue.Restore` scenarios (start time ahead kept, failed stays failed).
  **Done:** `Load` schedules only a start time still ahead of an unpaused queue, every other queue goes through
  `Pause()`. Build 0 warnings; 330 of 331 passed, the one failure is the overview `Meta` check (task 19).
- [x] 19. Regenerate `.doc/rules-overview.md` (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`);
  review.md F1 marked fixed with a pointer to tasks 17–18; the `.version/pr-9` marker goes in with this commit.
  **Verification:** `Meta` scenarios green; `git status` shows `.version/pr-9` among the changes.
  **Done:** overview regenerated (one line, the `Queue.Restore` description); 331 of 331 passed; review.md F1 marked
  fixed.
