# Spec: Translation queue

Feature folder: `.doc/26-12-07 Translation queue/`. Request and agreed decisions: `001 Translation queue.md`.

## 1. Context & Goal

Today `JobService` runs exactly one job: `Enqueue` refuses a second job while one is current, every start button is
disabled while any job runs, a scheduled start occupies the app until its time, and nothing about a job survives an
exit.

Goal: several books can be lined up and translated one after another without the user starting each one.

- Only **full runs** are queued. A **trial** or a **"Translate again"** (retranslate one chunk) is short and
  interactive and is never queued: asked for during a full run, it waits for the current chunk to finish, the full
  run steps aside ("yields"), the interactive job runs, then the same book continues and the queue goes on.
- The queue is shown and edited on the Dashboard (↑, ↓, Remove, Retry, Resume, start time). The Run tab adds a book
  ("Add to queue") or adds it and sets the queue's start time ("Schedule").
- The start time belongs to the queue, not to a book. While the queue waits for it, nothing is busy.
- A failed book stays in the list as failed and is skipped; the queue goes on.
- The full run's Cancel button becomes **Pause** (same function as today's Cancel: chunks kept, the chunk in progress
  lost) and pauses the queue. A trial / retranslate gets **Stop**; it stops only that job.
- The queue is saved to `queue.json` and restored at start: paused if it was running, waiting if its start time is
  still ahead.

Out of scope: drag-and-drop reordering, a history of finished books (the "Last job" card stays one outcome), a fix
for the MSIX folder redirection (see §4), the tray tooltip text itself (App icon feature, see §3 "Tray tooltip").

## 2. Affected Files

Core (`src/BookTranslator.Core`):
- `Translation/TranslationQueue.cs` — **new**: `TranslationQueue`, `QueueEntry`, `QueueEntryState`, `QueueStep`,
  `QueueAddResult`.
- `Translation/QueueFile.cs` — **new**: load / save `queue.json`, restore rules.
- `Translation/TranslationRun.cs` — **modify**: `ExecuteAsync` takes a yield token; new `RunYieldedException`.

App (`src/BookTranslator.App`):
- `Services/JobService.cs` — **modify** (main change): queue-driven worker, interactive jobs, yield, pause / stop,
  queue API, persistence.
- `Hosting/AppSettings.cs` — **modify**: `AppPaths.QueueJson`.
- `Hosting/TrayIcon.cs`, `Program.cs` — **modify**: exit confirmation also when a start time waits.
- `Services/ProjectService.cs` — **modify**: deleting a project removes its queue entry.
- `Components/Shared/QueuePanel.razor` — **new**: the queue list on the Dashboard.
- `Components/Shared/JobPanel.razor` — **modify**: Pause / Stop, yield phase, no `Waiting` phase.
- `Components/Pages/Dashboard.razor` — **modify**: `QueuePanel`; unfinished-run "Resume" → "Add to queue"; engine
  buttons.
- `Components/ProjectTabs/RunTab.razor` — **modify**: "Add to queue", "Schedule", queue position, Remove, busy rules.
- `Components/ProjectTabs/TrialTab.razor`, `Components/ProjectTabs/ReviewTab.razor` — **modify**: enabled during a
  full run.

Tests and docs:
- `tests/BookTranslator.Specs/Features/Queue.feature` — **new**: rules of §5.
- `tests/BookTranslator.Specs/Steps/QueueSteps.cs` — **new** step definitions (new area, new vocabulary).
- `.doc/rules-overview.md` — regenerated.
- `.doc/plans-issues.md` — the *Ideas* entry moves to *In progress* at Phase 2, to *Done* at the end.

## 3. Architecture & Data Flow

### Core: `TranslationQueue` (pure, no I/O, no clock of its own)

The list logic lives in Core so the Specs project (which references Core only) can test it. It is a plain mutable
class, not thread-safe: `JobService` uses it under its lock.

