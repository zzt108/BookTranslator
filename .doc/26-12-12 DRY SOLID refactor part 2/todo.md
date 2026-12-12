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

- [ ] Part 1 is committed (preferably merged, PR 26). This feature builds on its code, which is uncommitted now.
- [ ] Branch `feature/dry-solid-part-2`, draft PR, and the marker `.version/pr-<N>` (goes in with task 1).

## A. Small production DRY

- [ ] 1. **F4/DS11.** `ProfileStore.Clone` uses `this.Existing(id)` instead of its own `ArgumentException`; the
  `ProfileStoreGuards` doc comment becomes "The one 'not found' refusal of the profile store." (`review.md` R1 of part 1).
  Add the `.version/pr-<N>` marker. Q1 stays as recommended: the texts are not aligned.
  **Verification:** build and suite green; `Jobs.Refusals` still asserts "There is no profile nope."; `Clone` no longer
  throws `ArgumentException` (grep). No scenario (spec §5, "Accepted without a scenario").
- [ ] 2. **D5.** `NumberedLines.TryParse(response, count, out lines, out error)`: catches exactly
  `NumberedLinesException or EmptyResponseException`, `error` is the `Message`. Use it in `CheckEdit`, `CheckLine`
  (both calls), `RepairAsync` and `StoredBatches`; messages unchanged. `StringTableSource.cs:484` and
  `StringTableSteps.cs:259` stay as they are. `NumberedLines.Format` stays outside `TryParse`.
  Rules: `StringTable.LineEdit`, `StringTable.Repair`, `StringTable.StoredCheck`, `StringTable.ReviewSave`.
  **Verification:** `--filter "Description=StringTable"` green, count not 0; `Parse` has only the intended callers left
  (grep: line 484 and the step); the two bad-answer messages are still asserted by existing scenarios.
- [ ] 3. **D1.** `RunManifest.SetWarning(IDictionary<string,string>, ChunkId, string?)` and
  `SetWarning(ProjectPaths, ChunkId, string?)` (load, no run → nothing, set, save). `TranslationRun.ExecuteAsync` uses the
  dictionary overload; `RetranslateAsync` (not a trial), `RepairAsync` and `TranslationSources.Store` use the paths
  overload. The private `TranslationRun.SetWarning` is deleted.
  **Verification:** `--filter "Description=Run"` and `--filter "Description=StringTable"` green, count not 0; grep finds
  one `SetWarning` implementation family, all in `RunManifest`.
- [ ] 4. **DS4.** `GlossaryFile.Read(ProjectPaths)` (null when missing) and `Write(ProjectPaths, string)` in
  `Translation/GlossaryFile.cs`. `RunPlan.ReadGlossary` is deleted; `TranslationRun` (3 calls), `RunSettings.Drift` (no
  throwaway `RunPlan`), `RunSettings.Restore`, `ProjectService.SaveGlossary` and `ReadGlossary` (`?? ""`) use it.
  Rule: `Run.SettingsDrift`.
  **Verification:** `--filter "Description=Run"` and `--filter "Description=Projects"` green, count not 0; the glossary
  file name occurs once in `src` (grep); `GlossaryTab.razor` untouched.
- [ ] 5. **DS5.** Private `LoadSource(TranslationProject)` and `LoadSource(string slug)` in `ProjectService`. By project:
  `AnalyzeAsync`, `ReviewAsync`, `CheckLinesAsync` (keeps its `as ILineRepairer` cast and message), `TrialsAsync`,
  `RebuildOutputAsync` (passes `store.Load(slug) ?? project`, comment kept). By slug: `SaveLineAsync`, `SaveTranslation`.
  **Verification:** `--filter "Description=Projects"` and `--filter "Description=StringTable"` green, count not 0; the
  load-and-create-source pair occurs once in `ProjectService` (grep).

## B. Test groundwork

- [ ] 6. **T5.** `JobService.ExitQuestion` formats the start time with `TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone)`.
  `JobSteps` sets `_clock.SetLocalTimeZone(TimeZoneInfo.Utc)` once, explicitly. The scenario in `Jobs.feature` asserts the
  literal "The queue waits to start at Mon 14:00. Exit anyway?" through the existing `the exit question is {}`; the step
  `the exit question announces the start time {}` is deleted. Rule: `Jobs.ExitQuestion`. Razor pages untouched.
  **Verification:** `--filter "Description=Jobs"` green, count not 0; red once by changing the literal to "Tue 14:00";
  the deleted phrase no longer occurs in `src`/`tests` (grep).
