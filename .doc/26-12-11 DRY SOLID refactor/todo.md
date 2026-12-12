# Todo — App service logic to Core (DRY SOLID refactor, part 1)

Every task: `dotnet build BookTranslator.slnx` (the App is not built by `dotnet test`) and `dotnet test BookTranslator.slnx`
green before it is checked. Moves are cut and paste plus namespace; no logic edits beyond the task's text.

- [x] 1. Core helpers: move `ChangeNotifier`, `Plural`, `JobGate` to Core (`BookTranslator.Core`, `BookTranslator.Core.Jobs`);
  add `SyncProgress<T>` and replace the private `Report` classes of `JobService` and `EngineService`; explicit
  `Microsoft.Extensions.Logging.Abstractions` reference in Core; fix App usings. Add the `.version/pr-<N>` marker.
  **Verification:** build and full suite green; `src/BookTranslator.App/Services` no longer holds these three files.
- [x] 2. `StoreGuards` (`IProjectStore.Existing`, `IProfileStore.Existing`) and `OutputLog.Write`; use them in
  `JobService`, `ProjectService`, `EngineService` and `FileProjectStore`; "There is no project" becomes
  "Project not found: {slug}".
  **Verification:** build and suite green; `grep "There is no project"` finds nothing in `src`.
- [x] 3. `RunSettings` (`Drift`, `Restore`, `Reset`) in Core; `JobService` delegates and keeps only the busy check;
  `DriftSteps` calls `RunSettings` instead of composing drift and restore (rule `Run.SettingsDrift`, `Run.feature`).
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Run"` green, count not 0.
- [x] 4. `IProjectJobs` with the `EnsureIdle` extension; `JobService` implements it; `ProjectService` takes
  `IProjectJobs` and uses the extension (one place for "A job is running for this project.").
  **Verification:** build and suite green; the message string occurs once in `src`.
- [x] 5. Move `ProjectService` and its records to `src/BookTranslator.Core/Projects/ProjectService.cs`; update
  `Program.cs`, `_Imports.razor` and the Razor files that fail to compile.
  **Verification:** build (App included) and suite green.
- [x] 6. `ProjectSteps` upload steps call `ProjectService.UploadAsync` instead of copying its flow (rule
  `Projects.Duplicate`, `Projects.feature`; no wording change).
  **Verification:** `--filter "Description=Projects"` green, count not 0.
- [x] 7. Scenarios for `Projects.BusyRefusal` and `Projects.SettingsLimits` in `Projects.feature` (new `Rule:` blocks
  with the approved wording); `FakeProjectJobs` in `Fakes.cs`; `ProjectServiceSteps.cs`.
  **Verification:** the new scenarios green; overview regenerated; `Meta` green.
  **Done note (reasons for the new step phrases, 2026-12-12):** `a job runs for the project {}` marks the project busy
  in `FakeProjectJobs`; `a job is running` (`HealthSteps`) sets a flag of the health probe, another state. `the change
  is refused with {}` / `the change is saved` read the refusal of `ProjectServiceSteps`; `the refusal reads {}`
  (`StringTableSteps`) reads the bad-answer state of that class. Each phrase is bound to its own class's state, which is
  why reuse was not free; a shared `Refusal` context is in part 2.
- [x] 8. Move `JobService` to `src/BookTranslator.Core/Jobs/JobService.cs`: `RunAsync(CancellationToken)` instead of
  `ExecuteAsync`, `ILlamaServerHost` instead of `EngineService`, `JobOptions` instead of `SettingsStore` and `AppPaths`;
  new `JobWorker : BackgroundService` in App; DI in `Program.cs`.
  **Verification:** build (App included) and suite green.
