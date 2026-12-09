# Todo — Queue retry bug

Spec: `spec.md`. Example Mapping: rule `Queue.Failure` (changed), feature file
`tests/BookTranslator.Specs/Features/Queue.feature`.

- [ ] 1. Add the `.version/pr-<N>` marker created in Phase 2 to the first implementation commit.
  **Verification:** `git status` lists `.version/pr-<N>`; `dotnet build BookTranslator.slnx` shows feature number `<N>`
  in the version.
- [ ] 2. `Queue.feature`, `Rule: Queue.Failure`: replace the description with the agreed wording (spec §5); rewrite
  "A retried book goes to the end" as "A retried book waits again in its place" (example 2); add example 3 (a middle
  book retried keeps its slot), extend "Adding a failed book again retries it" with the list check (example 4), add
  example 5 (retrying a waiting book changes nothing). Existing step vocabulary only. Rule `Queue.Failure`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Queue"` runs a non-zero count; the
  scenarios of examples 2, 3 and 4 fail (red) against the current `TranslationQueue.Retry`, the others pass.
- [ ] 3. `TranslationQueue.Retry`: replace the entry in place with `new QueueEntry(slug, QueueEntryState.Waiting)`
  instead of remove + append; `Add` doc comment "goes to the end as waiting" → "is retried in its place".
  Rule `Queue.Failure`.
  **Verification:** the `Queue` feature filter from task 2 all green.
- [ ] 4. `JobService.Retry`: call `EnsureQueueable(slug)` before `Change(queue => queue.Retry(slug))`.
  **Verification:** `dotnet build BookTranslator.slnx` green with 0 new warnings; code review against spec §3 (not
  covered by Specs, see spec §5).
- [ ] 5. `QueuePanel.razor`: Retry button tooltip → "Makes the book wait again in its place".
  **Verification:** build green; text present in `QueuePanel.razor`.
- [ ] 6. Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  **Verification:** `.doc/rules-overview.md` shows the new `Queue.Failure` wording and scenarios; `Meta` scenarios green.
- [ ] 7. Full suite run.
  **Verification:** `dotnet test BookTranslator.slnx` all green.
- [ ] 8. Manual check (user), spec §5 steps 1–2: Retry with a deleted profile shows the error and the row stays
  `Failed` in its slot; after restoring the profile, Retry turns the row `Waiting`/`Running` in its slot.
  **Verification:** the user confirms.
