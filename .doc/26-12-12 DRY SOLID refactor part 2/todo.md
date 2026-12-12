# Todo — DRY SOLID refactor, part 2

Source: `spec.md` (Phase 1 and 1b applied; `spec-review.md` SR1–SR10 are already in the spec). The Phase 4–6 findings of
part 1 that this feature takes up are in `001 DRY SOLID refactor part 2.md` "Decisions"; nothing else is open.

Rules for every task:

- `dotnet build BookTranslator.slnx` (the App is not built by `dotnet test`) and `dotnet test BookTranslator.slnx` are
  green before a task is checked.
- A task that touches a `.feature` file also regenerates the overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`)
  and keeps the `Meta` scenarios green.
- Refactor tasks are cut and paste plus the named change; no behaviour edits. The existing scenarios are the net.
- Every new example is turned red once by hand (change the expected value or the code, run, restore); the done note says
  how. A new step phrase gets a reason in the done note.
- A filter that selects nothing only prints "No test matches": check that the count is not 0.
- Order: small production DRY (A), test groundwork (B), new safety-net scenarios before the big cuts (C), then the cuts (D).

## Before Phase 3 (gate, not a task)

- [x] Part 1 is committed (preferably merged, PR 26). This feature builds on its code, which is uncommitted now.
- [x] Branch `feature/dry-solid-part-2`, draft PR, and the marker `.version/pr-<N>` (goes in with task 1).

## A. Small production DRY

- [x] 1. **F4/DS11.** `ProfileStore.Clone` uses `this.Existing(id)` instead of its own `ArgumentException`; the
  `ProfileStoreGuards` doc comment becomes "The one 'not found' refusal of the profile store." (`review.md` R1 of part 1).
  Add the `.version/pr-<N>` marker. Q1 stays as recommended: the texts are not aligned.
  **Verification:** build and suite green; `Jobs.Refusals` still asserts "There is no profile nope."; `Clone` no longer
  throws `ArgumentException` (grep). No scenario (spec §5, "Accepted without a scenario").
  **Done:** `Clone` uses `Existing`; suite 961/961 green. The App build goes to a separate `--artifacts-path`: the running app locks `bin`.
- [x] 2. **D5.** `NumberedLines.TryParse(response, count, out lines, out error)`: catches exactly
  `NumberedLinesException or EmptyResponseException`, `error` is the `Message`. Use it in `CheckEdit`, `CheckLine`
  (both calls), `RepairAsync` and `StoredBatches`; messages unchanged. `StringTableSource.cs:484` and
  `StringTableSteps.cs:259` stay as they are. `NumberedLines.Format` stays outside `TryParse`.
  Rules: `StringTable.LineEdit`, `StringTable.Repair`, `StringTable.StoredCheck`, `StringTable.ReviewSave`.
  **Verification:** `--filter "Description=StringTable"` green, count not 0; `Parse` has only the intended callers left
  (grep: line 484 and the step); the two bad-answer messages are still asserted by existing scenarios.
  **Done:** `TryParse` used at the 4 sites; only `StringTableSource.cs` batch translation and `StringTableSteps` still call `Parse`. Suite 961, StringTable 276 green.
- [x] 3. **D1.** `RunManifest.SetWarning(IDictionary<string,string>, ChunkId, string?)` and
  `SetWarning(ProjectPaths, ChunkId, string?)` (load, no run → nothing, set, save). `TranslationRun.ExecuteAsync` uses the
  dictionary overload; `RetranslateAsync` (not a trial), `RepairAsync` and `TranslationSources.Store` use the paths
  overload. The private `TranslationRun.SetWarning` is deleted.
  **Verification:** `--filter "Description=Run"` and `--filter "Description=StringTable"` green, count not 0; grep finds
  one `SetWarning` implementation family, all in `RunManifest`.
  **Done:** Both overloads in `RunManifest`; suite 961, Run 40 and StringTable 276 green.
- [x] 4. **DS4.** `GlossaryFile.Read(ProjectPaths)` (null when missing) and `Write(ProjectPaths, string)` in
  `Translation/GlossaryFile.cs`. `RunPlan.ReadGlossary` is deleted; `TranslationRun` (3 calls), `RunSettings.Drift` (no
  throwaway `RunPlan`), `RunSettings.Restore`, `ProjectService.SaveGlossary` and `ReadGlossary` (`?? ""`) use it.
  Rule: `Run.SettingsDrift`.
  **Verification:** `--filter "Description=Run"` and `--filter "Description=Projects"` green, count not 0; the glossary
  file name occurs once in `src` (grep); `GlossaryTab.razor` untouched.
  **Done:** `GlossaryFile` added, `RunPlan.ReadGlossary` gone; the file name `glossary.txt` occurs once (`ProjectPaths`). Suite 961, Run 40, Projects 102 green.
- [x] 5. **DS5.** Private `LoadSource(TranslationProject)` and `LoadSource(string slug)` in `ProjectService`. By project:
  `AnalyzeAsync`, `ReviewAsync`, `CheckLinesAsync` (keeps its `as ILineRepairer` cast and message), `TrialsAsync`,
  `RebuildOutputAsync` (passes `store.Load(slug) ?? project`, comment kept). By slug: `SaveLineAsync`, `SaveTranslation`.
  **Verification:** `--filter "Description=Projects"` and `--filter "Description=StringTable"` green, count not 0; the
  load-and-create-source pair occurs once in `ProjectService` (grep).
  **Done:** Two private `LoadSource` overloads; `TranslationSources.Load` occurs once in `ProjectService`. Suite 961, Projects 102 and StringTable 276 green.

## B. Test groundwork

- [x] 6. **T5.** `JobService.ExitQuestion` formats the start time with `TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone)`.
  `JobSteps` sets `_clock.SetLocalTimeZone(TimeZoneInfo.Utc)` once, explicitly. The scenario in `Jobs.feature` asserts the
  literal "The queue waits to start at Mon 14:00. Exit anyway?" through the existing `the exit question is {}`; the step
  `the exit question announces the start time {}` is deleted. Rule: `Jobs.ExitQuestion`. Razor pages untouched.
  **Verification:** `--filter "Description=Jobs"` green, count not 0; red once by changing the literal to "Tue 14:00";
  the deleted phrase no longer occurs in `src`/`tests` (grep).
  **Done:** `ExitQuestion` converts with `_time.LocalTimeZone`; red once with "Tue 14:00"; old phrase gone. Suite 961 green.
- [x] 7. **T8.** `RunContext` gets a constant (`DefaultProfileId`) used by both the `Profile` id and the `Project`
  initializer (`ProfileId = DefaultProfileId`). `DriftSteps.Stored()` and `JobSteps.Start()` save `context.Project` as it
  is; `JobSteps.Start()` also saves `_second` as it is. No substitution of `ProfileId` remains in the steps.
  **Verification:** `--filter "Description=Jobs"` and `--filter "Description=Run"` green, count not 0; grep
  `ProfileId = context.Profile.Id` finds nothing; red once by pointing the initializer at another id (the job scenarios
  then fail with "There is no profile ...").
  **Done:** `RunContext.DefaultProfileId`; no substitution left; red once with another id ("There is no profile other-id."). Suite 961 green.
- [x] 8. **Test DRY 1.** `RunContext.StoreProject()` stores the scenario's project under its folder name, writes the
  glossary and returns the `FileProjectStore` over the parent of `Paths.Root`. `JobSteps.Start` and `DriftSteps.Stored`
  use it; `MetadataSteps` too if it stores the same way (decided here, written in the done note).
  **Verification:** `--filter "Description=Jobs"`, `Run` and `Metadata`-related features green, count not 0; the three
  copies of the store/glossary code are gone (grep).
  **Done:** `RunContext.StoreProject()` used by Jobs, Drift and Metadata steps (it stores the same way). Suite 961, Jobs 27, Run 40 green.
- [x] 9. **Test DRY 2.** `TestStores.Projects(TempFolder, IFolderRecycler? recycler = null, TimeProvider? clock = null)` in
  `tests/BookTranslator.Specs/Steps/TestStores.cs`: the store over `temp.File("projects")`. `ProjectServiceSteps` and
  `SupportingSteps` use the default recycler (over `temp.File("bin")`); `ProjectSteps` passes its own
  `RecordingFolderRecycler` (it asserts on `Recycled`).
  **Verification:** `--filter "Description=Projects"` green, count not 0; the `Recycled` assertion still passes; the
  three inline constructions are gone (grep).
  **Done:** `TestStores.Projects` in `TestStores.cs`; three inline constructions gone. Suite 961 green, `Recycled` assertions pass.
- [x] 10. **T6a.** `Refusal` context (`Exception? Last`, `Attempt(Action, params Type[])`,
  `AttemptAsync(Func<Task>, params Type[])`; records an exception assignable to any of `kinds`, rethrows any other) and
  `RefusalSteps` with the two `Then` bindings `the request is refused with {}` and
  `the request is refused for the changed settings {}`. `JobSteps` records into `Refusal` and its two old bindings are
  removed (moved, not copied). Rules: `Jobs.Refusals` and the other `Jobs` rows that use the phrases.
  **Verification:** `--filter "Description=Jobs"` green, count not 0; each phrase is bound once (grep); red once by
  changing a refusal message in a row.
  **Done:** `Refusal` + `RefusalSteps`; `JobSteps` bindings moved; each phrase bound once; red once with a changed message. Suite 961, Jobs 27 green.
- [x] 11. **T6b.** `ProjectServiceSteps` records into `Refusal` (keeps its own `_saved` flag; the "no refusal" assertion
  reads `Refusal.Last`); `the change is refused with {}` is deleted; the 3 rows in `Projects.feature` (lines 379, 428,
  437) use `the request is refused with {}`. Rules: `Projects.BusyRefusal` and its neighbours.
  **Verification:** `--filter "Description=Projects"` green, count not 0; the deleted phrase no longer occurs (grep);
  red once.
  **Done:** 3 rows renamed; old binding deleted; red once with a changed message. Suite 961, Projects 102 green.
- [x] 12. **T6c.** `EngineServiceSteps` records into `Refusal` (including `WhenTestTranslation`, async);
  `the engine page refuses with {}` is deleted; the 5 rows in `Engine.feature` (lines 233, 238, 243, 248, 252) are
  renamed. The other `_refusal` fields stay (spec §3.8).
  **Verification:** `--filter "Description=Engine"` green, count not 0; the deleted phrase no longer occurs (grep);
  red once.
  **Done:** 5 rows renamed; old binding deleted; red once. Suite 961, Engine 43 green.
- [x] 13. **T7a.** `Jobs.Settle`: the pause and exit scenarios become one outline with `<stop>` ("the user pauses the job
  queue" / "the app exits"), same asserts ("Paused.", entry waiting at the head, queue paused).
  **Verification:** `--filter "Description=Jobs"` green; the scenario count of the feature drops by one and the outline
  has two examples; red once per example.
  **Done:** Outline with two examples; both red once (expected "Stopped."). Jobs 27 test cases, one scenario definition fewer.
- [x] 14. **T7b.** `Jobs.Refusals`: the two drift refusals ("book" is queued / a retranslation of chunk 1 of "book" is
  asked) become one outline with `<request>`, both refused for "GlossarySha256". The repair scenario stays apart (other
  `Given`).
  **Verification:** `--filter "Description=Jobs"` green; two examples; red once per example.
  **Done:** Outline with two examples; red once each.

## C. Safety net before the cuts

- [x] 15. **U1.** `Jobs.StepAside` (Jobs.feature): string table "Das ist ein Test.", `batch 1 is stored as
  "[1] Das ist ein Test."`, a repair of "book" is asked → ends "Fixed 1 chunk: 1 line handled again, 0 still not
  translated."; the engine was started 1 time (mirror of the existing "does not start the engine" scenario).
  **Verification:** the scenario green; red once by changing the expected count to "2 lines"; the neighbouring "Alpha"
  scenario still ends "Nothing to fix.".
  **Done:** Scenario added under `Jobs.StepAside`; red once with "2 lines"; the "Alpha" scenario still ends "Nothing to fix.". Suite 962.
- [x] 16. **Rejected-answer folder.** `Diagnostics.RejectedAnswerFile` (Diagnostics.feature): string table "Alpha",
  "Beta", model answers once "[1] x", "book" queued, full run succeeds → `the rejected answers folder holds
  "book-0001_0001-20261207-120000000-a1.txt"` (existing step, no new phrase). The `JobSteps` clock is the fake `_clock`.
  Q2 settled as recommended (this rule).
  **Verification:** the scenario green; red once by changing the attempt to `a2`; the example is placed under the rule
  without changing its wording.
  **Done:** Example added under the rule, wording unchanged (Q2: this rule); red once with `a2`. Suite 963.
- [x] 17. **Held engine start.** `FakeLlamaServerHost.HoldFirstStart`: the first `StartAsync` counts the start, waits
  until its token is cancelled, then throws `OperationCanceledException`; later starts as today. New steps in `JobSteps`:
  `the first engine start waits until it is cancelled` and `the engine is starting` (waits for `_host.Starts == 1`, not for
  the phase). Scenario under `Jobs.StepAside`: book of 3 chunks, first start held, queued, engine starting, a trial of 1
  asked → "Done: trial 1/3."; the full run succeeds; engine started 2 times; model asked 4 times.
  **Verification:** the scenario green without hanging for the 10 s timeout; red once by letting the held start return
  normally (the job then fails with "The engine did not start"); the done note gives the reasons for the two phrases.
  **Done:** `HoldFirstStart` + two steps (no existing step holds the start; "the engine is starting" waits for the host, because the phase is `StartingEngine` before `StartAsync`). Red once by letting the held start return ("The engine did not start."). Suite 964.

## D. The cuts

- [x] 18. **D6.** `ProgressMeter(TimeProvider)` with `Add(int units, TimeSpan elapsed)` and `Estimate(int unitsLeft)`;
  created per run, not in DI. `ExecuteAsync` adds words, `RepairAsync` adds asked lines (also 0 for a chunk with
  nothing asked). Same division as today (`TimeSpan / int * int`); the title step stays before the timer. The tokens per
  second fallback stays.
  Rule: `Run.RemainingTime`.
  **Verification:** `--filter "Description=Run"` and `--filter "Description=StringTable"` green, count not 0 (the
  "title proposal does not count" and "chunk already on disk" scenarios included); both inline ETA computations are gone
  (grep).
  **Done:** `ProgressMeter` added; both inline estimates gone. Suite 964, Run 40, StringTable 276 green.
- [x] 19. **S2.** `TranslationRun.ExecuteAsync` is cut into private steps (prepare store, propose title, advance
  manifest, report progress, finish); the loop state lives in a private nested class. Order of the side effects exactly as
  in spec §3.2 (yield check, title, model call, manifest save then report, output before `Finished`). No new public type.
  **Verification:** build and suite green; `--filter "Description=Run"` and `Jobs` green, count not 0; `ExecuteAsync`
  no longer holds the loop state locals (read, written in the done note); the step names are listed there.
  **Done:** Steps `PrepareStore`, `ProposeTitleOnceAsync`, `AdvanceManifest`, `ProgressOf`, `Finish`; loop state in the private nested `RunState` (`ExecuteAsync` keeps only the chunk list and the remaining words). Order unchanged; suite 964.
- [x] 20. **DS2a.** `RunSettings.EnsureNoDrift(string slug)` (throws `SettingsDriftException`) replaces the private method
  of `JobService`; `RunSettings` becomes a DI singleton (`Program.cs`) and `JobService` receives it instead of creating it.
  `JobSteps` passes one instance to the service.
  **Verification:** build (App included) and suite green; `--filter "Description=Jobs"` and `Run` green; no
  `new RunSettings` left in `src` (grep).
  **Done:** `RunSettings.EnsureNoDrift`, DI singleton, injected into `JobService`; no `new RunSettings` in `src`. App build (separate artifacts path) and suite 964 green.
- [x] 21. **DS2b.** `JobRunner` and the public `JobRequest` record in `Core/Jobs/JobRunner.cs`. `JobRunner.RunAsync` takes
  everything spec §3.1 lists (sleep block, project load, plan, drift check, `JobGate.Enter`, engine decision,
  `EnsureEngineAsync` with the yield, retry notes, rejected-answer saving, restart once, the four messages, title note,
  `OutputLog.Write`). `JobService` keeps the queue, the catch blocks, `Settle`, the exit and the button-time checks and
  calls the runner; its constructor drops `ILlamaServerHost`, `TranslationRun` and `JobGate`. `Program.cs` registers
  `JobRunner`. `JobSteps` builds `RunSettings` + `JobRunner` with the fake `_clock`.
  **Verification:** build (App included) and suite green; every `Jobs.*` scenario green, count not 0, no scenario edited
  to fit; `JobService.cs` no longer contains the execution block (grep `EnsureEngineAsync`); the restart-once condition,
  `plan with { FromScratch = false }` and the yield during the start are compared line by line with the old code (done
  note).
  **Done:** `JobRunner`/`JobRequest` in `JobRunner.cs`; `JobService` has no `EnsureEngineAsync`. Diffed the moved block against the old one: only the signature, `Load`/`Profile` inlined, the `phase` callback and the `progress` creation moved to the caller differ, so the restart-once condition, `FromScratch = false` and the yield during start are unchanged. No scenario edited for it; suite 964. `JobService` also dropped its now-unused `_options` field.

## E. Finish

- [x] 22. Regenerate `.doc/rules-overview.md`; `Meta` green. Full `dotnet build BookTranslator.slnx` and
  `dotnet test BookTranslator.slnx` green; note the suite's scenario count before and after in the done note.
  **Verification:** `git diff --stat` shows only the files of spec §2 (plus the overview, the marker and this file).
  **Done:** Overview regenerated, `Meta` green; suite 961 → 964 test cases; App build 0 warnings, 0 errors (separate `--artifacts-path`). Changed files are those of spec §2 plus the overview, the marker and this file.

## Follow-ups of Phases 4–6

Source: `review.md` (R1, R2), `test-quality.md` (TQ1–TQ3, TQ-C1–C3), `dry-solid.md` (DS10, DS12–DS15, §5 backlog).
The rules at the top apply. Order: step-code fixes (F), new examples (G), production (H), finish (I).

### Before task 23 (gate, not a task)

- [x] The work of tasks 1–22 and the three Phase 4–6 files are committed (message approved by the user).

### F. Step-code fixes

- [x] 23. **TQ3.** `Refusal.Attempt` and `AttemptAsync` set `Last = null` before the request.
  **Verification:** suite green with no scenario edited.
  **Done:** `Last = null` in both; suite 964 green, no scenario edited.
- [x] 24. **TQ1 + TQ2.** `JobSteps.WhenEngineStarting` loses `Jobs.Should().NotBeNull();` (the preceding step has already
  started the service; if `Jobs` turns out to be needed to start it, keep the access without the assertion). The zone
  comment in `JobSteps.Start()` becomes "the exit question's start time and the rejected answers' file names are written
  in this zone".
  **Verification:** `--filter "Description=Jobs"` and `--filter "Description=Diagnostics"` green, count not 0.
  **Done:** Assertion removed, zone comment updated; Jobs 29 and Diagnostics 8 test cases green.

### G. New examples

- [x] 25. **TQ-C2.** `Jobs.Settle` (Jobs.feature): `the first engine start waits until it is cancelled`, `"book" is queued`,
  `the engine is starting`, `the user pauses the job queue` → ends "Paused.", entry waiting at the head, queue paused.
  Existing steps only.
  **Verification:** the scenario green; red once (expect "Stopped.").
  **Done:** Scenario added under `Jobs.Settle`, existing steps only; red once with "Stopped.".
- [x] 26. **TQ-C3.** `StringTable.LineEdit` (StringTable.feature): the batch is stored with a missing line, a line of it is
  saved → refused with the `NumberedLines` message, the stored batch unchanged. Existing steps only.
  **Verification:** the scenario green; red once by changing the expected text; the refusal comes from the first
  `TryParse` in `CheckLine` (checked once by breaking that branch).
  **Done:** Scenario added under `StringTable.LineEdit`; red once with "missing 3", and once with the first `TryParse` branch of `CheckLine` changed.
- [x] 27. **TQ-C1.** `StringTable.LineEdit`: a line saved through `ProjectService.SaveLineAsync` on an idle string-table
  project changes the batch in the project's folder. One new `When` step over `context.StoreProject()` (reason in the done
  note: no step reaches `ProjectService.LoadSource`).
  **Verification:** the scenario green; red once. If the string-table context cannot be loaded by `ProjectService`
  without new test plumbing beyond that step, stop and report (the fallback is "accept with a reason" in `review.md`).
  **Done:** New step `line {int} of batch {int} is saved on the project page as {}`: no step reached `ProjectService.LoadSource` with a string table. No extra plumbing beyond the step. Red once; overview regenerated, suite 967.

### H. Production (no behaviour change; the existing scenarios are the net)

- [x] 28. **R1 + DS15.** `ExecuteAsync`: `OpenManifest` stays where it is, in a local; `RunState` is built after
  `remainingWords`, so `Started` is taken where it was before the split. The tokens-per-second fallback moves from
  `ProgressOf` into `RunState`. One comment on `RunState.Warnings`: the manifest's own dictionary, saved with every
  `Manifest` replacement.
  **Verification:** `--filter "Description=Run"` green, count not 0; suite green.
  **Done:** `manifest` is a local, `RunState` is built after `remainingWords`; the fallback is `RunState.Speed`, `Tokens` and `Started` are private fields. Suite 967, Run 40 green.
- [x] 29. **R2 + DS10.** The `JobOptions` comment becomes "What the job service and its runner need of the app's settings
  and folders."; `EngineService.cs` loses `using BookTranslator.Core.Projects;`.
  **Verification:** build and suite green.
  **Done:** Both changed; App build 0 warnings, 0 errors, suite 967 green.
- [x] 30. **DS12.** `JobRunner.RunAsync` dispatches by `job.Kind` only; `Retranslate` without a `Chunk` throws
  `InvalidOperationException("A retranslation names its chunk.")`; `Full` and `Trial` go to `ExecuteAsync`.
  **Verification:** `--filter "Description=Jobs"` green, count not 0; `job.Chunk is` no longer in `JobRunner.cs`.
  **Done:** Dispatch by `job.Kind` only; a retranslation without a chunk throws. Jobs 30 green.
- [x] 31. **DS13.** `RunManifest.WarningOf(IReadOnlyDictionary<string,string>, ChunkId)` and
  `WarningsOf(ProjectPaths)` (empty without a run); used by the reads in `ProjectService`, `StringTableSource`,
  `TranslationRun` and `TranslationSource`.
  **Verification:** `--filter "Description=Run"`, `StringTable` and `Projects` green, count not 0; grep finds no
  `Warnings.GetValueOrDefault` / `warnings.GetValueOrDefault` outside `RunManifest.cs`.
  **Done:** `WarningOf` and `WarningsOf` in `RunManifest`; no `GetValueOrDefault` on the warnings left in `src` outside it (the test steps keep their own reads). Run 40, StringTable 278, Projects 102 green.
- [x] 32. **DS14.** `StringTableSource.TextsOf(ChunkId)` for `CheckEdit`, `CheckLine` and `RepairAsync`; the nested
  translator keeps its own list unless sharing the lookup is shorter.
  **Verification:** `--filter "Description=StringTable"` green, count not 0; `_batches[` with `Index - 1` occurs once (grep).
  **Done:** `TextsOf` used by `CheckEdit`, `CheckLine` and `RepairAsync`; the nested translator is unchanged. StringTable 278 green.

### I. Finish

- [x] 33. **Backlog.** One `.doc/plans-issues.md` entry per parked item: DS1, DS6 + S4, D2, D3, S3, S6, S7, and the queue
  and engine coverage rows of part 1, each pointing at the feature folder that holds the evidence.
  **Verification:** every ID above occurs in `plans-issues.md`.
  **Done:** Eight entries under "Issues": DS1, DS6 + S4, D2, D3, S3, S6, S7 and one for the queue and engine coverage rows (the rejected folder and the held engine start are closed by this feature).
- [x] 34. Regenerate `.doc/rules-overview.md`; `Meta` green; full build and test green; suite count before and after in the
  done note.
  **Verification:** `git diff --stat` shows only the files named by tasks 23–33, plus the overview and this file.
  **Done:** Overview regenerated, `Meta` green; suite 964 → 967 test cases; App build 0 warnings, 0 errors (separate `--artifacts-path`). Changed files are those of tasks 23-33 plus the overview and this file.
- [x] 35. **Manual check (user).** Close the running app, build in place, start it once, open a project (the DI
  registrations of `RunSettings` and `JobRunner`).
  **Verification:** the app starts and the Run tab opens.
  **Done:** Confirmed by the user.
