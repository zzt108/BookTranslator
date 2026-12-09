# Review — Translation queue

Branch: `feature/translation-queue`. Base: `origin/main` (`1dc119b`, already merged into `HEAD` by `659a9e5`; the
local `main` is behind it and is not a valid base). The whole feature is still uncommitted: the diff is the working
tree against `HEAD` plus the five untracked files (`TranslationQueue.cs`, `QueueFile.cs`, `QueuePanel.razor`,
`Queue.feature`, `QueueSteps.cs`).

## 1. Summary & Verdict

**Verdict: approved with one Medium finding (F1) worth fixing before the merge; no blocking findings.**

The feature matches the spec: a pure, Core-side `TranslationQueue` with its invariants, `QueueFile` with the restore
rules and the `.bad` fallback, a yield token in `TranslationRun` that is checked only before an untranslated chunk,
and a `JobService` whose worker is driven by the queue plus one pending interactive job. The UI follows §3 (queue
panel, Run tab, Pause / Stop, `Yielding`, busy rules), and the tray tooltip was extended with the queue state as
agreed in Phase 3.

The one real gap is the restore of a queue that was interrupted while a trial or retranslation had pushed its full
run aside (F1): that queue comes back *not* paused and starts by itself at the next app start.

Build and tests (2026-12-07):

- `dotnet build BookTranslator.slnx`: 0 warnings, 0 errors.
- `dotnet test BookTranslator.slnx`: 329 passed, 0 failed, 0 skipped.
- `dotnet test tests/BookTranslator.Specs --filter "Description=Queue"`: 27 passed.
- `.doc/rules-overview.md`: six `Queue.*` rules ✅ (27 scenarios); `Tray.StatusTooltip` 11 scenarios, 29 cases ✅.

Manual checks (todo task 15): eight of ten passed (one bug found and fixed on the way: Schedule as two changes).
Still open: the tray exit confirmation while a start time waits, and the yield while the real engine is starting
(needs the model). Task 15 is unchecked for that reason, and `plans-issues.md` lists the feature under
*Waiting for a manual check*.

## 2. Spec Compliance Checklist

| Spec item | Status | Note |
|---|---|---|
| §3 `TranslationQueue` API (`Add`, `Remove`, `MoveUp/Down`, `Retry`, `Schedule`, `Pause`, `Resume`, `Next`, `Succeeded`, `Failed`, `Interrupted`) | ✅ | |
| §3 invariants: one `Running`, slug once, not paused without a waiting entry | ✅ | `Normalize` after `Remove` / `Failed`; `Pause` checks itself; see F4 for a hand-edited file |
| §3 `Next` never starts a `Failed` entry, `Idle` while one runs, clears a reached `StartAt` | ✅ | |
| §3 `QueueFile.Save` / `Load(path, now)` restore rules | ⚠️ | rules as written are met; the "was running" case misses the yielded book (F1) |
| §3 unreadable file → `queue.json.bad`, empty queue, note logged as warning | ✅ | |
| §3 `ExecuteAsync(..., yieldAt)`, `RunYieldedException : OperationCanceledException` | ✅ | checked after the `Limit` break, before the title and the model call |
| §3 `yieldAt` never reaches the HTTP call; trials / retranslates get `default` | ✅ | |
| §3 `JobService` public API | ⚠️ | `NeedsExitConfirmation` became `ExitQuestion` (string); `ScheduleQueue(at)` added (F5) |
| §3 `JobPhase.Waiting`, `JobState.StartAt` removed; `Cancelling` → `Stopping`; `Yielding` added | ✅ | |
| §3 worker: wake-up `Channel<bool>` capacity 1, 15 s naps, pending interactive job first | ✅ | `DropWrite` mode; see F3 on the nap |
| §3 project, profile and title read at start | ✅ | `TitleOf` falls back to the slug; `RunAsync` loads the project again |
| §3 outcome mapping (success, failure incl. drift, yield, Pause, Remove) | ✅ | `Settle`; Pause during output writing keeps the success and pauses the rest |
| §3 yield during the engine start cancels the start at once | ✅ | code only, the manual check is open (§1) |
| §3 sleep blocker while a start time waits with waiting entries | ✅ | only `WaitUntil` returns a wake time, and it needs a waiting head |
| §3 `ProjectService.Delete` → `Forget`; `UnfinishedRuns` leaves out queued slugs | ✅ | |
| §3 UI: `QueuePanel` rows, ↑ / ↓ / Remove / Retry, Resume / Start now / Pause / start time, empty text | ✅ | see F2 on the start time while a book runs |
| §3 Run tab: Add to queue, Schedule only without a running full job, position / failed, Remove, `IsBusyWith` | ✅ | |
| §3 Trial / Review tabs disabled by `IsInteractiveBusy` | ✅ | |
| §3 `JobPanel`: Pause (with the hint text) / Stop, `Yielding`, "Queue starts at ddd HH:mm" | ✅ | |
| §3 tray exit confirmation names the case | ✅ | code only, the manual check is open (§1) |
| §3 tray tooltip shows the queue | ✅ | only without a job, unlike the §3 example (F6, agreed in Phase 3) |
| §4 tokens disposed when the job ends, under the lock | ✅ | `Running.Dispose` under `_lock`; nap CTSs in `using` |
| §5 every example of the six `Queue.*` rules is a scenario | ✅ | 27 scenarios; see F7 for cases beyond the examples |
| §2 `plans-issues.md` updated | ✅ | under *Waiting for a manual check* |

