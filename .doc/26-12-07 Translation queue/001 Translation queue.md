# Translation queue (2026-12-07)

Original request: queueing book translations, so several books can be lined up and translated one after another
without the user starting each one by hand.

See also the *Ideas* entry "Translation queue: several books translated one after another" in
`.doc/plans-issues.md`.

## Current state (analysed 2026-12-07)

- `src/BookTranslator.App/Services/JobService.cs` documents "Runs at most one job". It has an unbounded
  `Channel` between `Enqueue` and the `ExecuteAsync` worker, but `Enqueue` throws "A job is already running."
  while `_current` is set, so the channel holds at most one job. `_current`, `_cancel` and `_finished` describe that
  single job.
- Job kinds: `Full` (Run tab, Dashboard Resume), `Trial` (Trial tab Run trial / Re-run from scratch),
  `Retranslate` (Review tab Translate again). All start buttons are disabled while `Jobs.IsRunning`.
- Scheduled start (`Run.ScheduledStart`, `RunScheduler.NextStart`): the job is enqueued at once with `StartAt`, sits
  in `JobPhase.Waiting` and naps until the time, holding the sleep blocker. Meanwhile it is the current job, so
  nothing else can start.
- `IsBusyWith(slug)` compares the current job's slug only; it guards project delete, settings restore, reset,
  rebuild, chunk save.
- `Cancel()` cancels the current job only. `LastOutcome` keeps the last finished job (one), shown by `JobPanel`.
- Settings drift is checked at enqueue for `Retranslate` and again at run time for `Full` and `Retranslate`.
- The project's `ProfileId` is captured when the job is enqueued (`Job.ProfileId`); the title too.
- Engine: stays loaded after a job. `EnsureEngineAsync` restarts it only when the next job's profile does not
  match the ready server. One automatic restart per job when the engine fails mid-run.
- Exit (tray): asks for confirmation when a job runs, then `CancelAndWaitAsync` and stops the engine. Nothing is
  persisted about the job itself; the run manifest and chunk files are, so after a restart the Dashboard lists
  unfinished full runs with a "Resume" button. A scheduled, not yet started run is forgotten.
- Tray tooltip: the "App icon" feature (`.doc/26-12-07 App icon/`) will show the job state through
  `JobService.Changes`, composed by a pure Core function; it will need the queue too.

## Agreed in Phase 1 (2026-12-07)

1. Only full runs wait in the queue. A trial or a "Translate again" is short and interactive: it is never queued.
   When a full run is translating, it waits for the current chunk to finish (the chunk is not lost), the full run
   pauses, the trial / retranslate runs, then the same book continues and the queue goes on.
2. The queue (full runs only) is saved to disk. After a restart it is restored paused; "Resume queue" continues it.
3. A failed book does not stop the queue: its row shows the error and the next book starts. Cancel stops the
   current job and pauses the queue; the cancelled book stays at the head of the queue. Each waiting entry has a
   "Remove" button.
4. The queue is shown on the Dashboard under the Job panel: each row has title, state (waiting / failed with its
   message), ↑, ↓ and Remove (no drag and drop). The Run tab's "Start now" becomes "Add to queue" (starts at once
   when the queue is empty and not paused); a queued book shows "In the queue, position N" and Remove there. The
   Dashboard's unfinished-run "Resume" becomes "Add to queue". A book cannot be in the queue twice.
5. The start time belongs to the queue, not to an entry: "Start the queue at [time]" on the Dashboard; the Run tab's
   Schedule adds the book and sets that time. `Run.ScheduledStart` / `RunScheduler.NextStart` stay as they are.
   While the queue waits for its time, nothing is busy: trials can run. Sleep stays blocked while a start time waits.
6. A queued (not running) project stays editable and deletable. An entry holds the slug only; profile and title are
   read when it starts. Drift is checked when the book is added (error at the button) and again at start (counts as
   a failure, the queue goes on). Deleting a project removes its entry. `IsBusyWith` keeps meaning "running now".
7. A book that finished successfully leaves the queue; the Dashboard's "Last job" card stays as it is. A failed book
   stays as "failed" with its message, the queue skips it; its row has "Retry" (waiting again, at the end) and
   "Remove". Adding a failed book again is a Retry, not a duplicate.
8. `queue.json` next to `settings.json` (app data root), written with `AtomicFile` on every change: paused flag,
   start time, entries (slug, state, message). The list logic is a pure Core class `TranslationQueue`; `JobService`
   orchestrates.
9. Tray tooltip: the queue exposes a snapshot (waiting count, paused, start time) through `JobService.Changes`; the
   text is composed by the App icon feature's Core function, extended by whichever feature lands second.
10. Example Mapping: yes, rules in a new `Queue.feature`.

Review of the decisions (agreed 2026-12-07):

- A. A start time not yet reached survives a restart and the queue starts by itself then. Only a queue interrupted
  while running is restored paused; a start time that passed while the app was off pauses the queue (no late start).
- B. Stopping a trial or retranslate stops only that job; the queue continues. Only pausing a full run pauses the
  queue.
- C. A full run yields between chunks and before / during the engine start; while it writes the output, the trial
  waits for the book's end.
- Remove on the running book: stops it and removes it; the queue goes on.
- Schedule while the queue runs: only "Add to queue" is offered. A new time replaces an old one; the old one is shown.
- With no waiting entry the queue is never paused.
- The Dashboard's unfinished-run list leaves out books already in the queue.
- Exit from the tray asks for confirmation also when the queue waits for a start time.
- Trial and Translate again stay enabled while a full run runs; disabled only while a trial / retranslate runs.
  Restore / Reset run are disabled only for the project that runs (`IsBusyWith`). Engine Start / Stop are enabled
  while the queue waits for its time.
- `JobPhase.Waiting` goes away; the job panel shows "Queue starts at HH:mm" instead.
- The Cancel button is renamed (user, 2026-12-07): "Pause" for a full run (same function: chunks kept, queue
  paused); proposed "Stop" for a trial or retranslate, which cannot be resumed by the queue.