```csharp
public enum QueueEntryState { Waiting, Running, Failed }
public sealed record QueueEntry(string Slug, QueueEntryState State, string? Message = null);
public enum QueueAddResult { Added, Retried, AlreadyQueued }

public abstract record QueueStep
{
    public sealed record Start(string Slug) : QueueStep;          // the head waiting entry, now Running
    public sealed record WaitUntil(DateTimeOffset At) : QueueStep;
    public sealed record Idle : QueueStep;                         // nothing to start: empty, all failed, or paused
}

public sealed class TranslationQueue
{
    public IReadOnlyList<QueueEntry> Entries { get; }
    public bool Paused { get; }
    public DateTimeOffset? StartAt { get; }

    public QueueAddResult Add(string slug);          // Failed entry → Waiting at the end (Retried)
    public void Remove(string slug);
    public void MoveUp(string slug);  public void MoveDown(string slug);
    public void Retry(string slug);                  // Failed → Waiting, at the end
    public void Schedule(DateTimeOffset at);         // replaces StartAt, clears Paused
    public void Pause();                             // clears StartAt; Paused only if a Waiting entry exists
    public void Resume();                            // clears Paused and StartAt

    public QueueStep Next(DateTimeOffset now);       // StartAt reached → cleared, head starts
    public void Succeeded(string slug);              // removed
    public void Failed(string slug, string message); // Failed, stays in place, skipped
    public void Interrupted(string slug, bool pause);// Waiting, moved to the head; pause → Paused
}
```

Invariants (checked after every change): at most one `Running` entry; a slug occurs once; `Paused` is false when no
entry is `Waiting`. `Next` never starts a `Failed` entry and returns `Idle` while an entry is `Running`.
Order is the list order; ↑ / ↓ swap with the neighbour, at the ends they do nothing.

`QueueFile` (Core, I/O through `AtomicFile` and `Json`):
- `Save(string path, TranslationQueue queue)`: writes `{ paused, startAt, entries: [{ slug, state, message }] }`.
- `Load(string path, DateTimeOffset now) : (TranslationQueue Queue, string? Note)` applies the restore rules:
  `Running` → `Waiting` and the queue paused; a `startAt` already past → cleared and the queue paused; a `startAt`
  still ahead → kept; `Failed` stays `Failed`. A missing file is an empty queue. An unreadable file is renamed to
  `queue.json.bad`, the queue starts empty and `Note` says so (logged as a warning).

### Core: yield in `TranslationRun`

`ExecuteAsync(RunPlan plan, IProgress<RunProgress>? progress, CancellationToken ct, CancellationToken yieldAt =
default)`. Before a chunk that is **not** in the store yet is sent to the model, a requested `yieldAt` throws
`RunYieldedException` (derives from `OperationCanceledException`). Chunks already translated are kept, the chunk
before it is complete, no output is written. `yieldAt` is never passed to the HTTP call, so a running request is
never cut. Trials and retranslates get `default`.

### App: `JobService`

`JobService` keeps one `TranslationQueue` (loaded with `QueueFile.Load` in the constructor, saved after every
change, all under `_lock`) and at most one **pending interactive job** (trial or retranslate).

Public API (replaces `Start(slug, at)` and `Cancel()`):

```csharp
QueueAddResult AddToQueue(string slug);                  // drift checked here: SettingsDriftException at the button
void Schedule(string slug, DateTimeOffset at);           // AddToQueue + queue.Schedule(at)
void RemoveFromQueue(string slug);                       // the running book: stopped, removed, queue goes on
void MoveUp(string slug); void MoveDown(string slug); void Retry(string slug);
void ResumeQueue(); void PauseQueue();                   // PauseQueue also pauses the running full run
void StartTrial(...); void RerunTrial(...); void Retranslate(...);  // interactive; refused only while one is pending or running
void Stop();                                             // stops the running trial / retranslate
QueueSnapshot Queue { get; }                             // Entries, Paused, StartAt
bool IsInteractiveBusy { get; }                          // an interactive job runs or is pending
bool NeedsExitConfirmation { get; }                      // a job runs, or a start time waits with waiting entries
```

`Current`, `LastOutcome`, `IsRunning`, `IsBusyWith`, `Changes`, `Drift`, `RestoreSettings`, `ResetRun` keep their
meaning. `JobState.StartAt` and `JobPhase.Waiting` are removed; `JobPhase.Cancelling` becomes `Stopping`; new
`JobPhase.Yielding` ("pauses after this chunk for a trial").

Worker (`ExecuteAsync`): a loop that waits on a wake-up signal (`Channel<bool>` with capacity 1, written on every
queue change and interactive request) or on short naps toward `StartAt` (15 s, as today, so a suspended machine does
not drift). Each turn, under the lock:
1. A pending interactive job → run it (existing `RunAsync` path, kind `Trial` / `Retranslate`).
2. Else `queue.Next(now)`: `Start(slug)` → load the project, read profile and title **now**, run the full job;
   `WaitUntil` → nap; `Idle` → wait for the signal.