- [x] 9. Job test harness: `FakeLlamaServerHost`, `NoSleepBlocker` in `Fakes.cs`; `JobSteps.cs` starts `RunAsync` on a
  background task and stops it in `[AfterScenario]`; waits with a 10 s timeout, no sleeps. First scenario:
  `Jobs.Settle` "a full run that succeeds leaves its entry done" in new `Jobs.feature`.
  **Verification:** the scenario green 5 runs in a row (`--filter "Description=Jobs"`).
  **Done note (reasons for the new step phrases, 2026-12-12):** the queue, held request and engine-start phrases
  (`{} is queued`, `the model holds request {int} until it is released`, `request {int} is under way`, `the held
  request is released`, `the engine was started {int} time(s)`, `the full run of {} succeeds and its entry is done`)
  belong to the new job area and have no near-synonym. `the request is refused with {}` reads the refusal of
  `JobSteps` (`InvalidOperationException` or `SettingsDriftException`); `the refusal reads {}` (`StringTableSteps`)
  reads another class's state. The first drift phrase, `the request is refused naming {}`, was replaced in task 22 by
  `the request is refused for the changed settings {}` (exact compare); it stays separate from `the run is refused
  because {} changed` (`RunSteps`), which reads a `TranslationRun` refusal, not a `JobService` one.
- [x] 10. `Jobs.Settle` remaining examples (failure, pause while translating, pause while the output is written,
  remove, exit). **Verification:** green 5 runs in a row.
- [x] 11. `Jobs.StepAside` examples. **Verification:** green 5 runs in a row.
- [x] 12. `Jobs.Refusals` examples. **Verification:** green.
- [x] 13. `Jobs.EngineRestart` examples. **Verification:** green 5 runs in a row.
- [x] 14. `Jobs.ExitQuestion` examples (culture `en-US`, expected text built from the same local time).
  **Verification:** green.
- [x] 15. Move `EngineService` to `src/BookTranslator.Core/Engine/EngineService.cs` (`Func<string> modelsRoot`,
  injected `TimeProvider`); DI in `Program.cs`.
  **Verification:** build (App included) and suite green.
- [x] 16. `Engine.Activity` scenarios in `Engine.feature` (`FakeGpuQuery`, `StubHttp`, `EngineServiceSteps.cs`).
  **Verification:** green; overview regenerated.
  **Done note (reasons for the new step phrases, 2026-12-12):** `the engine page refuses with {}` reads the refusal of
  `EngineServiceSteps`, as `the request is refused with {}` does for `JobSteps`: the state lives in the step class, so
  one shared phrase needs the shared `Refusal` context (part 2). `a job is using the engine` enters the `JobGate` of
  that service (`_insideJob`); `a job is running` (`HealthSteps`) is a flag of the health probe. The activity phrases
  (install, download, plan) have no counterpart: no scenario drove `EngineService` before.
- [x] 17. Clean-up check: `src/BookTranslator.App/Services` holds only `JobWorker`, `MonitorService`,
  `DebugLlmClient`; no step definition copies App glue (`grep "The way .*Service"` in Steps finds nothing); overview
  current. **Verification:** full build and suite green; `Meta` green.
- [x] 18. Manual check in the app (FakeModel on): Dashboard, add a book to the queue, pause and resume, a trial while
  the full run runs, Review tab Save refused while busy, Setup page start/stop engine, exit question from the tray.
  **Verification:** each step behaves as before the move; noted in this file.
  **Done note (2026-12-11, isolated data folder via `BOOKTRANSLATOR_DATA`, FakeModel on, 60-chunk book):** the app boots
  with the new DI wiring (`JobWorker`, `JobOptions`, `IProjectJobs`, `EngineService` factory), no warning or error in
  its log. Dashboard live progress, add to queue, full run 60/60 with output written, Pause (entry waiting, queue
  paused) and Resume (continues at chunk 42), a trial started during the full run (the full run stepped aside at
  chunk 11, the trial ended "Done: trial 3/60.", the full run went on): all as before the move. Review tab: the
  Save button is disabled while the job runs (the page, not the service, stops it; `ReviewTab.razor` is unchanged).
  Setup page renders. **Not checked here:** engine start/stop (no llama-server in the scratch data folder; the
  Engine.Activity rules cover the refusals) and the exit question from the tray (tray icon is not reachable from the
  browser; `Jobs.ExitQuestion` covers the text).


