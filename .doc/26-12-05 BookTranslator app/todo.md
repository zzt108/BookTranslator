# Todo — BookTranslator app

Spec: `spec.md` (approved 2026-12-05). Branch: `feature/booktranslator-app`.
Each task: code → build → tests → `- [x]`. Build: `dotnet build BookTranslator.slnx`. Test:
`dotnet test BookTranslator.slnx`. Scenarios go under their `Rule:` in `tests/BookTranslator.Specs/Features`;
after every task that touches a feature file, regenerate the overview
(`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`)
and keep the `Meta` scenarios green.

## A. Foundation

- [x] **1. Archive the old README, fill in CLAUDE.md.** Move `README.md` to `.doc/archive/README.hu.md`
  (unchanged). In `CLAUDE.md` replace every `TBD`: stack (.NET 10, Blazor Server, Reqnroll + NUnit +
  AwesomeAssertions), projects (`BookTranslator.Core`, `BookTranslator.App`, `BookTranslator.Specs`; no
  installer project), solution `BookTranslator.slnx`, build/test commands, specs path `tests/BookTranslator.Specs/Features`, the rule "the repository root holds no source files
  (code under `src/`, tests under `tests/`)";
  delete the `Mirror:` line unless the user names a mirror path.
  **Verification:** `Select-String -Path CLAUDE.md -Pattern TBD` finds nothing; `.doc/archive/README.hu.md` exists.

- [x] **2. Solution skeleton.** `BookTranslator.slnx`, `Directory.Build.props` (Nullable, ImplicitUsings,
  TreatWarningsAsErrors), `src/BookTranslator.Core` (`net10.0`, PdfPig pinned to the current stable
  version), `src/BookTranslator.App` (`net10.0-windows`, Web SDK, `UseWindowsForms`, empty Blazor Web App
  with interactive server render mode), `tests/BookTranslator.Specs` from the `test-review` template
  (csproj, `reqnroll.json`, `Catalog/`, `Steps/`, `Features/Meta.feature`; `RepoFiles.cs` edited:
  `RootMarker` = `BookTranslator.slnx`, `SpecsProject` = `tests/BookTranslator.Specs`). `.gitignore`: `bin/`,
  `obj/`, `*.feature.cs`, `*.part`, `TestResults/`.
  **Verification:** build green with 0 warnings; `dotnet test tests/BookTranslator.Specs --filter "Description=Meta"`
  green with a non-zero count; `.doc/rules-overview.md` generated.

- [x] **3. Move the book code into Core.** The prototype lives in `.doc/archive/console-prototype/` (the
  repository root holds no source files). `git mv` into `src/BookTranslator.Core/Books/`: `Book.cs` (from
  `Model.cs`), `BookReader.cs`, `Chunker.cs`, `EpubWriter.cs`; new `MarkdownWriter.cs` (the `ToMarkdown` helper
  from `Program.cs`) and `LanguageCodes.cs`; namespace `BookTranslator.Core.Books`; Hungarian messages →
  English. `git rm` `Program.cs`, `Options.cs`, `BookTranslator.csproj`, `glossary.example.txt` from the
  archive (no CLI; still in history). `Prompts.cs` and `LlmClient.cs` stay there until task 8/9.
  **Verification:** build green; the archive folder holds only `Prompts.cs` and `LlmClient.cs`.

## B. Book rules (Core, tested)

- [x] **4. Reading rules.** Feature `Reading.feature` with rules `Reading.EpubParagraphs`,
  `Reading.SpineOrder`, `Reading.PdfParagraphs` and the spec §5 examples. `SpineOrder` builds a small EPUB
  zip in a per-scenario temp folder (step helper, deleted after the scenario). `PdfParagraphs` tests
  `PdfTextToParagraphs` on page text, no PDF file needed.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Reading"` green, count > 0;
  the three rules show ✅ in the overview.

- [x] **5. Chunking rules.** `Chunking.feature`: `Chunking.ParagraphBoundaries`, `Chunking.LongParagraph`
  (Q3 decided: the 900-word sentence stays one chunk). Add `Chunk.IsOversized` (word count > max), used
  later by Review.
  **Verification:** `--filter "Description=Chunking"` green, count > 0; both rules ✅.

- [x] **6. Output rules.** `Output.feature`: `Output.Epub` (mimetype first and stored, escaping, spine and nav
  count), `Output.LanguageCode` (`hu`, `de`, `und`; table of the languages the UI offers).
  **Verification:** `--filter "Description=Output"` green, count > 0; both rules ✅.

- [x] **7. Projects.** `Projects/TranslationProject`, `ProjectPaths` (folder layout of spec §2),
  `ProjectSlug`, `IProjectStore` + `FileProjectStore` (create from an uploaded stream with a sanitized file
  name, load/save `project.json`, list). `Projects.feature`: `Projects.Slug`.
  **Verification:** `--filter "Description=Projects"` green, count > 0; `Projects.Slug` ✅.

## C. Translation (Core, tested)

- [x] **8. Prompts and response handling.** `IPromptStrategy`, `ChatTranslatorPrompt` (from `Prompts.cs`),
  `ResponseCleaner`, paragraph count check (Q4: warning only).
  `git mv` the archived `Prompts.cs` into Core first. `Translation.feature`: `Translation.ResponseCleanup`,
  `Translation.ParagraphCountCheck`, `Translation.PromptStrategy`.
  **Verification:** `--filter "Description=Translation"` green, count > 0; the three rules ✅.

- [x] **9. LLM client and retry.** `ILlmClient`, `LlmClient` (from `LlmClient.cs`: `IHttpClientFactory`,
  cancellation, `timings.predicted_per_second`), `RetryPolicy` (3 attempts, 10 s, `TimeProvider`); `git mv`
  the archived `LlmClient.cs` into Core first. Scenarios for `Translation.Retry` with a fake `ILlmClient` and
  `FakeTimeProvider`.
  **Verification:** `--filter "Description=Translation"` green; `Translation.Retry` ✅;
  `.doc/archive/console-prototype/` no longer exists.

- [x] **10. Chunk store, fingerprint, manifest.** `ChunkStore` (atomic write, `CleanupTemp`), `ChunkId`,
  `RunFingerprint` (+ `Diff`), `RunManifest` (`run.json`), reset-to-archive (Q5). `Run.feature`:
  `Run.SettingsDrift`.
  **Verification:** `--filter "Description=Run"` green, count > 0; `Run.SettingsDrift` ✅.

- [x] **11. Translation run.** `RunPlan`, `RunProgress`, `RunResult`, `TranslationRun.ExecuteAsync` (spec §3.4),
  full and trial mode, output written at the end. Scenarios with a fake `ILlmClient` that records its calls:
  `Run.Resume`, `Run.TrialLimit` (in `Run.feature`), `Translation.PreviousContext` (in `Translation.feature`).
  **Verification:** `--filter "Description=Run|Description=Translation"` green; the three rules ✅.