Outcome of a full job: success → `Succeeded`; exception → `Failed(slug, message)` (drift at start included);
`RunYieldedException` or a yield during the engine start → `Interrupted(slug, pause: false)`, no `LastOutcome`;
Pause → `Interrupted(slug, pause: true)`, `LastOutcome` "Paused."; Remove → removed, `LastOutcome` "Removed from the
queue.".

Interactive request while a full run runs: the request becomes pending, the full run's yield token is set, the phase
shows `Yielding`. If the full run is still starting the engine, the engine start is cancelled at once (nothing has
been translated yet). If it is writing the output, the interactive job waits for the book to finish.

Sleep blocker: held while a job runs (as today) and while `StartAt` waits with at least one waiting entry.

`ProjectService.Delete` calls `JobService.Forget(slug)`, which removes a non-running entry; the running project is
still refused by `IsBusyWith`. `UnfinishedRuns()` leaves out slugs that are in the queue.

### App: UI

- **Dashboard / `QueuePanel`** (under `JobPanel`): one row per entry, title (from the project; "missing project"
  if gone), state, message for failed rows; buttons ↑, ↓, Remove; Retry on failed rows. Above the list: "Resume
  queue" when paused, "Start now" while a start time waits (= `ResumeQueue`), "Pause queue" while running or
  waiting, and "Start the queue at [time]". Empty queue: "The queue is empty." The unfinished-run cards' "Resume"
  becomes "Add to queue". Engine Start / Stop are disabled only while a job runs (`IsRunning`).
- **Run tab**: "Add to queue" (replaces "Start now"; starts at once when the queue is idle and not paused) and
  "Schedule" with the time input, offered only when no job of the queue runs; the current start time, if any, is
  shown next to it. A queued book shows "In the queue, position N of M" (or "failed: message") and Remove.
  Restore / Reset run are disabled by `IsBusyWith(slug)` instead of `IsRunning`.
