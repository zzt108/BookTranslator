# Review — Queue retry bug (Phase 4)

Reviewed 2026-12-09 on branch `bug/queue-retry` (PR #14), working tree against `main` (nothing committed yet beyond
the Phase 2 docs commit `bc69259`).

## 1. Summary & Verdict

The change is small and matches the spec line for line: `TranslationQueue.Retry` replaces the failed entry in place,
`JobService.Retry` runs `EnsureQueueable` before the change, the Retry tooltip is updated, and rule `Queue.Failure`
has the agreed wording with the scenarios of examples 2–5. No logic errors, no leaks, no new warnings.

**Verdict: ready to commit.** One open item: the manual check (todo task 8) was skipped while a long run is in the
tray app, so `JobService.Retry`'s refusal path is verified by build and code reading only (F1).

> **Round 2 (after the Phase 5 follow-ups, todo tasks 9–12): still ready to commit.** See §6. F2 is resolved, F1 and
> F3 stay open, one new low documentation finding (R1, fixed: spec §5 example 7 added, example 4 title updated, approved by the user).
>
> **Update 2026-12-09:** F1 resolved (manual check passed), F3 resolved (`.version/pr-14` committed in `bc65e36`). No open findings.

Build and tests:

| Check | Result |
|---|---|
| `dotnet build BookTranslator.slnx` | Core and Specs build; **App copy step fails** (MSB3021): the running tray app locks `src/BookTranslator.App/bin/Debug/net10.0-windows/BookTranslator.Core.dll`. Environment, not code. |
| `dotnet build src/BookTranslator.App -o <scratchpad>` | 0 errors, 0 warnings. Product version `1.14` (marker `.version/pr-14` picked up). |
| `dotnet test tests/BookTranslator.Specs` | 453 passed, 0 failed (incl. `Meta` scenarios, so `.doc/rules-overview.md` is current). |
| `--filter "Description=Queue"` | 31 passed. |

## 2. Spec Compliance Checklist

- [x] §2 `TranslationQueue.cs`: `Retry` replaces the entry in place (`_entries[index] = new QueueEntry(slug, Waiting)`),
  message cleared; `Add` doc comment "is retried in its place".
- [x] §2 `JobService.cs`: `Retry` calls `EnsureQueueable(slug)` before `Change(...)`, outside the lock, as `AddToQueue`.
- [x] §2 `QueuePanel.razor`: tooltip "Makes the book wait again in its place".
- [x] §2 `Queue.feature`: rule description is the agreed wording (spec §5).
- [x] §5 example 1 (failed book skipped): unchanged scenario, green.
- [x] §5 example 2: "A retried book waits again in its place", incl. `the next step starts "dune"`.
- [x] §5 example 3: "A retried book in the middle keeps its slot".
- [x] §5 example 4: "Adding a failed book again retries it" extended with the list check.
- [x] §5 example 5: "Retrying a waiting book changes nothing".
- [x] §5 example 6 (queue of failed books has nothing to start): unchanged scenario, green.
- [x] Existing step vocabulary only; no new step phrase.
- [x] `.doc/rules-overview.md` regenerated: `Queue.Failure` 6 scenarios, new wording.
- [x] §4 "Save before Wake": no change, as decided.
- [x] No signature changes; callers (`JobService.Retry`, `TranslationQueue.Add`, `QueueSteps.WhenRetried`) untouched.
- [x] §5 manual check (todo task 8): passed 2026-12-09 with the corrected steps, see F1.
- [x] Backlog: the issue entry points at the feature folder, the "failure time" idea (option B) is parked.

## 3. Findings

| ID | Severity | Finding | Recommendation |
|---|---|---|---|
| F1 | Medium | The refusal path of `JobService.Retry` (`EnsureQueueable` throws → ErrorBox, row stays `Failed`) has no automated test and the manual check was skipped. It is the half of the fix that addresses "Retry does nothing". Code reading confirms it: `EnsureQueueable` throws before `Change`, so nothing is mutated, saved or woken, and `LiveComponent.Try` puts `ex.Message` into `Error`. | Do the manual check (spec §5 steps 1–2) once the long run ends; keep task 8 open in `todo.md` until then, or merge with it listed under "Waiting for a manual check" in `.doc/plans-issues.md`. |
| F2 | Low | The paused-queue edge case (spec §4: retried entry turns `Waiting` in place, nothing starts until Resume) is argued in the spec but has no scenario. `Retry` no longer calls anything that touches `Paused`, so the risk is a future regression, not a current bug. | Optional scenario under `Queue.Failure`: paused queue, failed book retried → Waiting in its slot, next step idle. Existing vocabulary should suffice. |
| F3 | Low | Todo task 1 is checked, but `.version/pr-14` is still untracked; it lands only with the implementation commit. | Include `.version/pr-14` in the commit (it is already in the plan). No code change. |
| F4 | Info | `EnsureQueueable` runs outside `_lock`, so a profile deleted between the check and `Change` is not caught at the button. Same pattern as `AddToQueue` and `Schedule`; the run then fails with the reason, as before. | None; consistent with the existing design. |
| F5 | Info | `EnsureQueueable` also runs when the entry is not `Failed` (double click, stale page), so a drifted book's second click shows a drift error although the queue op would be a no-op. The spec accepts this (§4). | None. |

No memory or concurrency issues: the only state change is one list slot replaced under `_lock`; no new
subscriptions, timers or disposables.

## 4. Recommended Follow-ups

1. F1: the manual check, when the tray app is free.
2. F2: optional paused-queue scenario (could go into the same commit, or into a later test review).
3. Parked, out of scope: "A failed queue row does not show when it failed" (`.doc/plans-issues.md`).