- [x] **12. Scheduler.** `RunScheduler.NextStart`. `Run.ScheduledStart` with explicit local times.
  **Verification:** `--filter "Description=Run"` green; `Run.ScheduledStart` ✅.

## D. Engine and models (Core, tested)

- [x] **13. Profiles and server arguments.** `ModelProfile` and its records, `BuiltInProfiles` (the
  profile of spec §3.3, verified file names), `IProfileStore` + JSON store under `profiles\`, `ServerArguments`.
  `Engine.feature`: `Engine.ServerArguments`.
  **Verification:** `--filter "Description=Engine"` green, count > 0; `Engine.ServerArguments` ✅.

- [x] **14. Resumable downloader.** `ResumableDownloader` with a stub `HttpMessageHandler` (206, 200-instead-of-206,
  short body, wrong hash), disk-space check. `Models.feature`: `Models.ResumableDownload`.
  **Verification:** `--filter "Description=Models"` green, count > 0; `Models.ResumableDownload` ✅.

- [x] **15. Hugging Face catalog.** `HuggingFaceCatalog`, `ModelFileGroup`, `RemoteFile` (size, SHA-256).
  `Models.CatalogListing` from a recorded tree JSON (trimmed copy of the real response).
  **Verification:** `--filter "Description=Models"` green; `Models.CatalogListing` ✅.

- [x] **16. llama.cpp release and install.** `LlamaReleaseResolver`, `CudaVariantSelector` (Q2: CPU fallback),
  `EngineInstaller` (download both zips, extract via `<build>.tmp` → rename, active build in settings,
  keep the previous build, detect `llama-server.exe` on `PATH`, manual command text).
  `Engine.ReleaseResolution`, `Engine.CudaVariant` with stubbed GitHub responses.
  **Verification:** `--filter "Description=Engine"` green; both rules ✅.

- [x] **17. Failure diagnosis.** `FailureDiagnosis` (OutOfMemory with `--n-cpu-moe` or `-c` suggestion,
  PortInUse, ModelFileInvalid, Unknown). `Engine.FailureDiagnosis`.
  **Verification:** `--filter "Description=Engine"` green; `Engine.FailureDiagnosis` ✅.

- [x] **18. Server host.** `ILlamaServerHost`, `LlamaServerHost` over `IProcessLauncher` and a `/health`
  `HttpClient`: states, log ring buffer (5000 lines) + daily log file, 10-minute load timeout, graceful stop,
  a `Func<bool> isJobRunning` guard for start/stop/switch, port check before start.
  `Engine.HealthStates` with a fake launcher and stub `/health`.
  **Verification:** `--filter "Description=Engine"` green; `Engine.HealthStates` ✅.

- [x] **19. Monitoring parser.** `ResourceSnapshot`, `IResourceProbe`, `IGpuQuery`, `NvidiaSmiParser`.
  `Monitoring.feature`: `Monitoring.NvidiaSmi`.
  **Verification:** `--filter "Description=Monitoring"` green, count > 0; `Monitoring.NvidiaSmi` ✅.

## E. App (manual checks)

Done notes (2026-12-05): task 20 was checked with a throwaway harness outside the repository instead of a debug
button; `powercfg /requests` needs elevation and is NOT yet verified (task 27 checklist). Task 21: tray menu
Exit and its confirmation are NOT yet verified by hand (task 27 checklist).

- [x] **20. Windows platform implementations.** `WindowsSleepBlocker` (dedicated thread,
  `ES_CONTINUOUS | ES_SYSTEM_REQUIRED`), `JobObjectProcessLauncher` (`KILL_ON_JOB_CLOSE`), `NvidiaSmiQuery`,
  RAM via `GlobalMemoryStatusEx`.
  **Verification:** build green; a temporary debug endpoint or page button shows: `powercfg /requests`
  lists the app while blocked and not after dispose; a launched `ping -t localhost` dies when the app is
  killed in Task Manager; the GPU snapshot shows the same numbers as `nvidia-smi`. Debug hook removed.

- [x] **21. Host.** `Program.cs` (single instance via mutex, Kestrel on `127.0.0.1:5170` from
  `settings.json`, `AllowedHosts`, `LocalOnlyMiddleware`, browser opens at start), `TrayIcon` (Open, Exit,
  confirmation when a job runs), `AutoStart` (HKCU Run), `AppSettings` (`settings.json` load/save).
  **Verification:** app starts, browser opens; a second launch opens the browser and exits;
  `Invoke-WebRequest http://127.0.0.1:5170 -Headers @{Origin='http://evil.example'}` → 403 on the hub
  path; Exit from the tray ends the process.

