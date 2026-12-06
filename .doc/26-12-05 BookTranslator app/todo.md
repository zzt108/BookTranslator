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
  `TranslateGemmaPrompt` (Q1: glossary included), `ResponseCleaner`, paragraph count check (Q4: warning only).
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

- [x] **13. Profiles and server arguments.** `ModelProfile` and its records, `BuiltInProfiles` (the two
  profiles of spec §3.3, verified file names), `IProfileStore` + JSON store under `profiles\`, `ServerArguments`.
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

- [ ] **27. Real end-to-end run.** ⚠️ Needs the user's go-ahead first: downloads TranslateGemma
  (7.3 GB) and Qwen Q6_K (29.3 GB). Setup from scratch, trial run with both built-in profiles on a real
  book the user picks, compare in the Trial tab (decides Q1 in practice), then the spec §5 manual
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