## Follow-ups from Phase 4–6 (`review.md`, `test-quality.md`, `dry-solid.md`)

Same rules as above. Rule wording stays the user's: where a task touches a `Rule:` description, it only adds
examples (or the `@partial` tag with a `Gaps:` line), never rewords. A new step phrase needs a reason in the done note.

- [x] 19. DS3: `EngineOptions(Func<string> ModelsRoot)` record in `Core/Engine`; `EngineService` takes it;
  `Program.cs` registers it and goes back to `AddSingleton<EngineService>()` (the 12-argument factory is deleted);
  `EngineServiceSteps` passes `new EngineOptions(...)`.
  **Verification:** build (App included) and suite green; `Program.cs` has no `EngineService` factory.
- [x] 20. F1: resolve `EngineService` in `Program.cs` before `app.StartAsync()`, with a comment that it must listen to
  the host before the job loop starts.
  **Verification:** build (App included) and suite green; the resolve line is above `StartAsync` (read the file).
- [x] 21. DS8 and DS7: one local `progress` in `JobService.RunAsync` (repair and full run); move
  `IProfileStore.Existing` out of `StoreGuards` to `Core/Engine/ProfileStore.cs` (`ProfileStoreGuards`), fix the
  usings of `EngineService` and `RunSettings`. `ProfileStore.Clone` stays as it is (F4: part 2).
  **Verification:** build and suite green; `--filter "Description=Jobs"` green, count not 0.
- [x] 22. T1: the drift refusals compare `SettingsDriftException.Changed` exactly (`Jobs.Refusals`); drop the step
  `the request is refused naming {}` or make it an exact compare.
  **Verification:** `--filter "Description=Jobs"` green, count not 0; the scenario goes red when the expected list
  is wrong (check once by hand, then revert).
  **Done note (2026-12-12):** step `the request is refused naming {}` replaced by `the request is refused for the changed
  settings {}` (exact compare of `SettingsDriftException.Changed`, same list vocabulary as `the changed settings are {}`;
  a new phrase because `Contain` on the message could not tell a missing field from an extra one). Checked once by hand:
  expecting "Temperature" turned the scenario red; reverted.
- [x] 23. T2, retranslation: example "a retranslation of chunk 1 during a full run ends 'Chunk 1 translated again.'
  and the full run goes on" (`Jobs.StepAside`) and "a retranslation with changed settings is refused"
  (`Jobs.Refusals`, only if not covered yet). **Verification:** green 5 runs in a row (`Description=Jobs`).
- [x] 24. T2, repair: examples "a repair with nothing open ends 'Nothing to fix.' and does not start the engine"
  and "a repair with a changed glossary is refused" (`Jobs.Refusals`). Reuse the queue and held-request steps.
  **Verification:** green 5 runs in a row; note the new line coverage of `Jobs/JobService.cs`.
  **Done note (2026-12-12):** new steps `a repair of {} is asked` and `the repair of {} ends with {}` (the retranslation
  and trial steps' twins for `JobKind.Repair`); the string table project step is reused. Green 5 runs in a row (27
  scenarios). Line coverage of `Jobs/JobService.cs` (cobertura, whole file with its closures and state machines):
  662 of 785 lines, 84.3 %; `JobService` itself 81.5 %.