## 5. As-built Diagrams

The as-built flow matches spec §6 with no deviations.

```plantuml
@startuml
start
:Retry click on a Failed row (QueuePanel);
:LiveComponent.Try(() => Jobs.Retry(slug));
:JobService.Retry(slug);
:EnsureQueueable(slug) (outside the lock):
Profile(Load(slug).ProfileId);
if not IsBusyWith(slug): EnsureNoDrift(slug);
if (throws?) then (no)
  :Change: lock { TranslationQueue.Retry(slug); Save() };
  note right
    Retry: entry at the same index
    becomes Waiting, message cleared.
    No-op if not Failed.
  end note
  :Wake();
  :worker: Next() starts the first Waiting entry in list order;
else (yes)
  :Try catches: Error = ex.Message;
  :ErrorBox shows it; entry stays Failed, nothing saved or woken;
endif
stop
@enduml
```

```plantuml
@startuml
rectangle "Before (main)" {
  card "1. dune  Waiting" as m1
  card "2. hobbit  Failed" as m2
  card "3. emma  Waiting" as m3
  m1 -[hidden]down- m2
  m2 -[hidden]down- m3
}
rectangle "Retry on main: remove + append" {
  card "1. dune  Waiting" as o1
  card "2. emma  Waiting" as o2
  card "3. hobbit  Waiting" as o3
  o1 -[hidden]down- o2
  o2 -[hidden]down- o3
}
rectangle "Retry as built: in place" {
  card "1. dune  Waiting" as n1
  card "2. hobbit  Waiting" as n2
  card "3. emma  Waiting" as n3
  n1 -[hidden]down- n2
  n2 -[hidden]down- n3
}
m2 -right-> o3 : old
m2 -right-> n2 : new
@enduml
```

## 6. Round 2 — after the Phase 5 follow-ups

Reviewed 2026-12-09, same branch, working tree against `main`. Scope: todo tasks 9–12 (from `test-quality.md` T1–T3).
Production code is unchanged since round 1 (`TranslationQueue.cs`, `JobService.cs`, `QueuePanel.razor` diff identical);
only `Queue.feature` and the generated overview changed.

### Build and tests

| Check | Result |
|---|---|
| `dotnet test tests/BookTranslator.Specs` | 455 passed, 0 failed (incl. `Meta`; overview current). |
| `dotnet build src/BookTranslator.App -o <scratchpad>` | 0 errors, 0 warnings. |

### Compliance of the follow-ups

- [x] T1 / task 9: "Retrying a waiting book changes nothing" now retries `"dune"`, the first book, so a move-to-end
  would show as `hobbit, dune`. New "Retrying a running book changes nothing" exercises the `State != Failed` guard
  (`"dune" is Running with (null)`). Mutation check recorded in the todo done note.
- [x] T2 / task 10: "A retried book in a paused queue keeps its slot" asserts list order, `Waiting with (null)` and
  that the queue is still paused. Resolves F2.
- [x] T3 / task 11: renamed to "Adding a failed book again retries it in its place".
- [x] Task 12: `.doc/rules-overview.md` shows `Queue.Failure` with 8 scenarios / 8 cases, new wording.
- [x] Existing step vocabulary only (`the queue is paused` and `the queue has started` already existed).

### Findings

| ID | Severity | Finding | Recommendation |
|---|---|---|---|
| F1 | Medium | **Resolved 2026-12-09:** manual check passed (spec §5 steps 1–6, corrected: Schedule, delete the profile, Start now). Was: `JobService.Retry` refusal path has no automated test, manual check (task 8) skipped. | As in round 1: manual check when the tray app is free, or list it under "Waiting for a manual check" in `.doc/plans-issues.md` before the merge. |
| F2 | — | Resolved by task 10. | — |
| F3 | Low | Unchanged: `.version/pr-14` is still untracked. | Include it in the implementation commit. |
| R1 | Low | Spec §5 Example Mapping table lists examples 1–6, but `Queue.Failure` now has 8 scenarios: the paused-queue scenario (task 10) has no example row, and example 4 still names the old scenario title "Adding a failed book again retries it". The feature file is the rule catalog, so nothing is wrong in the tests; the spec is just behind. | Add example 7 (paused queue: "dune", "hobbit"; "dune" has failed; queue paused; "dune" retried → list unchanged, "dune" Waiting with (null), queue still paused) and update the title in example 4. **Fixed 2026-12-09** (user approved): example 7 added, example 4 notes the rename. |

### As-built diagram

The runtime flow is unchanged from §5 (no production change in round 2). The rule's scenario set as built:

```plantuml
@startuml
rectangle "Rule: Queue.Failure (8 scenarios)" {
  card "A failed book is skipped" as s1
  card "A retried book waits again in its place" as s2
  card "A retried book in the middle keeps its slot" as s3
  card "A retried book in a paused queue keeps its slot\n(new, task 10)" as s4
  card "Adding a failed book again retries it in its place\n(renamed, task 11)" as s5
  card "Retrying a waiting book changes nothing\n(first book, task 9)" as s6
  card "Retrying a running book changes nothing\n(new, task 9: guard)" as s7
  card "A queue of failed books has nothing to start" as s8
  s1 -[hidden]down- s2
  s2 -[hidden]down- s3
  s3 -[hidden]down- s4
  s5 -[hidden]down- s6
  s6 -[hidden]down- s7
  s7 -[hidden]down- s8
}
note bottom
  s4 is spec §5 example 7 (added for R1).
end note
@enduml
```