- [x] **22. App services.** `EngineService`, `JobService` (`BackgroundService`, one job, schedule,
  drift check, engine start with the project profile, sleep block, one engine restart on failure, resume
  offers at startup), `MonitorService` (2 s, only while a circuit is connected or a job runs).
  **Verification:** build + all tests green; manual: with a fake `ILlmClient` registered under a debug
  setting, a trial run on a sample EPUB completes and writes `trials\<profile>\`.

- [x] **23. Layout, Dashboard, Logs.** Navigation, Dashboard (engine state, Start/Stop, resources, job
  progress, token/s, ETA, Cancel, resume offers, last run summary), Logs (live, filter). Components
  unsubscribe in `Dispose`.
  **Verification:** pages render; closing and reopening the tab ten times does not grow the subscriber count
  (logged at debug level).

- [x] **24. Setup and Profiles pages.** Setup wizard (engine install / use existing / manual commands,
  model download with progress and cancel, test translation), Profiles (list, clone, edit, delete, download
  model).
  **Verification:** on a clean `%LOCALAPPDATA%\BookTranslator` (rename the existing folder) the engine
  installs (`cuda-12.4` selected) and `llama-server` reaches `Ready` with an existing local `.gguf`.
  Downloading a real model is task 27.
  **Done note (2026-12-05):** verified on a clean data folder: the wizard installed b12977 / `cuda-12.4`,
  downloaded TranslateGemma (approved by the user) and `llama-server` reached `Ready`. The test sentence came
  back in English: the model's chat template needs `source_lang_code` / `target_lang_code`. Fixed
  (`ChatMessage.Languages` → `chat_template_kwargs`), one scenario added under `Translation.PromptStrategy`
  with two new step phrases (no existing step looks at the request body). Hungarian output confirmed.
  Quality observation for task 27: "A időjárás", once "A vreme". NOT exercised: manual commands, "use
  existing" engine, model download cancel/resume.

- [x] **25. Projects page, Source and Glossary tabs.** Upload EPUB/PDF, project list, Source (chapters,
  words, chunks, oversized-chunk count, extracted text, `source.md`), Glossary editor (save to `glossary.txt`).
  **Verification:** a real EPUB and a real PDF produce the same statistics as the old CLI's `--dry-run`
  output for the same files.
  **Done note (2026-12-05):** compared on generated sample files, not real books (EPUB 12 chapters / 29,459
  words / 43 chunks, PDF 3 / 22,566 / 31, identical). Repeat with a real EPUB and PDF in task 27.

- [x] **26. Trial, Run, Review and Output tabs.** Trial (N, profile, side-by-side view per profile,
  re-run), Run (start now / at HH:mm, drift prompt with Restore/Reset), Review (chunk list with paragraph
  and oversized warnings, editor, re-translate one chunk), Output (rebuild, download, open folder).
  **Verification:** with the fake LLM: full run, cancel mid-run, resume, edit one chunk, rebuild output;
  the edited text is in the EPUB.
  **Done note (2026-12-05):** also exercised: Translate again, Schedule + Cancel, Re-run trial. NOT exercised:
  Reset run button, AutoStart toggle, Open folder (task 27 checklist).

## F. End to end and docs

- [ ] **27. Real end-to-end run.** ⚠️ Needs the user's go-ahead first: downloads Qwen Q6_K
  (29.3 GB). Setup from scratch, trial run with the built-in profile on a real
  book the user picks, check it in the Trial tab, then the spec §5 manual
  checklist (tray, second launch, closed browser, killed app, `powercfg /requests`).
  **Verification:** checklist results written to `review.md` input notes; issues found become backlog
  entries in `.doc/plans-issues.md`.

  **Progress note (2026-12-05), not finished:** both models downloaded through the app (user approved). Real
  EPUB (Consciousness Beyond Life): old CLI `--dry-run` and new code agree (29 chapters, 151,332 words, 220
  chunks). Qwen trial of 3 chunks: no prompt leak, 9/9 paragraphs on chunk 3, about 27 token/s.
  **Decision (2026-12-05):** the user dropped TranslateGemma. Profile, `TranslateGemmaPrompt`, the language
  code fix of task 24 and their scenarios were removed; this also closes the prompt leak found in its trial.
  The trial now covers the built-in Qwen profile only. Still open: real PDF, the manual checklist.
  **Fixed (found by the user):** "Re-run from scratch" failed with "access denied" in a OneDrive projects
  folder (OneDrive marks folders read-only). The trial folder is now emptied, not removed
  (`ChunkStore.Clear`), one scenario under `Run.TrialLimit`.
  **Fixed (found by the user):** a trial showed the book's chunk count ("2 / 220") and no usable ETA, so it
  looked like a full translation. Progress now counts the job's chunks, the ETA goes by remaining words, and
  the job card explains Cancel. Two scenarios under `Run.TrialLimit`.

  **Added (user request):** a tooltip on every control (84) and a one-line explanation on each page and tab.
  Checked in the app with the fake model.

  **Manual checklist (2026-12-06), run by the user:** all OK — tray `Open` and double-click; second launch;
  browser closed during a job; tray `Exit` answered `No` during a job; `powercfg /requests` during a job; tray
  `Exit` answered `Yes` during a job (`llama-server` gone too); app ended in Task Manager (`llama-server`
  gone too); tray `Exit` without a job.
  Still open: `Open folder`, `Start with Windows`, `Reset run`, a trial of the real PDF in the app.
  **Real PDF (2026-12-06):** a 7-page Danish document; extraction only, checked by statistics: 45 paragraphs,
  1,936 words, 1 chapter, no replacement characters, Danish letters kept. Found: the source language list has
  no Danish.
  **Real PDF trial in the app (2026-12-06), run by the user:** successful. Still open: `Open folder`, `Start with
  Windows`, `Reset run`, "Re-run from scratch" on a real OneDrive folder.
  Limitation for `review.md`: the setup from an empty data folder ran once, from a process started inside the
  Claude desktop app, so its files landed in that app's package folder and were moved afterwards.

- [x] **28. README and final docs.** New English `README.md` describing the final app (what it is,
  requirements, first start and setup wizard, profiles, a project from upload to EPUB, overnight runs,
  monitoring, data locations, troubleshooting); `CLAUDE.md` gets the measured filter property names with
  one example each; regenerate `.doc/rules-overview.md`.
  **Verification:** build + all tests green; `Meta` green; every rule in spec §5 shows ✅ in the overview;
  README contains no Hungarian text and no CLI instructions.

  **Done (2026-12-06):** `README.md` written (the Hungarian one was already in `.doc/archive`), filter names
  measured and written to `CLAUDE.md`, overview regenerated (no change), 103 tests green, all spec §5 rules ✅.
  The App project could not be copied to `bin` because the app was running; only documentation changed since
  the last successful full build.

## G. Review follow-ups (`review.md` F1–F12, `test-quality.md` TQ1–TQ9)

Added 2026-12-06 after Phase 4 and 5. Order: spec first, then engine correctness, then the test fixes, then
robustness and hygiene. Task 27 (manual checks) stays open and is best finished after this section, on the
fixed build. Every test-fixing task ends with a **break check**: change the production code so the rule is
violated, show the non-empty `git diff`, see the scenario go red, revert, see it green again.

### Approvals needed before Phase 3 reaches the task

The user owns rule wording and the spec §5 examples.
**Approved 2026-12-06 by the user: A1–A7 as drafted below; A7 = refuse `--host` and `--port` in `ExtraArgs`.**

- **A1 (task 37) — `Chunking.LongParagraph` example.** Replace "one 1000-word paragraph of 100-word sentences,
  max 800 → chunks of 800 and 200 words" with "one paragraph of 4 sentences of 300 words, max 800 → chunks
  `[600], [600]`" (a cut after 800 words would give `[800], [400]`; the old example cannot tell them apart).
  Rule description unchanged.
- **A2 (tasks 30, 31, 46) — `Engine.HealthStates` description.** Current: "The engine is Starting, then Loading
  while the server says so, then Ready; a server that exits has Failed. It is not started while a job runs."
  Proposed: "The engine is Starting, then Loading while the server says so, then Ready; a server that exits, does
  not get ready in time or finds its port taken has Failed. A ready engine is restarted only when its profile
  changed, starts do not overlap, and it is not started while a job runs."
- **A3 (task 45) — new rule `Projects.Storage`** in `Projects.feature`: "A project lives in a folder named after
  its slug and keeps the uploaded book under a safe file name: no folder part, no invalid characters, only
  `.epub` or `.pdf`. A project loaded from a folder takes that folder's name."
- **A4 (task 49) — new rule `Models.ModelLocation`** in `Models.feature`: "A downloaded model lives under
  `models\<repo>\<file>`; a repository or file name that points outside the models folder is refused."
- **A5 (task 43) — `Translation.ResponseCleanup` description.** Append: "A response cut off at the length limit
  is an error too."
- **A6 (task 49) — `Models.ResumableDownload` description.** Append: "A download that does not fit on the disk
  with 10 % to spare is refused before it starts."
- **A7 (task 29) — `ExtraArgs` and the loopback binding (`review.md` F7).** Refuse `--host` and `--port` in a
  profile's extra arguments (recommended: the app owns both), or only document that they override it.

### G1. Spec and engine correctness

- [x] **29. Spec update.** Needs A1–A7 answered. In `spec.md`: §3.3 stop kills at once (F5); §3.5 sleep blocked
  from the moment a job is queued, also while it waits (F6), `JobService` method names as built, restart only
  after the engine had been ready (F3), drift check also for re-translating a chunk (F4); §4 security wording:
  uploads and downloads never use a browser path, explicit path settings (existing `llama-server`, local `.gguf`)
  are trusted local input, plus the A7 decision (F7); §2 the types and files added during Phase 3 (F12 list),
  Danish source language; §5 table rows for A1–A6. Fix the stale TranslateGemma wording in tasks 8 and 13 of
  this file, the `SettingsStore` comment ("a copy is kept as `.invalid`"), drop `*_forditas/` from `.gitignore`.
  **Verification:** `Select-String spec.md,todo.md -Pattern TranslateGemma` finds only the dated change notes;
  every A1–A6 rule is in the §5 table; build green.
  **Done (2026-12-06):** spec, todo wording, comment and `.gitignore` updated. No task held the A7 code, so it
  was done here: `ServerArguments.Build` refuses `--host` / `--port`, with one outline under
  `Engine.ServerArguments` (new step phrase `building the arguments is refused`: no step expects a refusal).

- [x] **30. A job never reuses an engine with an outdated profile (F1).** `JobService.EnsureEngineAsync` calls
  `EngineService.StartAsync` every time and lets `LlamaServerHost` decide (it already returns at once for a ready
  server with an equal profile). Scenarios under `Engine.HealthStates` (A2) in `Engine.feature`: "A ready
  engine with the same profile is not restarted" and "A ready engine whose profile changed is restarted". New
  step phrase needed (no existing step starts the engine a second time); reason goes in the done note.
  **Verification:** `--filter "Description=Engine"` green; break check: compare only the profile id in
  `StartAsync` → the "changed" scenario goes red; manual: change `-c` of a user profile while the engine is
  ready, start a trial → the log shows a restart.
  **Done (2026-12-06):** two scenarios; new step phrases `the engine is started again`, `the profile's context
  size changes to {int}`, `the number of launched servers is {int}` (no step started the engine twice or counted
  launches). Break check red/green. Manual check against a stand-in server (scratch data folder): `-c` changed
  while ready, trial → `Stopping`, `Stopped`, `Starting` with the new `-c`.

- [x] **31. Engine starts do not overlap (F2, spec §4).** `SemaphoreSlim(1, 1)` in `LlamaServerHost` around stop
  + launch + wait-until-ready and around stop; a caller that gets it re-checks the status (an equal ready
  profile returns at once). `StatusChanged` stays outside `_state`. Scenario under `Engine.HealthStates` (A2):
  "Two starts at the same time launch one server".
  **Verification:** `--filter "Description=Engine"` green; break check: remove the semaphore → red (two
  launches or "already starting").
  **Done (2026-12-06):** `StopAsync` kills the current server **before** it waits for the semaphore, and a stop
  cancels the starts asked for before it; otherwise Stop would wait up to 10 minutes for a loading model. A
  second scenario pins that ("A stop ends a server that is still loading"). New step phrases `the engine is
  started twice at the same time`, `the engine is stopped while it loads` (no step overlapped two calls).
  Break check (semaphore lets 100 in) red/green.

- [x] **32. Restart once only after a failure mid-run (F3).** `JobService.RunAsync` retries with a restart only
  when the engine had reached `Ready` in the failed attempt. App code, no scenario (spec §5: app-only code is
  checked by hand).
  **Verification:** build + all tests green; manual: a user profile with extra argument `--no-such-flag` (the
  server exits at once) → the job fails after one start, the app log shows one `Engine Starting`.
  **Done (2026-12-06):** checked as described, against a stand-in server that exits on that flag: one
  `Engine Starting`, no restart warning, the job failed with "The engine did not start".

- [x] **33. Re-translating one chunk checks the drift (F4).** `JobService.RunAsync` runs the drift check for
  `JobKind.Retranslate` too; the Review tab shows the refusal with the changed fields.
  **Verification:** build + all tests green; manual (fake model): finish a run, change the glossary, "Translate
  again" on one chunk → refused, the message names `GlossarySha256`.
  **Done (2026-12-06):** `Retranslate` checks before it queues (the refusal shows on the Review tab) and the
  job checks again. Checked as described.

### G2. Test fixes (`test-quality.md`)

- [x] **34. TQ1 — the half-written file scenario can fail.** `Run.Resume` in `Run.feature`: the half-written file
  belongs to chunk 2 (already translated, so nothing rewrites it); chunk 3 stays missing and is translated.
  Existing steps only.
  **Verification:** `--filter "Description=Run"` green; break check: skip `CleanupTemp()` in
  `TranslationRun.ExecuteAsync` → red.
  **Done (2026-12-06):** break check (no `CleanupTemp()`) red/green.

- [x] **35. TQ3 — the release stub answers only the expected URLs.** `Engine.ReleaseResolution` in
  `Engine.feature`: the stub answers `404` unless the path is `/releases/latest`, the tag file, or
  `/releases/tags/<build>`.
  **Verification:** `--filter "Description=Engine"` green; break check: request `/tags/<stable>` → red.
  **Done (2026-12-06):** break check (`/tags/<stable>`) red/green.

- [x] **36. TQ4 — the CUDA selection names both zips.** `Engine.CudaVariant` in `Engine.feature`: an `assets`
  column (list form) next to `variant`; one more row: driver `"13.5"`, CUDA builds `"12.4"`, `"13.5"` but no
  `cudart` zip for 13.5 → `cuda-12.4`.
  **Verification:** `--filter "Description=Engine"` green; break check: return only the first asset → red.
  **Done (2026-12-06):** assets column; the missing-`cudart` row needs the new step phrase `the release has no CUDA runtime zip
  for {}`, plus `the chosen assets are {}` (nothing asserted the assets). Break check red/green.

- [x] **37. TQ2 — the long-paragraph example tells sentence ends from word counts.** Needs A1.
  `Chunking.LongParagraph` in `Chunking.feature`: 4 sentences of 300 words, max 800 → `[600], [600]`.
  **Verification:** `--filter "Description=Chunking"` green; break check: cut `SplitLong` after `maxWords` words
  → red.
  **Done (2026-12-06):** break check (cut after `maxWords` words) red/green.

- [x] **38. TQ5 — the catalog keeps the LFS checksum and size.** `Models.CatalogListing` in `Models.feature`: a
  `sha256` column (first part); the fixture `hf-tree-qwen.json` gets one entry whose outer `size` is the pointer
  size (keep the rest a copy of the real response).
  **Verification:** `--filter "Description=Models"` green; break checks: take the git `oid` → red; take the
  outer `size` → red.
  **Done (2026-12-06):** break checks (git `oid`, outer `size`) red/green.

- [x] **39. TQ6 — context assertions follow the prompt, not its wording.** `ChatTranslatorPrompt` exposes its two
  headers as public constants; the steps `request N has no previous passage` / `has the previous passage` use
  them. Rename "request 1" to the chunk it is for if a phrase change is needed (reason in the done note).
  Rule `Translation.PreviousContext` in `Translation.feature`.
  **Verification:** `--filter "Description=Translation"` green; break check: send the previous passage with a
  reworded header → the "no previous passage" scenario goes red.
  **Done (2026-12-06):** `PreviousPassageHeader` and `TextHeader` are public constants; no step phrase changed. Break check
  (reworded header, sent for chunk 1 too) red/green.

- [x] **40. TQ7 — "re-run from scratch" lives in Core.** One Core entry point clears a trial folder and runs the
  trial (for example `RunPlan.FromScratch`); `JobService.RerunTrial` and the step
  `the trial of N chunks is run again from scratch` both call it. Rule `Run.TrialLimit` in `Run.feature`.
  **Verification:** `--filter "Description=Run"` green; break check: delete the folder instead of clearing it →
  red; manual: "Re-run from scratch" in the app on a OneDrive project.
  **Done (2026-12-06):** `RunPlan.FromScratch`; the job passes it on, so the trial is now cleared inside the job (and a restart
  after an engine failure keeps what it already translated). Break check (delete the folder) red/green. Checked
  in the app on a trial folder marked read-only (the attribute OneDrive sets); not on a real OneDrive folder.

- [x] **41. TQ8 — the drift guard and the restore are covered.** `Run.SettingsDrift` in `Run.feature`: "A drifted
  run is refused before the first request" (`TranslationRun.ExecuteAsync` throws, the model is asked 0 times);
  "Restoring picks the profile the run used" (temperature changed, two profiles, the one with the old
  temperature is chosen); "A restore without a matching profile says so" (`Unrestored` message). Move the
  assertion out of the restore `When` step.
  **Verification:** `--filter "Description=Run"` green; break checks: remove the fingerprint check from
  `OpenManifest` → red; ignore temperature in `RunRestore` matching → red.
  **Done (2026-12-06):** three scenarios; new step phrases `the run is refused because {} changed`, `the project switches to a
  profile with temperature {double}`, `the project uses a profile with temperature {double}`, `everything could
  be restored`, `the restore reports {}`. The `Unrestored` message now formats the temperature with the
  invariant culture (it read `0,3` on a Hungarian system). Break checks red/green.

### G3. Robustness

- [x] **42. API calls time out (F9).** GitHub and Hugging Face API requests get a 30 s timeout (downloads keep
  none, they have the stall watch); a timeout becomes `"Cannot resolve llama.cpp build: …"` /
  a catalog error. Scenario under `Engine.ReleaseResolution`: "An unanswered release request ends with the
  resolution error" (stub never answers, fake time).
  **Verification:** `--filter "Description=Engine"` green; manual: Setup "Check" with the network off → error
  within 30 s, the button is enabled again.
  **Done (2026-12-06):** new `ApiRequest` helper in Core (30 s per request, `TimeProvider`); resolver and catalog use it. New step
  phrases `the release server does not answer`, `{int} seconds were waited for the answer`. Break check
  red/green. Manual: instead of switching the network off, the app ran behind a local proxy that never answers
  (`HTTPS_PROXY`): Setup "Check" showed the error after 30 s and the button was enabled again.

- [x] **43. A cut-off response is an error (F11).** Needs A5. `LlmClient` reads `choices[0].finish_reason`;
  `"length"` throws (retried like an empty response). Scenario under `Translation.ResponseCleanup` with a stub
  HTTP response (new step phrase: no step sends a raw server response; reason in the done note).
  **Verification:** `--filter "Description=Translation"` green; break check: ignore `finish_reason` → red.
  **Done (2026-12-06):** new step phrases for a raw server response (`the model server sends a response that ends with {}`, `the
  chunk is requested from the model server`, `the response is rejected as cut off`): no step went through
  `LlmClient`. Break check red/green.

- [x] **44. Log files are pruned (F8).** At start, delete `app-*.log` and `llama-server-*.log` older than 14 days;
  `LlamaServerHost.Log` ignores lines of a session that is no longer current, so no file is reopened after a stop.
  **Verification:** build + all tests green; manual: a dummy `app-20250101.log` in `logs\` is gone after a start.
  **Done (2026-12-06):** old days are deleted at start (`LogCleanup`, by the date in the name); a session that ended takes no
  more lines. Manual check: dummy `app-20250101.log` and `llama-server-20250101.log` were gone after a start.
  The "late line does not reopen the file" part is not covered by a test or a manual check.

- [x] **45. Project storage rule (F10 + upload names).** Needs A3. `FileProjectStore.Load` sets `Slug` to the folder
  name. New rule `Projects.Storage` in `Projects.feature`: `"../x/Book.epub"` → `"Book.epub"`, `"a:b.pdf"` →
  `"ab.pdf"`, `"book.txt"` → refused, a project copied to `the-hobbit-2` loads as `the-hobbit-2`.
  **Verification:** `--filter "Description=Projects"` green, `Projects.Storage` ✅ in the overview; break check:
  use the stored slug on load → red.
  **Done (2026-12-06):** new step phrases for upload, copy and load (no step created or loaded a project). Break check (stored
  slug) red/green.

- [x] **46. Engine gaps (`review.md` §4).** Needs A2 for the last two. `Engine.ServerArguments`: a quoted extra
  argument (`--chat-template "a b"` → one argument `a b`). `Engine.HealthStates`: port taken → `Failed` /
  `PortInUse`, no process; no `200` within 10 minutes → `Failed` (fake time).
  **Verification:** `--filter "Description=Engine"` green; break check per scenario.
  **Done (2026-12-06):** three scenarios; new step phrases `the engine port is taken`, `the health check always answers {}`, `the
  engine failed with {word}`, `{int} minutes were waited for the server`. Break checks red/green.

- [x] **47. Models gaps (`review.md` §4).** `Models.CatalogListing`: a second page via the `Link` header is read.
  **Verification:** `--filter "Description=Models"` green; break check: ignore `Link` → red.
  **Done (2026-12-06):** new step phrases `a second page with the file {} of {int} bytes`, `the model variants include {}`. Break
  check red/green.

- [x] **48. Re-translation scenario (`review.md` §4).** `Translation.PreviousContext`: re-translating chunk 2
  sends the last two paragraphs of chunk 1; the chunk's warning in `run.json` is updated.
  **Verification:** `--filter "Description=Translation"` green.
  **Done (2026-12-06):** new step phrases `chunk {int} is translated again`, `the run warns {} for chunk {int}`.

- [x] **49. Model location and disk space.** Needs A4 and A6. New rule `Models.ModelLocation`: repo `"a/b"`, file
  `"m.gguf"` → `models\a\b\m.gguf`; file `"..\..\x.gguf"` → refused. `Models.ResumableDownload`: free space below
  remaining size + 10 % → refused, nothing requested.
  **Verification:** `--filter "Description=Models"` green, `Models.ModelLocation` ✅; break checks.
  **Done (2026-12-06):** new rule `Models.ModelLocation`. **The old code did not refuse `..\..\x.gguf`** for repo `a/b` (it ends
  up directly in `models\`, which passed the check); `ModelPaths.Resolve` now keeps the file inside its
  repository folder. New step phrases for free space and model paths. Break checks red/green.

### G4. Test hygiene (`test-quality.md` TQ9, §3, §4)

- [x] **50. Cells and parameters.** `Reading.PdfParagraphs`, `Reading.SpineOrder` and `Models.CatalogListing`
  tables read cells through `TextArg` (an unquoted cell fails); `DriftSteps` uses `{}` + `TextArg` instead of
  `{string}`; `Translation.ResponseCleanup` cells use the same `\n` form as step text. No behaviour change.
  **Verification:** all tests green, same scenario count; an unquoted cell in a scratch copy fails loudly.
  **Done (2026-12-06):** the three tables and the drift steps go through `TextArg`; the `ResponseCleanup` cells use
  `\n`, which arrives as a real line break, so that step now has a multi-line regex. An unquoted cell failed loudly.

- [x] **51. Stronger assertions.** `Translation.Retry` "Three failures…" also asserts 20 s waited;
  `Engine.HealthStates` happy paths assert no error was caught, the exit scenario asserts a `Failure`;
  `Engine.ServerArguments` "Without CPU MoE layers…" asserts the full argument string; the ETA scenario's
  `every request takes N seconds` no longer depends on the book step.
  **Verification:** all tests green; break check for the `Failure` assertion (publish `Failed` without a
  diagnosis → red).
  **Done (2026-12-06):** new step phrase `{int} seconds were waited between the attempts`; the unused `do not contain` step for
  server arguments is gone. Break check for the `Failure` assertion red/green.

- [x] **52. Examples and environment.** `Monitoring.NvidiaSmi` becomes one Scenario Outline; `Projects.Slug` gets
  `"con.epub"` → `"con-book"`, a 70-character name → 60 characters, `"!!!.epub"` → `"book"`;
  `RunScheduler.NextStart` takes a `TimeZoneInfo` (seam), `Run.ScheduledStart` runs in a fixed zone and gets a
  daylight-saving example; one culture guard scenario runs `NvidiaSmiParser` under `hu-HU`.
  **Verification:** all tests green; overview regenerated, `Meta` green; break check for the DST example.
  **Done (2026-12-06):** new step phrases `the GPU reading is {}` (replaces two), `the system culture is {}`, `the time zone is {}`.
  Break check (today's offset instead of that day's) red/green.

## H. Round 2 review follow-ups (`review.md` round 2, N1–N8 and the open items of R2.2)

Added 2026-12-06 after the second Phase 4. Order: engine code first, then the tests, then the spec, so the spec
records the final state. Every test task ends with a **break check** (as in section G). Task 27 (manual checks)
stays open and runs after this section, on the final build.

### Approvals needed before Phase 3 reaches the task

The user owns rule wording and the spec §5 examples.
**Approved 2026-12-06 by the user: B1–B4 as drafted below.**

- **B1 (task 53) — `Engine.HealthStates` description.** Append: "A stop ends the starts asked before it, not
  the ones asked after it."
- **B2 (task 54) — `Engine.HealthStates` description.** Change "a server that exits, does not get ready in
  time or finds its port taken has Failed" to "a server that exits, does not get ready in time, finds its port
  taken or is given arguments the app refuses has Failed".
- **B3 (task 55) — new rule `Engine.ServerLog`** in `Engine.feature`: "The server's output goes to the log
  view and to one log file a day; a server that has ended writes nothing more."
- **B4 (task 57) — new §5 examples, rule wording unchanged.** `Models.ResumableDownload`: "`.part` of 100
  bytes, server `416` to the range request → restarted from 0, file complete". `Translation.ResponseCleanup`:
  `"A\r\n\r\nB"` → `"A"`, `"B"`; `"<think>hmm"` (never closed) → empty-response error.

### H1. Engine

- [x] **53. A stop does not hit a later start (N1).** Needs B1. In `LlamaServerHost.StopAsync` drop the second
  `StopCoreAsync` under `_lifecycle` (and the wait for it); the outer kill plus the `_stopRequests` check in
  `Launch` already end every start asked before the stop. If a case turns up that still needs the second stop,
  keep it but let it stop only a session whose start was asked before the stop (`stopsBefore` on `Session`).
  Scenarios under `Engine.HealthStates` in `Engine.feature`: "A start asked after a stop is not stopped by it"
  (fake launcher whose process exits late, fake time) and "A stop while a start waits launches nothing"
  (the `_stopRequests` path).
  **Verification:** `--filter "Description=Engine"` green; break checks: restore the second stop → the first
  scenario goes red; remove the `_stopRequests` check from `Launch` → the second goes red.

  **Done (2026-12-06):** the second stop is gone. A case turned up the plan did not name: the old session's
  `EndAsync` published `Stopped` over the newer session, so it now publishes only when no newer session exists.
  New step phrases (no existing one expresses the order of a stop and a start): `the first server process exits
  late`, `the engine is stopped while a second start waits`, `the engine is stopped and started again before the
  old server has exited`. Break checks: both red as planned, one scenario each. Engine: 29 green.
  Seen, not fixed (older than this task): a stop that lands while `launcher.Start` runs finds no process to
  kill, and the process started right after is left running.

- [x] **54. Refused extra arguments are found when the profile is saved (N2).** Needs B2. Public
  `ServerArguments.RefusedArgument(string? extraArgs)` (returns the first `--host` / `--port` argument or
  null), used by `Build` and by the Profiles form, which refuses to save and names the argument. In
  `LlamaServerHost.Launch` a refused argument fails before the process starts, with the suggestion
  "Edit the profile." Scenario under `Engine.HealthStates`: "A profile that moves the server fails the start
  without a process".
  **Verification:** `--filter "Description=Engine"` green; break check: drop the suggestion → red; manual:
  Profiles page, extra arguments `--port 9000` → save refused with the argument named.

  **Done (2026-12-06):** as planned; `ServerArguments.Refusal` gives the one message used by both places.
  New step phrases: `the profile of the started engine has the extra arguments {}` (the existing phrase sets up
  the argument builder, not the host's profile) and `the failure suggests {}` (the existing suggestion step
  belongs to the log diagnosis). Break check red. Checked by hand on a scratch data folder: saving a clone with
  `--port 9000` is refused, the argument is named, the stored profile is unchanged. Engine: 30 green.

- [x] **55. The server log after a stop (N5).** Needs B3. New rule `Engine.ServerLog` in `Engine.feature`:
  "Output lines go to the log view and to the day's file" and "A line after the stop writes nothing". The fake
  launcher keeps its `onOutput` callback so a step can emit lines.
  **Verification:** `--filter "Description=Engine"` green, `Engine.ServerLog` ✅ in the overview; break check:
  remove the `Session.Ended` check from `Log` → red.

  **Done (2026-12-06):** rule `Engine.ServerLog` with the two scenarios. New step phrases: `the server writes the line {}`,
  `the log view ends with {}`, `the day's log file ends with {}`, `the engine is stopped` (nothing emitted
  output or read the log before). Break check red. Overview regenerated; 138 green.

