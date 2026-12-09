# Test quality — Queue retry bug (Phase 5)

Reviewed 2026-12-09 on branch `bug/queue-retry` (PR #14): `git diff main` for `tests/` and `.doc/rules-overview.md`,
read against `spec.md` §5, `review.md` and `QueueSteps.cs`. Only failing checklist items are recorded
(`process.md` §5). No code was changed.

## 1. Summary & Verdict

Five scenarios under `Queue.Failure` were touched: three changed, one added to the rule's examples, one unchanged.
Four of them can fail for the bug they guard (a retry that moves the book to the end). **One cannot** (T1): "Retrying
a waiting book changes nothing" retries the last book of the list, so a move-to-end would still pass.

**Verdict: one fix recommended before the commit (T1), one optional scenario (T2).** The overview is current.

## 2. Scenarios in the diff

| Scenario | Can it fail? (checklist 1) | Result |
|---|---|---|
| A failed book is skipped (unchanged) | yes | ok |
| A retried book waits again in its place | yes: remove + append gives `hobbit, dune` | ok |
| A retried book in the middle keeps its slot | yes: remove + append gives `dune, emma, hobbit` | ok |
| Adding a failed book again retries it | yes: same list check | ok (T3) |
| Retrying a waiting book changes nothing | **no** for move-to-end | T1 |
| A queue of failed books has nothing to start (unchanged) | yes | ok |

## 3. Findings

| ID | Severity | Item | Finding | Proposal |
|---|---|---|---|---|
| T1 | [HIGH] | 1 Can it fail?, 3 Name matches assertion | "Retrying a waiting book changes nothing" retries `"hobbit"`, which is already last and already `Waiting` with `(null)`. Move-to-end (the original bug) leaves `dune, hobbit` unchanged, and replacing a `Waiting` entry with a new `Waiting` one is invisible. So the scenario passes whatever `Retry` does to a non-failed entry, except removing it or throwing. The `State != Failed` guard in `TranslationQueue.Retry` is not exercised at all. | Make the entry observable. Either retry the first book: `a queue with "dune", "hobbit"` / `When "dune" is retried` / `Then the queue lists "dune", "hobbit"` (a move-to-end now gives `hobbit, dune`); or, better, test the guard: `Given the queue has started "dune"` / `When "dune" is retried` / `Then "dune" is Running with (null)` (without the guard it would turn `Waiting`). Existing vocabulary suffices (`the queue has started`, `is <State> with <message>`). Spec §5 example 5 has the same weakness, so the example wording needs the user's approval: propose retrying `"dune"`, the first book. |
| T2 | [LOW] | 1 Can it fail? | Paused-queue edge case (spec §4, `review.md` F2) still has no scenario. `Retry` does not touch `Paused`, so the risk is a future regression. | Optional: `a queue with "dune", "hobbit"` / `"dune" has failed` / `the queue is paused` / `"dune" is retried` / list unchanged, `"dune" is Waiting with (null)`. Check first that `Pause()` with only one waiting book leaves `Paused` true (it does: `hobbit` is waiting). |
| T3 | [LOW] | 3 Name matches assertion | "Adding a failed book again retries it" now also asserts the list order, so the title no longer says all it checks. | Optional rename: "Adding a failed book again retries it in its place". Rule titles and IDs stay; only the scenario title changes. |

## 4. Vocabulary, silent-green risks, declarative steps

- **Vocabulary (10):** no new step phrase; the diff uses `is retried`, `has failed`, `is added to the queue`,
  `the queue lists`, `is <State> with <message>`, `the next step starts`, `the add result is`. Matches spec §2.
- **Silent-green cells (11):** text cells are quoted, null is `(null)`. `"X" has failed` uses the fixed message
  "It broke."; the `(null)` assertions therefore really prove the message was cleared (a retry that kept the message
  would fail). No culture or date input in these scenarios.
- **Declarative steps (12):** scenarios read as behaviour. Rule wording ("makes it waiting again where it stands")
  and scenarios agree, apart from T1 whose title promises more than it proves.
- **Model shortcut (info):** `"dune" has failed` is applied to a book that was never started (the real flow fails a
  running one). `TranslationQueue.Failed` accepts it and it is the pre-existing step, so no action.
- **Order inside a scenario (info):** `the next step starts` calls `Next()`, which may change the queue. It is the
  last `Then` in "A retried book waits again in its place", after the state checks, so it is correct there.

## 5. Overview check

`.doc/rules-overview.md` matches the diff: `Queue.Failure` shows the agreed wording and 6 scenarios / 6 cases
(4 before + 2 new); the other rules are unchanged. `Meta` scenarios were green in `review.md` (453 passed).

## 6. Not covered, by design

`JobService.Retry` calling `EnsureQueueable` (App project, no scenarios): see `review.md` F1 and the manual check
(todo task 8). Not repeated here.