- [ ] 7. **T8.** `RunContext` gets a constant (`DefaultProfileId`) used by both the `Profile` id and the `Project`
  initializer (`ProfileId = DefaultProfileId`). `DriftSteps.Stored()` and `JobSteps.Start()` save `context.Project` as it
  is; `JobSteps.Start()` also saves `_second` as it is. No substitution of `ProfileId` remains in the steps.
  **Verification:** `--filter "Description=Jobs"` and `--filter "Description=Run"` green, count not 0; grep
  `ProfileId = context.Profile.Id` finds nothing; red once by pointing the initializer at another id (the job scenarios
  then fail with "There is no profile ...").
- [ ] 8. **Test DRY 1.** `RunContext.StoreProject()` stores the scenario's project under its folder name, writes the
  glossary and returns the `FileProjectStore` over the parent of `Paths.Root`. `JobSteps.Start` and `DriftSteps.Stored`
  use it; `MetadataSteps` too if it stores the same way (decided here, written in the done note).
  **Verification:** `--filter "Description=Jobs"`, `Run` and `Metadata`-related features green, count not 0; the three
  copies of the store/glossary code are gone (grep).
- [ ] 9. **Test DRY 2.** `TestStores.Projects(TempFolder, IFolderRecycler? recycler = null, TimeProvider? clock = null)` in
  `tests/BookTranslator.Specs/Steps/TestStores.cs`: the store over `temp.File("projects")`. `ProjectServiceSteps` and
  `SupportingSteps` use the default recycler (over `temp.File("bin")`); `ProjectSteps` passes its own
  `RecordingFolderRecycler` (it asserts on `Recycled`).
  **Verification:** `--filter "Description=Projects"` green, count not 0; the `Recycled` assertion still passes; the
  three inline constructions are gone (grep).
- [ ] 10. **T6a.** `Refusal` context (`Exception? Last`, `Attempt(Action, params Type[])`,
  `AttemptAsync(Func<Task>, params Type[])`; records an exception assignable to any of `kinds`, rethrows any other) and
  `RefusalSteps` with the two `Then` bindings `the request is refused with {}` and
  `the request is refused for the changed settings {}`. `JobSteps` records into `Refusal` and its two old bindings are
  removed (moved, not copied). Rules: `Jobs.Refusals` and the other `Jobs` rows that use the phrases.
  **Verification:** `--filter "Description=Jobs"` green, count not 0; each phrase is bound once (grep); red once by
  changing a refusal message in a row.
- [ ] 11. **T6b.** `ProjectServiceSteps` records into `Refusal` (keeps its own `_saved` flag; the "no refusal" assertion
  reads `Refusal.Last`); `the change is refused with {}` is deleted; the 3 rows in `Projects.feature` (lines 379, 428,
  437) use `the request is refused with {}`. Rules: `Projects.BusyRefusal` and its neighbours.
  **Verification:** `--filter "Description=Projects"` green, count not 0; the deleted phrase no longer occurs (grep);
  red once.
- [ ] 12. **T6c.** `EngineServiceSteps` records into `Refusal` (including `WhenTestTranslation`, async);
  `the engine page refuses with {}` is deleted; the 5 rows in `Engine.feature` (lines 233, 238, 243, 248, 252) are
  renamed. The other `_refusal` fields stay (spec §3.8).
  **Verification:** `--filter "Description=Engine"` green, count not 0; the deleted phrase no longer occurs (grep);
  red once.