- [x] **56. The job phase follows a restart for an edited profile (N7).** `ILlamaServerHost` (via
  `EngineService`) answers `IsReadyWith(ModelProfile)` with the full profile comparison that is private in the
  host today (`IsSameProfile`); `JobService.EnsureEngineAsync` uses it to set `StartingEngine`. App code, no
  scenario.
  **Verification:** build + all tests green; manual (scratch data folder, stand-in server as in task 30): a job
  scheduled two minutes ahead, change `-c` of the ready profile → when the start time comes the job card shows
  "Starting engine" during the restart.

  **Done (2026-12-06):** `ILlamaServerHost.IsReadyWith(ModelProfile)`, used by `StartAsync` itself too; `EngineService.IsReadyWith`
  now takes the profile. Build clean, 138 green. Checked by hand (scratch data folder, stand-in server loading
  for 25 s): job scheduled, `-c` of the ready profile changed to 8192, at the start time the engine restarted and
  the job card showed `StartingEngine`.

### H2. Tests

- [x] **57. Open test gaps.** Needs B4. `Models.ResumableDownload` in `Models.feature`: the `416` example.
  `Translation.ResponseCleanup` in `Translation.feature`: the CRLF and the unclosed `<think>` examples (the
  outline and the empty-response scenario).
  **Verification:** `--filter "Description=Models"` and `--filter "Description=Translation"` green; break
  checks: treat `416` like any error → red; drop `|\z` from the `<think>` regex → red.

  **Done (2026-12-06):** the three examples; the blank-response scenario became the outline `A response with nothing to keep is
  an error`. New step phrase `the server answers 416 to a range request` (the stub had no such mode). A table
  cell does not unescape `\r`, so `LinesArg` now does. Both break checks red. Models 11 green, Translation 18 green.