## 3. Findings

| ID | Severity | Finding |
|---|---|---|
| F1 | Medium | A queue whose full run had stepped aside is restored not paused and starts by itself |
| F2 | Low | The Dashboard sets a start time while a book runs; the Run tab does not |
| F3 | Low | A nap computed just after the start time waits 15 s instead of 0 |
| F4 | Low | `QueueFile.Load` handles only the first `Running` entry and loses the file if the rename fails |
| F5 | Info | API deviations from §3: `ExitQuestion`, `ScheduleQueue` |
| F6 | Info | Tray tooltip with a job does not name the waiting books |
| F7 | Low | Missing scenarios for behaviour the code has |

### F1 — Medium: a yielded queue is restored not paused

**Fixed 2026-12-09** (todo tasks 17–18): `QueueFile.Load` pauses every queue without a start time ahead; new
`Queue.Restore` scenarios for the step-aside and the user-paused cases; rule wording approved 2026-12-09.

Spec §1 and §4: "A queue interrupted while running is restored paused". `QueueFile.Load` implements that by looking
for a `Running` entry. But while a trial or a retranslation runs, the full run it pushed aside is no longer
`Running`: `Settle` has already turned it into `Interrupted(slug, pause: false)`, i.e. `Waiting` at the head of a
queue that is neither paused nor scheduled. `CancelAndWaitAsync` stops the interactive job with `StopReason.Stop`,
and `Settle` is not called for non-full jobs, so the file is saved as `{ paused: false, startAt: null, entries:
[{ dune, Waiting }] }`.

Failure scenario: a full run of "dune" is running at night; the user starts a trial, then exits from the tray while
the trial runs (or the app crashes). At the next start `Load` finds no `Running` entry, no pause and no start time,
so the worker starts "dune" right away — the "late, surprising start" §4 wanted to avoid.

Recommended fix (one line, in Core, testable): in `QueueFile.Load`, a queue with waiting entries that is not paused
and has no start time still ahead was running by definition (an idle, unpaused queue with a waiting book never stays
that way), so it is loaded paused. New `Queue.Restore` example: saved "dune" waiting, not paused, no start time →
loaded paused. The rule description would read "… is loaded paused if it was running …" instead of "if a book was
running"; the user owns that wording.

### F2 — Low: start time while a book runs

`QueuePanel` offers "Start the queue at [time]" whenever a book waits, including while a full run is running; the
Run tab hides "Schedule" in that case (§3: "offered only when no job of the queue runs"). Set on the Dashboard, the
running book goes on and the next ones wait for the time, and `JobPanel` shows "Queue starts at …" under a running
job. This is consistent with "the start time belongs to the queue", but the two pages disagree. Either hide the
control in `QueuePanel` too, or accept it and note it in the spec. Recommendation: accept and document; it is a
legitimate use ("finish this one, start the rest at 23:00").

### F3 — Low: nap after a just-reached start time

`SleepAsync` uses 15 s when `left <= 0`. `Next` returns `WaitUntil` only while `at > now`, but `left` is computed
with a later clock reading, so in a sub-millisecond window the start is up to 15 s late. Using `TimeSpan.Zero` for
`left <= 0` removes it. Cosmetic.

### F4 — Low: `QueueFile.Load` robustness

- Only the first `Running` entry is interrupted. A hand-edited file with two `Running` entries keeps the second one
  `Running`; `Next` then returns `Idle` forever and `Forget` refuses to remove it (Remove on the Dashboard still
  works). Interrupting every `Running` entry, or normalizing in the internal constructor, closes it.
- If `File.Move(path, path + ".bad")` throws (file locked), `JobService.LoadQueue` logs it and starts with an empty
  queue; the first `Save` then overwrites the unreadable original, so nothing is kept aside. Rare; worth one line in
  the log message at most.

