# Todo — Queue retry bug

Spec: `spec.md`. Example Mapping: rule `Queue.Failure` (changed), feature file
`tests/BookTranslator.Specs/Features/Queue.feature`.

- [x] 1. Add the `.version/pr-<N>` marker created in Phase 2 to the first implementation commit.
  **Verification:** `git status` lists `.version/pr-<N>`; `dotnet build BookTranslator.slnx` shows feature number `<N>`
  in the version.
- [x] 2. `Queue.feature`, `Rule: Queue.Failure`: replace the description with the agreed wording (spec §5); rewrite
  "A retried book goes to the end" as "A retried book waits again in its place" (example 2); add example 3 (a middle
  book retried keeps its slot), extend "Adding a failed book again retries it" with the list check (example 4), add
  example 5 (retrying a waiting book changes nothing). Existing step vocabulary only. Rule `Queue.Failure`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Queue"` runs a non-zero count; the
  scenarios of examples 2, 3 and 4 fail (red) against the current `TranslationQueue.Retry`, the others pass.
- [x] 3. `TranslationQueue.Retry`: replace the entry in place with `new QueueEntry(slug, QueueEntryState.Waiting)`
  instead of remove + append; `Add` doc comment "goes to the end as waiting" → "is retried in its place".
  Rule `Queue.Failure`.
  **Verification:** the `Queue` feature filter from task 2 all green.
- [x] 4. `JobService.Retry`: call `EnsureQueueable(slug)` before `Change(queue => queue.Retry(slug))`.
  **Verification:** `dotnet build BookTranslator.slnx` green with 0 new warnings; code review against spec §3 (not
  covered by Specs, see spec §5).
- [x] 5. `QueuePanel.razor`: Retry button tooltip → "Makes the book wait again in its place".
  **Verification:** build green; text present in `QueuePanel.razor`.
- [x] 6. Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  **Verification:** `.doc/rules-overview.md` shows the new `Queue.Failure` wording and scenarios; `Meta` scenarios green.
- [x] 7. Full suite run.
  **Verification:** `dotnet test BookTranslator.slnx` all green.
- [x] 8. Manual check (user), spec §5 steps 1–6: Retry with a deleted profile shows the error and the row stays
  `Failed` in its slot; after restoring the profile, Retry turns the row `Waiting`/`Running` in its slot.
  **Verification:** the user confirms.
  **Skipped (2026-12-09):** a long project is running in the tray app. The user tries it if a defect shows up.
  **Passed (2026-12-09):** done by the user. The first steps did not work (a book without a profile cannot be
  queued; `Clone` gave `-copy-2`, not `-copy`); spec §5 now has the working steps (Schedule, delete, Start now).

## Follow-ups from `test-quality.md` (Phase 5)

- [x] 9. (T1) `Queue.feature`, `Queue.Failure`: make "Retrying a waiting book changes nothing" able to fail. Proposed
  wording, **the user approves it first** (spec §5 example 5 changes too): retry `"dune"`, the first book, so a
  move-to-end shows (`the queue lists "dune", "hobbit"`); and add a scenario "Retrying a running book changes nothing"
  (`the queue has started "dune"`, `"dune" is retried`, `"dune" is Running with (null)`) to exercise the
  `State != Failed` guard. Existing step vocabulary only. Rule `Queue.Failure`.
  **Verification:** `--filter "Description=Queue"` green; temporarily making `Retry` move the entry to the end, or
  dropping the guard, turns the scenario red (show a non-empty `git diff` for the mutation, then revert it).
- [x] 10. (T2) `Queue.feature`, `Queue.Failure`: add "A retried book in a paused queue keeps its slot" (`a queue with
  "dune", "hobbit"`, `"dune" has failed`, `the queue is paused`, `"dune" is retried`, list unchanged, `"dune" is
  Waiting with (null)`, `the queue is paused`). Rule `Queue.Failure`.
  **Verification:** filter from task 9 green.
- [x] 11. (T3) Rename "Adding a failed book again retries it" to "Adding a failed book again retries it in its place".
  **Verification:** filter from task 9 green.
- [x] 12. Regenerate the rules overview (command in task 6) and run the full suite.
  **Verification:** `.doc/rules-overview.md` shows the new `Queue.Failure` scenario count; `dotnet test` all green.

**Done notes (Phase 5 follow-ups):** task 9 mutation check: with remove + append, 5 Queue scenarios went red,
including "Retrying a waiting book changes nothing"; with the `State != Failed` guard removed, "Retrying a running book
changes nothing" went red alone; `Retry` restored afterwards (diff checked). No new step phrase. Specs: 455 passed.
