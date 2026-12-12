# DRY SOLID refactor — input

## Request (2026-12-11)

> do DRY and SOLID analisys

followed by `phase 1` on the findings below.

## Analysis findings (input for Phase 1)

Read line by line: `JobService`, `TranslationRun`, `StringTableSource`, `ChunkedBook`, `TranslationSource`,
`ProjectStore`, `ProjectService`, `EngineService`, the start of `LlamaServerHost`. The rest was only grep-scanned
(Razor tabs, `EpubReader`, `DocxReader`, `XhtmlBlocks`).

### DRY (Don't Repeat Yourself)

| # | Repeated | Where | Proposal |
|---|---|---|---|
| D1 | Load run manifest → set or remove a chunk warning → save | `TranslationRun` (`RetranslateAsync`, `RepairAsync`, `SetWarning`), `TranslationSources.Store` | `RunManifest.SetWarning(paths, id, warning)` |
| D2 | Delete the other output files, "has output" | `StringTableSource.DeleteOthers/Outputs`, `OutputBuilder.DeleteOthers/HasOutput` | One `OutputFolder` helper with the extension set as a parameter |
| D3 | Supported file extensions | `FileProjectStore.Extensions` + message, `BookReader` switch + message, `Projects.razor` `accept` (2×), `ProjectService.OutputFiles`, `TranslationSources.IsStringTable` | One `SourceFormats` catalog |
| D4 | Logging of `OutputFiles.NotDeleted` / `PathNote`, same text | `JobService.RunAsync`, `ProjectService.LogNotes` | One helper |
| D5 | `NumberedLines.Parse` + `catch (NumberedLinesException or EmptyResponseException)` | 4× in `StringTableSource` | `NumberedLines.TryParse` |
| D6 | Remaining time and finish time | `TranslationRun.ExecuteAsync`, `RepairAsync` | A small `ProgressMeter` |
| D7 | Small ones | `Report : IProgress<T>` (`JobService`, `EngineService`); `EnsureIdle` (`JobService`, `ProjectService`); "project not found" in 3 wordings; "There is no profile" 2×; `Exists ? Read : null` 3×; glossary read 2× (`null` vs `""`); inline plurals in `BatchTranslator` although `Plural.Of` exists | `SyncProgress<T>`, `ChunkStore.TryRead`, shared guards |

### SOLID

- **S1 SRP (Single Responsibility Principle)** — `JobService` (637 lines): queue, worker loop and job execution, run
  settings admin (`Drift`, `RestoreSettings`, `ResetRun`, `UnfinishedRuns`), rejected answer saving.
- **S2 SRP** — `TranslationRun.ExecuteAsync` (~100 lines): store setup, title proposal, translation loop, statistics
  and ETA (Estimated Time of Arrival), manifest saving, output.
- **S3 OCP (Open/Closed Principle) / LSP (Liskov Substitution Principle)** — branching on the source kind:
  `TranslationSources.Load` by extension, `source is ILineRepairer` (3×), `is StringTableSource` / `(BookSource)` in
  `ProjectService.AnalyzeAsync`, about 10 `IsStringTable` branches in Razor.
- **S4 ISP (Interface Segregation Principle)** — `IProjectStore` has 15 members; `JobService` uses 4.
- **S5 DIP (Dependency Inversion Principle)** — static file IO in Core (`RunManifest.Load/Save`, `new ChunkStore`,
  `TranslationSources.Load`, `AcceptedLines.Load`): a deliberate trade-off, not to change. `EngineService.Run` uses
  `TimeProvider.System` directly.
- **S6 SRP** — `EngineService`: process, install, download, test translation.
- **S7 SRP** — `FileProjectStore` validates formats (`EnsureBook`, `EnsureStringTable`, `EnsureSameFormat`).

Suggested order: D1–D5 + D7 first, then S1 + S2/D6; S3–S5 wait until a third source format comes.

## Found in Phase 1

- `tests/BookTranslator.Specs` references only `BookTranslator.Core`. The App services (`JobService`,
  `ProjectService`, `EngineService`) have no test; step definitions re-build their glue by hand (`DriftSteps` composes
  `Drift` / `RestoreSettings` like `JobService`; `ProjectSteps` copies the `ProjectService.UploadAsync` flow).
- No feature file or step asserts the duplicated messages ("Project not found", "There is no project", "There is no
  profile", "A job is running for this project", "Unsupported format").