### F5 — Info: API deviations

- `NeedsExitConfirmation : bool` became `ExitQuestion : string?`, so the tray message names the case without a
  second property. It also counts a pending interactive job as running. Better than the spec; update §3.
- `ScheduleQueue(at)` was added for the Dashboard's "Start the queue at [time]" (implied by §3 UI, missing from the
  API list).

### F6 — Info: tray tooltip with a running job

Spec §3 gave "Translating X · 12/240 · 2 waiting" as an example; the implementation shows the queue only without a
job, and the scenario "A running job hides the engine, the queue and the last outcome" pins that. The todo note
says the user decided the tooltip changes in Phase 3. Recorded here as a deviation from the spec text only.

### F7 — Low: missing scenarios

Behaviour that exists but has no scenario (candidates for Phase 5 or for the F1 follow-up):

- a queue saved **paused by the user** loads paused (`data.Paused` branch of `Load`; the rule names only the
  running case);
- ↓ (`MoveDown`), which the `Queue.Order` description names; only ↑ is exercised;
- a yield asked when every chunk is already in the store: no step aside, the output is written (the "untranslated"
  half of `Queue.Yield`);
- a file with a blank slug goes to `.bad` like an unparsable one.

## 4. Recommended Follow-ups

1. F1: pause a loaded queue that was running without a `Running` entry; new `Queue.Restore` example; rule wording
   for the user to approve.
2. F7: scenarios for the paused round trip, ↓, and the yield with every chunk stored.
3. F3, F4: small code fixes, no new rules.
4. F2, F5, F6: spec text updates only (or hide the Dashboard start time while a book runs, if preferred).
5. Finish task 15: the tray exit confirmation, and the engine-start yield with the real model.

## 5. Diagrams (as built)

Worker loop of `JobService`. Deviation from the spec diagram: the interactive job and the full run share one
execution path (`ExecuteJobAsync` → `Settle`), and saving happens inside each change, not once per turn.

```plantuml
@startuml
start
repeat
  if (exiting?) then (yes)
    :wait for the wake-up signal;
  elseif (interactive job pending?) then (yes)
    :run trial / retranslate;
    :LastOutcome;
  else (no)
    switch (queue.Next(now))
    case (Start(slug))
      :save queue.json;
      :load project, profile, title now;
      :run full job with a yield token;
      if (result?) then (success)
        :Succeeded(slug);
      elseif (removed) then
        :Remove(slug);
      elseif (paused or app stopping) then
        :Interrupted(slug, pause: true);
      elseif (yielded) then
        :Interrupted(slug, pause: false);
        note right: F1 - saved not paused;\nif the app exits now, it restarts by itself
      else (failed)
        :Failed(slug, message);
      endif
      :save queue.json;
    case (WaitUntil(at))
      :hold the sleep blocker;
      :nap up to 15 s or until woken;
    case (Idle)
      :release the sleep blocker;
      :wait for the wake-up signal;
    endswitch
  endif
  :notify Changes;
repeat while (app running?)
stop
@enduml
```

A trial asked for during a full run, as built (matches the spec sequence):

```plantuml
@startuml
actor User
participant "Trial tab" as Trial
participant JobService
participant TranslationRun as Run
participant TranslationQueue as Queue

User -> Trial : Run trial
Trial -> JobService : StartTrial(slug, profile, n)
JobService -> JobService : _pending = trial, Yield.Cancel(), phase Yielding
JobService --> Trial : accepted
Run -> Run : finishes the current chunk
Run --> JobService : RunYieldedException
JobService -> Queue : Interrupted(book, pause: false)
JobService -> Run : ExecuteAsync(trial plan)
Run --> JobService : trial result (LastOutcome)
JobService -> Queue : Next(now)
Queue --> JobService : Start(book)
JobService -> Run : ExecuteAsync(book plan, new yield token)
note right : continues after its saved chunks
@enduml
```

Restore at start (`QueueFile.Load`), with the gap of F1:

```plantuml
@startuml
start
if (file exists?) then (no)
  :empty queue;
  stop
endif
if (readable, every slug set?) then (no)
  :rename to queue.json.bad;
  :empty queue + note;
  stop
endif
if (a Running entry?) then (yes)
  :Interrupted(first Running, pause: true);
  note right: F4 - only the first one
elseif (saved paused, or start time passed?) then (yes)
  :Pause();
elseif (start time ahead?) then (yes)
  :keep the start time;
else (no)
  :not paused;
  note right: F1 - a yielded book lands here\nand starts at once
endif
stop
@enduml
```
