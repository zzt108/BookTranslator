# Todo — App service logic to Core (DRY SOLID refactor, part 1)

Every task: `dotnet build BookTranslator.slnx` (the App is not built by `dotnet test`) and `dotnet test BookTranslator.slnx`
green before it is checked. Moves are cut and paste plus namespace; no logic edits beyond the task's text.

- [ ] 1. Core helpers: move `ChangeNotifier`, `Plural`, `JobGate` to Core (`BookTranslator.Core`, `BookTranslator.Core.Jobs`);
  add `SyncProgress<T>` and replace the private `Report` classes of `JobService` and `EngineService`; explicit
  `Microsoft.Extensions.Logging.Abstractions` reference in Core; fix App usings. Add the `.version/pr-<N>` marker.
  **Verification:** build and full suite green; `src/BookTranslator.App/Services` no longer holds these three files.
- [ ] 2. `StoreGuards` (`IProjectStore.Existing`, `IProfileStore.Existing`) and `OutputLog.Write`; use them in
  `JobService`, `ProjectService`, `EngineService` and `FileProjectStore`; "There is no project" becomes
  "Project not found: {slug}".
  **Verification:** build and suite green; `grep "There is no project"` finds nothing in `src`.
- [ ] 3. `RunSettings` (`Drift`, `Restore`, `Reset`) in Core; `JobService` delegates and keeps only the busy check;
  `DriftSteps` calls `RunSettings` instead of composing drift and restore (rule `Run.SettingsDrift`, `Run.feature`).
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Run"` green, count not 0.
- [ ] 4. `IProjectJobs` with the `EnsureIdle` extension; `JobService` implements it; `ProjectService` takes
  `IProjectJobs` and uses the extension (one place for "A job is running for this project.").
  **Verification:** build and suite green; the message string occurs once in `src`.
- [ ] 5. Move `ProjectService` and its records to `src/BookTranslator.Core/Projects/ProjectService.cs`; update
  `Program.cs`, `_Imports.razor` and the Razor files that fail to compile.
  **Verification:** build (App included) and suite green.
- [ ] 6. `ProjectSteps` upload steps call `ProjectService.UploadAsync` instead of copying its flow (rule
  `Projects.Duplicate`, `Projects.feature`; no wording change).
  **Verification:** `--filter "Description=Projects"` green, count not 0.
- [ ] 7. Scenarios for `Projects.BusyRefusal` and `Projects.SettingsLimits` in `Projects.feature` (new `Rule:` blocks
  with the approved wording); `FakeProjectJobs` in `Fakes.cs`; `ProjectServiceSteps.cs`.
  **Verification:** the new scenarios green; overview regenerated; `Meta` green.
- [ ] 8. Move `JobService` to `src/BookTranslator.Core/Jobs/JobService.cs`: `RunAsync(CancellationToken)` instead of
  `ExecuteAsync`, `ILlamaServerHost` instead of `EngineService`, `JobOptions` instead of `SettingsStore` and `AppPaths`;
  new `JobWorker : BackgroundService` in App; DI in `Program.cs`.
  **Verification:** build (App included) and suite green.
- [ ] 9. Job test harness: `FakeLlamaServerHost`, `NoSleepBlocker` in `Fakes.cs`; `JobSteps.cs` starts `RunAsync` on a
  background task and stops it in `[AfterScenario]`; waits with a 10 s timeout, no sleeps. First scenario:
  `Jobs.Settle` "a full run that succeeds leaves its entry done" in new `Jobs.feature`.
  **Verification:** the scenario green 5 runs in a row (`--filter "Description=Jobs"`).
- [ ] 10. `Jobs.Settle` remaining examples (failure, pause while translating, pause while the output is written,
  remove, exit). **Verification:** green 5 runs in a row.
- [ ] 11. `Jobs.StepAside` examples. **Verification:** green 5 runs in a row.
- [ ] 12. `Jobs.Refusals` examples. **Verification:** green.
- [ ] 13. `Jobs.EngineRestart` examples. **Verification:** green 5 runs in a row.
- [ ] 14. `Jobs.ExitQuestion` examples (culture `en-US`, expected text built from the same local time).
  **Verification:** green.
- [ ] 15. Move `EngineService` to `src/BookTranslator.Core/Engine/EngineService.cs` (`Func<string> modelsRoot`,
  injected `TimeProvider`); DI in `Program.cs`.
  **Verification:** build (App included) and suite green.
- [ ] 16. `Engine.Activity` scenarios in `Engine.feature` (`FakeGpuQuery`, `StubHttp`, `EngineServiceSteps.cs`).
  **Verification:** green; overview regenerated.
- [ ] 17. Clean-up check: `src/BookTranslator.App/Services` holds only `JobWorker`, `MonitorService`,
  `DebugLlmClient`; no step definition copies App glue (`grep "The way .*Service"` in Steps finds nothing); overview
  current. **Verification:** full build and suite green; `Meta` green.
- [ ] 18. Manual check in the app (FakeModel on): Dashboard, add a book to the queue, pause and resume, a trial while
  the full run runs, Review tab Save refused while busy, Setup page start/stop engine, exit question from the tray.
  **Verification:** each step behaves as before the move; noted in this file.