- [x] **58. An unexpected drift fails with its own message (N3).** `RunSteps`: the steps that read the run
  result or the model calls go through one accessor that fails with the drift message when the run was
  refused; only `the run is refused because {} changed` reads `_drift`. No step phrase changes.
  **Verification:** `--filter "Description=Run|Description=Translation"` green, same count; break check: add
  `When the temperature changes to 0.5` to "Existing chunks are not translated again" in a scratch edit → the
  failure names `Temperature` (not a `NullReferenceException`); revert.

  **Done (2026-12-06):** result and call steps go through `Result` / `Calls`. A refusal that `the run is refused because {} changed`
  has already checked lets the later `the model was asked 0 times` through (the drift scenario needs it). No step
  phrase changed. Break check: the failure names `Temperature`; reverted. 39 green (Run + Translation).

- [x] **59. Scenario readability (N6, N8).** `Translation.PreviousContext`: the steps name the chunk a request
  is for (`the request for chunk {int} has …`), replacing `request {int} has …` in all its scenarios (reason
  for the new phrase: the request number hid which chunk was asked; the old phrase is removed, not kept next to
  it). `Models.ModelLocation`: a comment above the outline explains the `\\` table escape; align the table.
  **Verification:** all tests green, same scenario count; overview regenerated, `Meta` green.

  **Done (2026-12-06):** `the request for chunk {int} has …` replaces both old phrases (the request number hid which chunk was
  asked); the old ones are gone. Comment and aligned table in `Models.ModelLocation`. 141 green, no scenario
  added by this task; overview regenerated, `Meta` green.