- **Trial tab, Review tab**: disabled by `IsInteractiveBusy` instead of `IsRunning`.
- **`JobPanel`**: full run → "Pause" (text: "Finished chunks are kept; the queue pauses. Resume it on the
  Dashboard."), trial / retranslate → "Stop". `Yielding` and the queue's start time ("Queue starts at ddd HH:mm")
  are shown.
- **Tray exit**: `TrayIcon` receives `() => jobs.NeedsExitConfirmation`; the message names the case ("A job is
  running" / "The queue waits to start at 23:00").

### Tray tooltip (dependency on the App icon feature)

The App icon feature (`.doc/26-12-07 App icon/`) will compose the tray tooltip in a pure Core function from the job
state, refreshed through `JobService.Changes`. This feature adds the queue to that state through
`JobService.Queue` (waiting count, paused, start time); `Changes` already fires on every queue change. Whichever
feature lands second extends the function, for example "Translating X · 12/240 · 2 waiting", "Queue paused · 3
waiting", "Queue starts 23:00 · 3 waiting". Neither feature waits for the other.

### SOLID notes

`TranslationQueue` has one reason to change (ordering rules) and no dependencies; `QueueFile` owns the file format;
`JobService` stays the only orchestrator (engine, sleep, gate, yield). The UI talks to `JobService` only.

## 4. Edge Cases & Risks

- **Concurrency.** Queue mutations, the pending interactive job and `_current` change under `_lock`; the worker is
  the only one that starts jobs. Saving happens under the lock (a small file); a failed save is logged and does not
  stop the job.
- **Yield vs. Pause.** Pause keeps today's Cancel behaviour (the chunk in progress is lost, its temp file is removed
  by `CleanupTemp` on the next run). Yield waits for the chunk: a long chunk can make the trial wait a minute or two;
  `Yielding` tells the user.
- **Engine reloads.** A trial with another profile than the full run reloads the engine twice (there and back).
  Accepted; `StartingEngine` is shown.
- **Settings saved during a yield.** While the full run steps aside, `IsBusyWith` is false for its project, so the
  Source tab can save it. The drift check at restart then fails the book (shown in its row) instead of mixing two
  translations. Accepted.
- **Retranslate on the yielded book.** Allowed: its run is not running; the chunk file is replaced before the run
  continues.
- **Project gone.** A project deleted outside the app fails its entry at start ("There is no project …").
- **Restart.** A queue interrupted while running is restored paused; a start time still ahead is kept and the
  queue starts by itself (the user asked for that time); a start time that passed while the app was off pauses the
  queue (no late, surprising start). Exit asks for confirmation also when a start time waits.
- **Corrupt `queue.json`.** Renamed to `queue.json.bad`, empty queue, warning in the log.
- **MSIX redirection.** As with the logs (issue "App logs split between two folders"), an instance started from
  inside the Claude desktop app reads and writes a different `queue.json`. Not fixed here.
- **Sleep.** The blocker is held during the wait for a start time; a closed laptop lid can still suspend the
  machine (unchanged note on the Run tab).
- **Memory / leaks.** One `CancellationTokenSource` per running job and one for its yield, disposed when the job
  ends; the wake-up channel holds at most one item. No per-entry timers.
- **`LastOutcome`.** Only the last finished job; earlier successes of a night are in the log only. Failures stay
  visible in the queue rows.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (agreed 2026-12-07). Rule descriptions below approved by the user on 2026-12-07, together
with the spec and the button names ("Pause" for a full run, "Stop" for a trial / retranslate).
New area `Queue`, new feature file `Queue.feature`; its steps are new vocabulary (no queue steps exist yet), except
the run steps reused for `Queue.Yield` ("a book of N chunks", "the model was asked N times").

**`Queue.Order` (new):** Waiting books start one at a time in list order; ↑ and ↓ swap a book with its neighbour; a
book is in the queue at most once.

**`Queue.Failure` (new):** A book that fails stays in the list as failed with its message and is skipped; Retry,
or adding it again, puts it back at the end as waiting.

**`Queue.Pause` (new):** Pausing the running book puts it back at the head and pauses the queue until it is
resumed; removing the running book goes on with the next one; a queue without waiting books is never paused.

**`Queue.Yield` (new):** A full run asked to step aside stops before its next untranslated chunk, keeping every
finished chunk and writing no output, and its book is the next to continue, without pausing the queue.

**`Queue.Schedule` (new):** A queue with a start time starts its first waiting book at that time; a new time
replaces the old one, and setting a time ends a pause.

**`Queue.Restore` (new):** A saved queue is loaded paused if a book was running, keeps a start time that is still
ahead, pauses when its start time passed while the app was off, and keeps failed books failed.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Queue.Order` | New | empty; add "dune", "hobbit" → next starts "dune" | — | `Queue.feature` |
| | | "dune" succeeded → next starts "hobbit"; "hobbit" succeeded → idle, queue empty | — | |
| | | "dune", "hobbit", "emma"; "emma" moved up → order "dune", "emma", "hobbit" | — | |
| | | "dune", "hobbit"; "dune" moved up → order unchanged | — | |
| | | "dune" waiting; add "dune" → already queued, one entry | — | |
| | | "dune" running, "hobbit" waiting → next is idle (one at a time) | — | |
| `Queue.Failure` | New | "dune" running, "hobbit" waiting; "dune" fails "The engine did not start." → "dune" failed with that message, next starts "hobbit" | — | `Queue.feature` |
| | | "dune" failed, "hobbit" waiting; retry "dune" → order "hobbit", "dune", both waiting | — | |
| | | "dune" failed; add "dune" → retried, "dune" waiting | — | |
| | | only "dune", failed → idle, not paused | — | |
| `Queue.Pause` | New | "dune" running, "hobbit" waiting; "dune" paused → "dune" waiting at the head, queue paused, next is idle | — | `Queue.feature` |
| | | paused with "dune", "hobbit" waiting; resumed → next starts "dune" | — | |
| | | "dune" running, "hobbit" waiting; "dune" removed → next starts "hobbit", not paused | — | |
| | | paused with "dune" waiting; "dune" removed → not paused; add "emma" → next starts "emma" | — | |
| `Queue.Yield` | New | a book of 3 chunks; a yield is asked while chunk 2 is translated → chunks 1 and 2 exist, the model was asked 2 times, no output file | — | `Queue.feature` |
| | | a book of 3 chunks; a yield is asked before the run → the model was asked 0 times | — | |
| | | "dune" running, "hobbit" waiting; "dune" interrupted by a yield → next starts "dune", not paused | — | |
| `Queue.Schedule` | New | "dune" waiting; start at "2026-12-07 23:00"; now "21:30" → waits until 23:00 | — | `Queue.feature` |
| | | same; now "23:00" → next starts "dune", no start time left | — | |
| | | start at 23:00; start at "2026-12-08 01:00" → waits until 01:00 on 2026-12-08 | — | |
| | | paused with "dune" waiting; start at 23:00 → not paused, waits until 23:00 | — | |
| `Queue.Restore` | New | saved "dune" running, "hobbit" waiting → loaded "dune" waiting first, "hobbit" waiting, paused | — | `Queue.feature` |
| | | saved start "2026-12-07 23:00", "dune" waiting; loaded at "2026-12-07 20:00" → waits until 23:00, not paused | — | |
| | | same file loaded at "2026-12-08 08:00" → no start time, paused | — | |
| | | saved "dune" failed "No profile x." → "dune" failed with "No profile x." | — | |
| | | no file → empty queue; unreadable file → empty queue, file kept as "queue.json.bad", a note | — | |

`Run.ScheduledStart` is unchanged: the Run tab still computes the time with `RunScheduler.NextStart`.

Not covered by scenarios (App, no seam in the Core-only Specs project): the `JobService` worker (wake-up, yield
wiring, engine start cancelled by a yield, sleep blocker, saving), `ProjectService.Delete` removing the entry,
`UnfinishedRuns` filter, all UI, the tray exit confirmation. Checked by hand in Phase 3 (fake model, `"fakeModel":
true`):
- add three books, reorder, remove one; the third starts after the second without a click;
- start a trial during a full run: the full run finishes its chunk, the trial runs, the full run continues; the same
  with "Translate again" on the yielded book;
- a trial while the full run is still starting the engine (real engine, needs the model): the start is dropped;
- Pause, then Resume queue; Stop on a trial: the queue goes on;
- a book with drifted settings in the queue: it fails in its row, the next one starts;
- "Schedule" a time a few minutes ahead, exit and restart before it: the queue starts on time; exit and restart
  after it: the queue is paused;
- exit from the tray while a start time waits: confirmation shown;
- delete a queued project: its row disappears.

## 6. Diagrams

Worker loop of `JobService`:

```plantuml
@startuml
start
repeat
  if (interactive job pending?) then (yes)
    :run trial / retranslate;
    :LastOutcome;
  else (no)
    switch (queue.Next(now))
    case (Start(slug))
      :load project, profile, title now;
      :run full job with a yield token;
      if (result?) then (success)
        :Succeeded(slug);
      elseif (yielded) then
        :Interrupted(slug, pause: false);
      elseif (paused) then
        :Interrupted(slug, pause: true);
      else (failed)
        :Failed(slug, message);
      endif
    case (WaitUntil(at))
      :nap up to 15 s (sleep blocked);
    case (Idle)
      :wait for the wake-up signal;
    endswitch
  endif
  :save queue.json, notify Changes;
repeat while (app running?)
stop
@enduml
```

A trial asked for during a full run (yield):

```plantuml
@startuml
actor User
participant "Trial tab" as Trial
participant JobService
participant TranslationRun as Run
participant TranslationQueue as Queue

User -> Trial : Run trial
Trial -> JobService : StartTrial(slug, profile, n)
JobService -> JobService : pending = trial, set yield token
JobService --> Trial : accepted (phase Yielding)
Run -> Run : finishes the current chunk
Run --> JobService : RunYieldedException
JobService -> Queue : Interrupted(book, pause: false)
JobService -> Run : ExecuteAsync(trial plan)
Run --> JobService : trial result
JobService -> Queue : Next(now)
Queue --> JobService : Start(book)
JobService -> Run : ExecuteAsync(book plan, yield token)
note right : continues after its saved chunks
@enduml
```

States of a queue entry:

```plantuml
@startuml
[*] --> Waiting : Add
Waiting --> Running : Next (head, not paused, start time reached)
Running --> [*] : Succeeded / Remove
Running --> Waiting : Interrupted (yield or Pause, moved to the head)
Running --> Failed : Failed(message)
Failed --> Waiting : Retry / Add again (at the end)
Waiting --> [*] : Remove / project deleted
Failed --> [*] : Remove / project deleted
@enduml
```