- [x] 25. T3/F2 and T4/F3: rows for `AddSupportingAsync`, `RemoveSupporting`, `MoveSupporting`, `SaveTranslation`,
  `SaveLineAsync` and the metadata saves in the `Projects.BusyRefusal` outline; "an idle project is deleted and
  forgotten" (`FakeProjectJobs.Forgotten`); `Undo` stays allowed while busy (one example). "The change is saved" reads
  the stored project back and compares `ChunkWords` / `PdfPagesPerChapter`.
  **Verification:** `--filter "Description=Projects"` green, count not 0; a limit row goes red when `Save` drops the
  value (check once by hand, then revert).
  **Done note (2026-12-12):** rows added for the three supporting-source changes, `SaveTranslation`, `SaveLineAsync`,
  `SaveTitleAsync` and `SaveAuthorsAsync`; scenarios "The refused deletion keeps the project in the job queue", "An
  idle project is deleted and forgotten", "A suspect line can still be undone". `the change is saved` now reads the
  stored project back and compares `ChunkWords` and `PdfPagesPerChapter`. Checked once by hand: `Save` storing
  `ChunkWords = 300` turned the 800-word row red ("Expected stored.ChunkWords to be 800, but found 300"); reverted.
  New step phrases (all in `ProjectServiceSteps.cs`, one per service call the rows name; the call needs its own
  arguments, so a shared phrase would hide them): `a supporting source is added to / removed from the project {}`,
  `a supporting source is moved up in the project {}` (not "... of the project {} is moved up": that is ambiguous with
  `QueueSteps` `{} is moved up`), `a translation of the project {} is saved`, `a line of the project {} is saved`,
  `the title / authors of the project {} is / are saved by the project page` (the plain phrase belongs to
  `MetadataSteps`, which calls the store, not the service), `the acceptance of the suspect line {} translated as {} of
  the project {} is undone`, `the project {} is (not) forgotten by the job queue`, `the line {} is not accepted in the
  project {}`. Overview regenerated (the `Meta` scenario went red until then); suite green, 961.
- [x] 26. T9/F5, F6, F7: `Dispose` of the `CancellationTokenSource`, the two `ManualResetEventSlim`s and the
  `HttpClient` in the `[AfterScenario]` hooks; `FakeLlamaServerHost.IsReadyWith` compares the profile; sort the usings
  in `TrayTooltip.cs`, `MonitorService.cs`, `Program.cs`, `ProjectService.cs`.
  **Verification:** build and suite green; `Jobs` filter green 5 runs in a row.
- [x] 27. T6: write the reasons for the new step phrases (table in `test-quality.md` T6) into the done notes of
  tasks 7, 9 and 16. No code change. **Verification:** the three done notes exist.
- [x] 28. Regenerate `.doc/rules-overview.md` (`UPDATE_RULES_OVERVIEW`), `Meta` green. Manual check F8: one engine
  start/stop on the Setup page with a real llama-server; the log shows the `Engine Starting (...)` line of the first
  start; note the result in this file. **Verification:** full build and suite green; the done note says what was seen.
  **Status (2026-12-12):** the first half is done: overview regenerated, `Meta` green, full build 0 warnings and suite
  green (961). **Open: the manual check F8** (a real engine start/stop on the Setup page). It loads a model onto the
  user's GPU from their own data folder (`%LOCALAPPDATA%\BookTranslator`), so it is left to the user; the box stays
  unchecked until the result is noted here.
  **F8 done note (2026-12-12, user-run, `app-20261212.log`):** first start 00:55:06 `Engine Starting`, 00:55:07
  `Loading`, 00:55:12 `Ready` (qwen36-35b-a3b-q6k); `Stopping` 00:58:58, `Stopped` 00:59:01; second start 01:00:12
  `Starting` (the first start's line is there, as the Engine.Activity change intends), `Loading`, 01:00:31 `Ready`.
  No warning or error in the app log; `llama-server-20261212.log` shows the model loaded and a test translation
  answered (task 22, 153 tokens).

### Not in this feature (waits; listed so it is not lost)

- DS1 (`ProjectWriteGate`, behaviour change, new rule e.g. `Projects.OneWriter`) and the Phase 5 `[HIGH]`
  output-lock scenario: own feature, Phase 1 first.
- Part 2 with the parked items: DS2 (`JobRunner`) with D6/S2, DS4, DS5, DS6 with S4, F4 (`ProfileStore.Clone`), T5
  (start-time seam), T7 (merge near-duplicate scenarios), T8, a shared `Refusal` context (T6), test-side DRY, and the
  `[MED]` coverage rows of `test-quality.md` §5 (`Jobs.Resume`, queue start time, rejected folder, engine progress
  throttle, queue file errors).