### H3. Docs

- [x] **60. Spec and backlog (N4).** Needs B1–B4 answered. In `spec.md`: fix the `Models.ResumableDownload`
  and `Models.ModelLocation` rows of the §5 table; add the examples of tasks 34–52 and 53–57 to their rows
  (list in `review.md` N4); §4 Concurrency: the `SemaphoreSlim` is in `LlamaServerHost`, `JobService` runs one
  job through a lock and a one-slot queue; §3.4 `RunScheduler.NextStart(at, now, zone?)` and
  `RunPlan.FromScratch` (cleared inside the job; after an engine restart the re-run continues); §6.3 diagram:
  the host decides whether the ready server fits; the B1–B3 wording in "Rule descriptions changed or added".
  `.doc/plans-issues.md`: an Issues entry "`TranslationRun.NeedsModel` reads and chunks the book a second
  time" (performance only, parked).
  **Verification:** `Select-String spec.md -Pattern 'Models.feature \| — \| Models.feature'` finds nothing;
  every rule of the overview is in the §5 table; the spec's PlantUML passes `-checkonly`; build green.

  **Done (2026-12-06):** spec §3.3, §3.4, §4, §5, §6.2 and §6.3 updated; `Engine.ServerLog` row added. The queue in `JobService` is
  unbounded in type and holds at most one job in practice, and the spec says it that way. The backlog also got the
  launch / stop race seen in task 53. No broken row left; every rule of the overview is in the §5 table except
  the template's `Meta` rules; PlantUML `-checkonly` passes; build clean, 141 green.

