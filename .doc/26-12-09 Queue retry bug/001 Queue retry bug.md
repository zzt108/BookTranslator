# 001 — Retry of a failed queue book seems to do nothing, and re-adding it moves it to the end

Source: `.doc/plans-issues.md`, reported 26-12-09 during the Dashboard profile picker Phase 4 review.

## Report

**Actual:** after a full run failed with "Access to the path is denied" (before the atomic write fix, PR #12), the
book's **Retry** button on the Dashboard Queue had no visible effect: the row stayed `Failed` with the red message.
Removing the book and adding it again worked, but put it at the end of the queue.

**Expected:** **Retry** restarts the book in its old place: the entry turns `Waiting` where it stands, no move.
A failed entry already keeps its slot (`TranslationQueue.Failed`), so the old place is usually the first slot that is
not failed; it is the very top only when no failed entries are above it and nothing was moved with ↑/↓. Adding a failed
book again (`TranslationQueue.Add` → `Retry`) should behave the same.

## Analysis before Phase 1 (code reading only)

- `TranslationQueue.Retry` and the `Queue.Failure` scenarios match the current rule wording ("puts it back at the end
  as waiting"), so the position is a rule change (`Queue.Failure`, Example Mapping needed).
- Likely cause of "nothing happens": Retry worked, the job started and failed again at once with the same access
  denied error (the race fixed by PR #12), so the row looked unchanged. Not proven; the failing run's log was not found.
- Weak spot noted: `JobService.Change()` saves `queue.json` before `Wake()`; if the save throws, the worker is not woken.

## Phase 1 findings (26-12-09)

- `JobService.Retry` skips the checks that `AddToQueue` runs at the button (`EnsureQueueable`: project and profile
  exist, no settings drift). Any cause that persists (deleted profile, changed settings, missing project) therefore
  lets the job start, fail within milliseconds with the same message, and the row looks untouched. PR #12 removed one
  such cause; the gap stays for the others.
- `JobService.Save()` already catches `IOException` and `UnauthorizedAccessException` and only logs them, so the
  "save throws before `Wake()`" path needs an exception of another kind. Low risk.

## Decisions

Agreed with the user on 26-12-09:

1. **Position:** Retry (and adding a failed book again) turns the entry `Waiting` where it stands; no move.
   `Queue.Failure` rule changes; Example Mapping: yes.
2. **Visible refusal:** `JobService.Retry` runs the same checks as `AddToQueue` (`EnsureQueueable`), so a lasting
   cause shows in the ErrorBox and the entry stays `Failed`. Showing the failure time in the row (option B) is parked
   in `.doc/plans-issues.md`.
3. **Save before Wake:** no change. `Save()` already swallows the I/O errors; recorded as checked in the spec.