- [ ] 13. **T7a.** `Jobs.Settle`: the pause and exit scenarios become one outline with `<stop>` ("the user pauses the job
  queue" / "the app exits"), same asserts ("Paused.", entry waiting at the head, queue paused).
  **Verification:** `--filter "Description=Jobs"` green; the scenario count of the feature drops by one and the outline
  has two examples; red once per example.
- [ ] 14. **T7b.** `Jobs.Refusals`: the two drift refusals ("book" is queued / a retranslation of chunk 1 of "book" is
  asked) become one outline with `<request>`, both refused for "GlossarySha256". The repair scenario stays apart (other
  `Given`).
  **Verification:** `--filter "Description=Jobs"` green; two examples; red once per example.

## C. Safety net before the cuts

- [ ] 15. **U1.** `Jobs.StepAside` (Jobs.feature): string table "Das ist ein Test.", `batch 1 is stored as
  "[1] Das ist ein Test."`, a repair of "book" is asked → ends "Fixed 1 chunk: 1 line handled again, 0 still not
  translated."; the engine was started 1 time (mirror of the existing "does not start the engine" scenario).
  **Verification:** the scenario green; red once by changing the expected count to "2 lines"; the neighbouring "Alpha"
  scenario still ends "Nothing to fix.".
- [ ] 16. **Rejected-answer folder.** `Diagnostics.RejectedAnswerFile` (Diagnostics.feature): string table "Alpha",
  "Beta", model answers once "[1] x", "book" queued, full run succeeds → `the rejected answers folder holds
  "book-0001_0001-20261207-120000000-a1.txt"` (existing step, no new phrase). The `JobSteps` clock is the fake `_clock`.
  Q2 settled as recommended (this rule).
  **Verification:** the scenario green; red once by changing the attempt to `a2`; the example is placed under the rule
  without changing its wording.
- [ ] 17. **Held engine start.** `FakeLlamaServerHost.HoldFirstStart`: the first `StartAsync` counts the start, waits
  until its token is cancelled, then throws `OperationCanceledException`; later starts as today. New steps in `JobSteps`:
  `the first engine start waits until it is cancelled` and `the engine is starting` (waits for `_host.Starts == 1`, not for
  the phase). Scenario under `Jobs.StepAside`: book of 3 chunks, first start held, queued, engine starting, a trial of 1
  asked → "Done: trial 1/3."; the full run succeeds; engine started 2 times; model asked 4 times.
  **Verification:** the scenario green without hanging for the 10 s timeout; red once by letting the held start return
  normally (the job then fails with "The engine did not start"); the done note gives the reasons for the two phrases.

## D. The cuts

- [ ] 18. **D6.** `ProgressMeter(TimeProvider)` with `Add(int units, TimeSpan elapsed)` and `Estimate(int unitsLeft)`;
  created per run, not in DI. `ExecuteAsync` adds words, `RepairAsync` adds asked lines (also 0 for a chunk with
  nothing asked). Same division as today (`TimeSpan / int * int`); the title step stays before the timer. The tokens per
  second fallback stays.
  Rule: `Run.RemainingTime`.
  **Verification:** `--filter "Description=Run"` and `--filter "Description=StringTable"` green, count not 0 (the
  "title proposal does not count" and "chunk already on disk" scenarios included); both inline ETA computations are gone
  (grep).
- [ ] 19. **S2.** `TranslationRun.ExecuteAsync` is cut into private steps (prepare store, propose title, advance
  manifest, report progress, finish); the loop state lives in a private nested class. Order of the side effects exactly as
  in spec §3.2 (yield check, title, model call, manifest save then report, output before `Finished`). No new public type.
  **Verification:** build and suite green; `--filter "Description=Run"` and `Jobs` green, count not 0; `ExecuteAsync`
  no longer holds the loop state locals (read, written in the done note); the step names are listed there.
- [ ] 20. **DS2a.** `RunSettings.EnsureNoDrift(string slug)` (throws `SettingsDriftException`) replaces the private method
  of `JobService`; `RunSettings` becomes a DI singleton (`Program.cs`) and `JobService` receives it instead of creating it.
  `JobSteps` passes one instance to the service.
  **Verification:** build (App included) and suite green; `--filter "Description=Jobs"` and `Run` green; no
  `new RunSettings` left in `src` (grep).
- [ ] 21. **DS2b.** `JobRunner` and the public `JobRequest` record in `Core/Jobs/JobRunner.cs`. `JobRunner.RunAsync` takes
  everything spec §3.1 lists (sleep block, project load, plan, drift check, `JobGate.Enter`, engine decision,
  `EnsureEngineAsync` with the yield, retry notes, rejected-answer saving, restart once, the four messages, title note,
  `OutputLog.Write`). `JobService` keeps the queue, the catch blocks, `Settle`, the exit and the button-time checks and
  calls the runner; its constructor drops `ILlamaServerHost`, `TranslationRun` and `JobGate`. `Program.cs` registers
  `JobRunner`. `JobSteps` builds `RunSettings` + `JobRunner` with the fake `_clock`.
  **Verification:** build (App included) and suite green; every `Jobs.*` scenario green, count not 0, no scenario edited
  to fit; `JobService.cs` no longer contains the execution block (grep `EnsureEngineAsync`); the restart-once condition,
  `plan with { FromScratch = false }` and the yield during the start are compared line by line with the old code (done
  note).

## E. Finish

- [ ] 22. Regenerate `.doc/rules-overview.md`; `Meta` green. Full `dotnet build BookTranslator.slnx` and
  `dotnet test BookTranslator.slnx` green; note the suite's scenario count before and after in the done note.
  **Verification:** `git diff --stat` shows only the files of spec §2 (plus the overview, the marker and this file).