## I. Round 3 follow-ups (`review.md` round 3 P1–P3, `test-quality.md` round 3 TQ10–TQ14)

Added 2026-12-06 after the third Phase 4 and Phase 5. Order: engine code first (each with its spec text), then
test hygiene. Every test task ends with a **break check** (as in section G). Task 27 (manual checks) stays open
and runs after this section, on the final build. Decided here: the vocabulary overlap of `test-quality.md` R3.3
(`the failure suggests {}` next to `the failure is {word} with the suggestion {}`) stays; the reason in task 54's
done note holds.

### Approvals needed before Phase 3 reaches the task

The user owns rule wording and the spec §5 examples.
**Approved 2026-12-06 by the user: C1 and C2 as drafted below.**

- **C1 (task 62) — `Engine.HealthStates` description.** Change "A ready engine is restarted only when its
  profile changed" to "A ready engine is restarted only when its model or server settings changed". New §5
  example: "temperature or name changed while ready → no restart".
- **C2 (task 61) — `Engine.HealthStates` §5 example, wording unchanged.** Replace "start asked after a stop →
  not stopped by it" with "start asked after a stop, old server holds the port until it exits → the start waits
  for the exit, then `Ready`".

### I1. Engine

- [x] **61. A start waits for the stopped server to exit (P1, TQ10).** Needs C2. In `LlamaServerHost`: keep the
  end of the last stop as a task (e.g. `_ending`, set in `EndAsync`), and let `StartAsync` await it under
  `_lifecycle` before `Launch`, so the port and the VRAM are free. `EndAsync` publishes its final status only
  while the status is still that session's `Stopping` (a launch failure published meanwhile is not
  overwritten). Test fake: a process that exits late also holds the port until it exits (the port check in
  `HealthSteps.Host` asks the fake launcher besides `_portTaken`). Rework the scenario "A start asked after a stop
  is not stopped by it" in `Engine.feature` (`Engine.HealthStates`): the step lets the start run, checks that it
  has not launched while the old process lives, then exits the old process; expected launches 2 and states
  `"Starting", "Ready", "Stopping", "Stopped", "Starting", "Ready"` or as the code publishes them (record the
  final list in the done note). New or changed step phrase only if the existing one cannot express "holds the
  port"; reason in the done note. Spec §3.3 step 4: "a start asked after a stop waits for the old server to
  exit"; §5 example as C2.
  **Verification:** `--filter "Description=Engine"` green, five runs in a row; break checks: drop the wait for
  `_ending` → the scenario goes red (`PortInUse`); drop the `Stopping` check in `EndAsync` → a scenario goes
  red (add one if none does: "a launch failure after a stop stays `Failed`"). Build clean, all tests green.

  **Done (2026-12-06):** `_ending` is set where the session is taken, completed after the final status is
  published; `StartAsync` awaits it before `Launch`. States of the reworked scenario: `"Starting", "Ready",
  "Stopping", "Stopped", "Starting", "Ready"`. No new step phrase. **Deviation, approved by the user:** no
  `Stopping` check in `EndAsync` (and the former "newer session" guard is gone): every publish of a start comes
  after the wait, so neither could be reached; with the check in place and removed again all 32 stayed green, and
  no scenario can turn it red. Break check without the wait: red (1 launch instead of 2). `Engine` 32 green,
  five runs in a row.

