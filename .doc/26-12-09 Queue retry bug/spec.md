# Spec — Queue retry bug

## 1. Context & Goal

A failed book in the translation queue has a **Retry** button (Dashboard Queue panel). Two problems were reported
(`001 Queue retry bug.md`):

- Retry moves the book to the end of the queue; the user expects it to stay in its slot.
- Retry sometimes seems to do nothing. `JobService.Retry` runs none of the checks that `AddToQueue` runs at the
  button, so a lasting cause (deleted profile, settings drift, missing project) lets the job start and fail again
  within milliseconds with the same message: the row looks untouched.

Goal:

1. `TranslationQueue.Retry` turns a failed entry `Waiting` in place (message cleared, no move). `TranslationQueue.Add`
   of a failed book goes through `Retry`, so it behaves the same. Rule `Queue.Failure` changes.
2. `JobService.Retry` runs `EnsureQueueable(slug)` before the change, like `AddToQueue`. A refusal throws; the Queue
   panel's `Try` shows the message in its ErrorBox and the entry stays `Failed`.

Out of scope: showing the failure time in the row (parked in `.doc/plans-issues.md`, "A failed queue row does not
show when it failed"); the `Save()` before `Wake()` order in `JobService.Change` (checked, see §4).

## 2. Affected Files

| Path | Change |
|---|---|
| `src/BookTranslator.Core/Translation/TranslationQueue.cs` | `Retry`: replace the entry in place instead of remove + append. `Add` doc comment: "goes to the end" → "is retried in its place". |
| `src/BookTranslator.App/Services/JobService.cs` | `Retry`: call `EnsureQueueable(slug)` before `Change(...)`. |
| `src/BookTranslator.App/Components/Shared/QueuePanel.razor` | Retry button tooltip: "Puts the book back at the end of the queue" → "Makes the book wait again in its place". |
| `tests/BookTranslator.Specs/Features/Queue.feature` | `Rule: Queue.Failure`: new description, scenarios changed and added (§5). |
| `.doc/rules-overview.md` | Regenerated (`UPDATE_RULES_OVERVIEW=1`), never edited by hand. |

No signature changes. Callers of `TranslationQueue.Retry`: `JobService.Retry`, `TranslationQueue.Add`, and the step
`QueueSteps.WhenRetried` (`tests/BookTranslator.Specs/Steps/QueueSteps.cs`); none need a change. No new step phrase is
needed: the scenarios use the existing vocabulary (`is retried`, `has failed`, `is added to the queue`,
`the queue lists`, `is <State> with <message>`, `the next step starts`, `the add result is`).

## 3. Architecture & Data Flow

**Core (`TranslationQueue`, no I/O):**

```csharp
public void Retry(string slug)
{
    var index = IndexOf(slug);
    if (index < 0 || _entries[index].State != QueueEntryState.Failed) return;
    _entries[index] = new QueueEntry(slug, QueueEntryState.Waiting);   // in place, message cleared
}
```

`Next()` already starts the first `Waiting` entry in list order, so a retried entry above other waiting entries runs
before them; while another book runs, it waits until that one ends. `Normalize()` is not needed: an entry turning
`Waiting` never makes a pause invalid, and a paused queue stays paused (the row then shows `Waiting` under "Paused.",
which is a visible change).

**App (`JobService`):**

```csharp
public void Retry(string slug)
{
    EnsureQueueable(slug);                        // throws: no project, no profile, or settings drift
    Change(queue => queue.Retry(slug));
}
```

`EnsureQueueable` is the existing private method used by `AddToQueue` and `Schedule`: it loads the project, resolves its
profile and, unless a job of that book is running, refuses on settings drift (`SettingsDriftException`). It runs
outside the lock, as in `AddToQueue`. A refusal leaves the queue untouched and nothing is saved or woken.

**UI:** unchanged except the tooltip. `QueuePanel` already calls `Try(() => Jobs.Retry(entry.Slug))`;
`LiveComponent.Try` puts `ex.Message` into `Error`, which the panel's `ErrorBox` shows.

SOLID: the position rule stays in the Core queue (single owner of order); the button-time checks stay in `JobService`,
which already owns them for Add and Schedule. No new types.

## 4. Edge Cases & Risks

- **Retry of a non-failed entry** (Waiting, Running) or an unknown slug: `TranslationQueue.Retry` does nothing, as
  today. `JobService.Retry` still runs `EnsureQueueable` first; for an unknown project it throws, which is right (the
  button only exists on a `Failed` row, so this is a double click or a stale page).
- **Double click on Retry:** the second call finds the entry `Waiting` (or `Running`) and changes nothing.
- **Failed entry of a deleted project:** `EnsureQueueable` throws "There is no project X." The user removes the row.
  (`Forget` already removes non-running entries of a deleted project, so this is rare.)
- **Drift check while a trial of the same book runs:** `IsBusyWith` is true, so the drift check is skipped, same as
  `AddToQueue`; the full run checks drift itself when it starts (`RunAsync` → `EnsureNoDrift`).
- **Paused queue:** the entry turns `Waiting` and stays in place; nothing starts until Resume. `Pause()` was a no-op
  when every entry had failed (`Paused` stays false), so retrying then starts the book at once, as before.
- **Start time set:** the entry turns `Waiting`; `Next()` returns `WaitUntil` until the start time. Unchanged.
- **Causes the button cannot check** (engine fails to start, I/O errors during the run): the book can still fail again
  at once with the same message. Covered only by the parked "failure time" idea.
- **`Save()` before `Wake()`** in `JobService.Change`: `Save()` catches `IOException` and
  `UnauthorizedAccessException` and only logs them, so `Wake()` is skipped only for an unexpected exception type, which
  would also surface in the ErrorBox. No change.
- **Saved queues:** `queue.json` format is unchanged; an entry saved as `Failed` loads as `Failed` and retries in
  place. No migration.
- **Concurrency:** `TranslationQueue` is mutated only inside `JobService.Change` under `_lock`, as today.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (the rule changes).

**Rule `Queue.Failure` (changed) — proposed description:**

> A book that fails stays in the list as failed with its message and is skipped; Retry, or adding it again, makes it
> waiting again where it stands.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Queue.Failure` | Changed | 1. "dune", "hobbit"; "dune" started and fails with "The engine did not start." → "dune" Failed with that message; next step starts "hobbit" (unchanged). | — | `Queue.feature` |
| | | 2. "dune", "hobbit"; "dune" has failed; "dune" is retried → list "dune", "hobbit"; "dune" Waiting with (null); next step starts "dune" (replaces "A retried book goes to the end"). | — | |
| | | 3. "dune", "hobbit", "emma"; "hobbit" has failed; "hobbit" is retried → list "dune", "hobbit", "emma"; "hobbit" Waiting with (null). | — | |
| | | 4. "dune", "hobbit"; "dune" has failed; "dune" is added to the queue → add result Retried; list "dune", "hobbit"; "dune" Waiting with (null) (extends "Adding a failed book again retries it"; renamed "… retries it in its place", Phase 5, T3). | — | |
| | | 5. "dune", "hobbit"; "dune" is retried (it is Waiting) → list "dune", "hobbit"; "dune" Waiting with (null). Plus: "dune" started (Running), retried → "dune" Running with (null). (Phase 5, T1: the first book, so a move to the end shows.) | — | |
| | | 6. "dune"; "dune" has failed → next step idle; queue not paused (unchanged). | — | |
| | | 7. "dune", "hobbit"; "dune" has failed; the queue is paused; "dune" is retried → list "dune", "hobbit"; "dune" Waiting with (null); the queue is still paused (Phase 5, T2). | — | |

Draft Gherkin for example 2:

```gherkin
Scenario: A retried book waits again in its place
  Given a queue with "dune", "hobbit"
  And "dune" has failed
  When "dune" is retried
  Then the queue lists "dune", "hobbit"
  And "dune" is Waiting with (null)
  And the next step starts "dune"
```

**Not covered by Specs:** `JobService.Retry` calling `EnsureQueueable`. `JobService` lives in the App project and has
no Reqnroll scenarios (the drift refusal itself is covered by `Run.SettingsDrift` in Core). Verified by build, code
review, and a manual check:

The book must enter the queue with its profile (the Queue and Schedule buttons run `EnsureQueueable` too) and lose it
before it starts; the run checks the profile again at its start (`RunAsync` → `Profile`) and fails. Use a queue with no
other book: the start time belongs to the whole queue.

1. On the Profiles page, **Clone** the built-in profile and pick the copy on the test book's Source tab. Note its id:
   `Clone` adds `-copy`, or `-copy-2`, `-copy-3` … when that id is taken, so it is not always `…-copy`.
2. On the book's Run tab, set a later time ("or at") and press **Schedule** → the book is `Waiting`, nothing starts.
3. On the Profiles page, delete that profile (no backup needed: step 6 brings the same id back).
4. On the Dashboard Queue panel, press **Start now** → the row turns `Failed` with "There is no profile <id>."
5. Press **Retry** → the ErrorBox shows "There is no profile <id>." and the row stays `Failed` in its slot.
6. **Clone** the built-in profile again (same id, as the id is free again), press **Retry** → the row turns `Waiting`
   (then `Running`) in its slot, not at the end. **Remove** stops it if no real run is wanted; translated chunks are
   kept.

Passed 2026-12-09 (user).

Build + full test run green; `Meta` scenarios green after regenerating `.doc/rules-overview.md`.

## 6. Diagrams

Retry at the button:

```plantuml
@startuml
start
:Retry click on a Failed row;
:JobService.Retry(slug);
:EnsureQueueable(slug);
if (project, profile and settings ok?) then (yes)
  :TranslationQueue.Retry(slug) under the lock:
  entry becomes Waiting in its slot, message cleared;
  :Save queue.json;
  :Wake worker and notify UI;
  :worker: Next() starts the first Waiting entry in list order;
else (no)
  :exception message in the Queue panel ErrorBox;
  :entry stays Failed, nothing saved;
endif
stop
@enduml
```

Position before and after (example 3):

```plantuml
@startuml
rectangle "Before Retry" {
  card "1. dune  Waiting" as b1
  card "2. hobbit  Failed" as b2
  card "3. emma  Waiting" as b3
  b1 -[hidden]down- b2
  b2 -[hidden]down- b3
}
rectangle "After Retry of hobbit" {
  card "1. dune  Waiting" as a1
  card "2. hobbit  Waiting" as a2
  card "3. emma  Waiting" as a3
  a1 -[hidden]down- a2
  a2 -[hidden]down- a3
}
b2 -right-> a2 : same slot
@enduml
```
