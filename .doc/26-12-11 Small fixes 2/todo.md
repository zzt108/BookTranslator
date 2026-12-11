# Small fixes 2 — todo (Phase 2)

Spec: `spec.md`. Branch: `feature/small-fixes-2`. Rule: `Run.RemainingTime` (new); `Tray.StatusTooltip` changed.
Every task ends green (`dotnet build BookTranslator.slnx` + `dotnet test BookTranslator.slnx`).

- [x] **1. Version marker.** Create the empty file `.version/pr-<N>` with the draft PR's number.
  **Verification:** the build shows `v<major>.<N>` (rule `Version.Number` stays green).

- [x] **2. Scenarios first: `Run.RemainingTime` (red).** Done note: `RunProgress` got `Finish = null` as a defaulted
  parameter so the scenarios fail on the assertion instead of on compilation; the repair scenario sits in `Run.feature`
  and reuses the string table steps; the step is worded "the finish time after chunk {int} is {int} seconds after the
  chunk was done"; the last-run reports are tracked (`_runFrom`) so a repair after a run is not confused with it. The
  "nothing before the first chunk" scenario is green from the start (the code already reports `null` there). In `Run.feature` add the `Rule: Run.RemainingTime` block from
  `spec.md` §5 and move "The remaining time follows the words that are left" under it from `Run.TrialLimit`. New step
  phrases (reason: new outputs/inputs): "the finish time after chunk {int} is {int} seconds after chunk {int} was done",
  "the title proposal takes {int} seconds", "the first reported progress has no remaining time and no finish time";
  the repair scenario reuses the repair steps if they fit (note it here if not). Regenerate
  `.doc/rules-overview.md`.
  **Verification:** the four scenarios exist and fail for the right reason (no `Finish`, title time counted);
  `Meta` scenarios green. Rule `Run.RemainingTime`, `Run.feature`.

- [x] **3. `RunProgress.Finish` and model-time measurement in a run.** In `TranslationRun`: add
  `DateTimeOffset? Finish` to `RunProgress`; sum the time spent in `TranslateAsync` only, estimate
  `modelTime / translatedWords * remainingWords`, `Finish = time.GetUtcNow() + Remaining`; no estimate before the
  first chunk (`null`, no division by zero).
  **Verification:** scenarios 1, 2 and 4 of `Run.RemainingTime` green; the other `Run.*` and `Tray.*` rules stay green.

- [x] **4. Same for the repair.** `RepairAsync`: time inside `RepairAsync` calls per asked line, `Finish` set.
  **Verification:** scenario 3 of `Run.RemainingTime` green; `StringTable.Repair` scenarios stay green.

- [x] **5. Finish time in the tray tooltip (spec Q3).** Done note: with a finish time the tooltip shows
  `, done ~HH:mm` (or `~yyyy-MM-dd HH:mm` on another day) instead of `~… left`; without one the old text stays. The
  tests do not compile `src/BookTranslator.App`, so `TrayTooltip.cs` is checked by an App build (task 6). New step phrase
  `it will be done at {}`: needed for the new input of `Tray.StatusTooltip` (the finish instant). `TrayStatus` / `TrayTooltip` show `~HH:mm` next to or instead
  of `left`, local time via the injected `TimeProvider`. Add examples to the `Tray.StatusTooltip` table.
  **Verification:** `Tray.StatusTooltip` and `Tray.TooltipLength` green with the longest case (`26 h 5 min`) within the
  length limit. If it does not fit: leave the tooltip as it is, record why in the done note, and drop this task.

- [x] **6. `JobPanel` countdown.** Done note: the App builds (checked with `-o` into the scratchpad, because the running
  `BookTranslator.exe` locks `bin\Debug`); a finish on another day shows `ddd HH:mm` instead of `HH:mm`. `JobPanel.razor`: 1 s `PeriodicTimer` while `Progress.Finish` is set, text
  `ETA <duration> (~HH:mm)`, never below zero, timer cancelled on dispose (as `Logs.razor`).
  **Verification:** build green; by hand: start a trial, the ETA counts down between chunks and shows the finish time
  (manual check, task 9).

- [x] **7. Unsaved Source changes.** Done note: the App builds (scratchpad `-o` build); the marker follows the title,
  languages, chunk size, PDF pages and profile; a Save, or setting the fields back, closes an open question. `SourceTab.razor`: `EventCallback<bool> DirtyChanged`, "Unsaved changes" marker
  next to **Save**, cleared by a successful Save or by setting a field back. `Project.razor`: keeps `_sourceDirty`;
  switching away from the Source tab with a dirty draft asks "Stay / Discard changes".
  **Verification:** build green; by hand: change the chunk size, switch tab → question; Discard drops it, Stay keeps
  it, Save clears the marker (manual check, task 9).

- [x] **8. Backlog.** `.doc/plans-issues.md`: move the ETA and the unsaved-fields issues to Done as one-liners, add the
  manual check to "Waiting for a manual check". The log folder issue stays.
  **Verification:** the file reads correctly; no other entry changed.

- [x] **9. Manual check (user).** SKIPPED by the user on 2026-12-11; the UI parts stay unchecked by hand. Trial with the real model: ETA counts down, finish time plausible, tray tooltip
  shows it; unsaved marker and the tab switch question. Result goes into the backlog line from task 8.
  **Verification:** the user confirms.

## Follow-ups from `review.md` and `test-quality.md` (accepted 2026-12-11)

Task 9 (manual check) stays open; do it after these, on the same build.

- [x] **10. T5: done note of task 5.** Add to task 5's done note that the new step phrase `it will be done at {}` was
  needed for the new input of `Tray.StatusTooltip` (the finish instant). Docs only.
  **Verification:** task 5's done note names the phrase and its reason.

- [x] **11. T4: no estimate when the first chunk is already on disk.** Under `Rule: Run.RemainingTime` in
  `Run.feature`, add the scenario "A chunk already on disk gives no estimate" (`test-quality.md` T4): a book of 3
  chunks, chunk "1" already translated, every request takes 10 seconds, the book is translated; the report after
  chunk 1 has no remaining time and no finish time. Generalise the step "the first reported progress has no remaining
  time and no finish time" to "the report after chunk {int} has no remaining time and no finish time" (reason: the
  same check at another report; it reads the reports of the last run via `ReportAfter`), and rewrite "Nothing is
  estimated before the first chunk is done" to use it with chunk 0. Regenerate `.doc/rules-overview.md`. Done note: green without a production change; 908 tests. Production
  code is expected to need no change (the `translatedWords > 0` guard); if the scenario is red, stop and report.
  **Verification:** both scenarios green, `Run.RemainingTime` shows 5 scenarios in the overview, `Meta` green.
  Rule `Run.RemainingTime`, `Run.feature`.

- [x] **12. F2: the unsaved flag does not survive a change of project.** `Project.razor`: when `Slug` changes in
  `OnParametersSet`, clear `_sourceDirty` and `_pendingTab` (the new project's Source tab starts clean). No automated
  test (Blazor page, no bUnit, as `spec.md` §5).
  Done note: `_loadedSlug` detects the change in `OnParametersSet`; App built via scratchpad `-o`.
  **Verification:** `dotnet build BookTranslator.slnx` green (App included); by hand, folded into task 9: with a dirty
  Source draft on project A, type the URL of project B, switch tab in B → no unsaved-changes question.