- [x] **62. Only model or server changes restart a ready engine (P2).** Needs C1. `LlamaServerHost.IsReadyWith`
  compares `Id`, `Model` and `Server` of the session's profile with the asked one (not `Name`,
  `RequestSettings`, `BuiltIn`); `JobService` keeps using it. Scenario under `Engine.HealthStates`: "A ready
  engine whose temperature changed is not restarted" (new step phrase `the profile's temperature changes to
  {double}` only if the context-size step cannot be generalised; reason in the done note). Rule description as
  C1, regenerate the overview. Spec §3.3 (`IsReadyWith`), §5 row and the "Rule descriptions changed" list.
  **Verification:** `--filter "Description=Engine"` green; `Meta` green; break check: compare the whole record
  again → the new scenario goes red; the existing "profile changed is restarted" scenario stays green.

  **Done (2026-12-06):** `IsReadyWith` compares `Id`, `Model` and `Server`. New scenario "A ready engine whose
  temperature changed is not restarted" with the new phrase `the profile's temperature changes to {double}`: the
  context-size step changes a server setting, this one a request setting, and one phrase for both would hide which
  side of the rule is checked. Overview regenerated, spec updated. Break check (whole record compared): only the
  new scenario red. `Engine` 33 green, 142 in all.

### I2. Test hygiene

- [x] **63. Engine scenario names and messages (TQ11, TQ12).** `Engine.HealthStates`: rename "A stop while a start
  waits launches nothing" to "A start that waits when the engine is stopped launches nothing". "A profile that
  moves the server fails the start without a process": also assert that the failure message names `--port`
  (new step phrase `the failure message contains {}`: no step reads the host's failure message; reason in the
  done note). Regenerate the overview.
  **Verification:** `--filter "Description=Engine"` green, same count; `Meta` green; break check: a refusal
  message without the argument → red.

  **Done (2026-12-06):** renamed; the refusal scenario also checks that the message names `--port`. The phrase is
  `the failure says {}`, not the drafted `the failure message contains {}`: the draft is ambiguous with
  `the {word} message contains {}` (`TranslationSteps`), Reqnroll refused it. Overview regenerated. Break check
  (refusal without the argument): red. `Engine` 33 green.

- [x] **64. Escapes and clock in the steps (TQ13, TQ14).** Doc comments of `ListArg` and `LinesArg` in
  `BookArgumentTransformations.cs` name `\r` besides `\n`. `Engine.ServerLog` scenarios run on a fixed date
  (`FakeTimeProvider` or the `SkippingTimeProvider` started at a fixed local time), so the day's file name does
  not depend on the wall clock. No step phrase changes.
  **Verification:** `--filter "Description=Engine"` green, same count; break check: the fixed date one day
  later in the `Then` only (scratch edit) → red; revert.

  **Done (2026-12-06):** doc comments name `\r`. TQ14's premise did not hold: the host's `SkippingTimeProvider`
  is a `FakeTimeProvider`, which already starts at 2000-01-01 UTC, so the file name never depended on the wall
  clock. What was missing is the check: the `Then` now expects `llama-server-20000101.log`. No phrase changed.
  Break check (next day in the `Then`): both `Engine.ServerLog` scenarios red. `Engine` 33 green.

- [x] **65. Align the `Translation.ResponseCleanup` tables (P3).** Cosmetic, no cell content changes.
  **Verification:** `--filter "Description=Translation"` green, same count; `git diff` shows whitespace only
  (`git diff -w` on the file is empty).

  **Done (2026-12-06):** both tables aligned; `git diff -w` on the file is empty. `Translation` green. Final run of
  section I: build clean (0 warnings), 142 green, `Meta` included. Task 27 stays open.
