# 001 — A translation job dies with "Access to the path is denied" while saving run.json

## Report

A full translation job of `german-translation` failed mid-run:

```
09:36:37 Error BookTranslator.App.Services.JobService: The job of german-translation failed.
System.UnauthorizedAccessException: Access to the path is denied.
   at System.IO.FileSystem.MoveFile(String sourceFullPath, String destFullPath, Boolean overwrite)
   at BookTranslator.Core.AtomicFile.WriteAllText(String path, String content)
   at BookTranslator.Core.Json.Write[T](String path, T value)
   at BookTranslator.Core.Translation.RunManifest.Save(ProjectPaths paths)
   at BookTranslator.Core.Translation.TranslationRun.ExecuteAsync(RunPlan plan, IProgress`1 progress, CancellationToken ct, CancellationToken yieldAt)
   at BookTranslator.App.Services.JobService.RunAsync(Job job, CancellationToken ct, CancellationToken yieldAt) in src\BookTranslator.App\Services\JobService.cs:line 434
   at BookTranslator.App.Services.JobService.ExecuteJobAsync(Job job, Running running, CancellationToken stoppingToken) in src\BookTranslator.App\Services\JobService.cs:line 343
09:36:37 Information BookTranslator.App.Services.JobService: Full job of german-translation: Access to the path is denied.
```

## Analysis (Phase 1)

- `AtomicFile.WriteAllText` writes `<path>.tmp`, then `File.Move(tmp, path, overwrite: true)` (Win32 `MoveFileEx`).
  `MoveFileEx` cannot replace a destination that another handle holds open; it fails with `ERROR_ACCESS_DENIED`,
  which .NET maps to `UnauthorizedAccessException`. Not a permission problem.
- `RunTab.razor` (`OnChangedAsync` → `LoadAsync`) re-reads `run.json` on a background thread on every progress
  event of a running job, while `TranslationRun` saves the manifest after every chunk. `Json.Read` uses
  `File.ReadAllText` (`FileShare.Read`). When the two overlap, the save throws and the whole job fails.
- Third parties (Defender, Windows Search indexer) opening the file briefly can cause the same failure.
- Other atomic-written files read concurrently by the UI or the job: `project.json`, `queue.json`, chunk files,
  glossary, source markdown, app settings, profiles.

## Experiment (2026-12-09, Windows 10.0.26300, NTFS)

Destination held open by a reader, then the temp file is moved over it:

| Replace call | Reader share mode | Result |
|---|---|---|
| `File.Move(tmp, path, overwrite: true)` | `Read` | `UnauthorizedAccessException` (the bug) |
| `File.Move(tmp, path, overwrite: true)` | `ReadWrite \| Delete` | `UnauthorizedAccessException` |
| `File.Replace(tmp, path, null)` | `Read` | `IOException` (sharing violation) |
| `File.Replace(tmp, path, null)` | `ReadWrite \| Delete` | OK, content replaced |

So a more permissive reader alone does not help with `File.Move`; `File.Replace` plus `FileShare.Delete` on the
reader side does. `File.Replace` needs an existing destination (first write still needs `File.Move`).

## Stress test (Phase 1b spec review, 2026-12-09)

One process swapping `run.json` in a loop for 4 s, another reading it in a loop (two runs each; details in
`spec-review.md` §1):

| Writer | Writer failures | Reader failures (reader shares `ReadWrite \| Delete` unless noted) |
|---|---|---|
| `File.Replace(tmp, path, null)` | 0 | 1370–3029 `FileNotFoundException` + 162–377 sharing violations |
| `File.Move(tmp, path, overwrite: true)`, no retry | ~50 % `UnauthorizedAccessException` | 0 |
| `File.Move` + D2 retry, reader sharing only `Read` | 0 after retry | 22 sharing violations of ~36 700 |

`ReplaceFile` leaves windows where the target is missing or held unshared, and can fail half way (Win32 1176/1177)
leaving the target missing. `MoveFileEx` renames in one step.

## Decisions

- **D1 — revised after the spec review (2026-12-09):** the writer keeps `File.Move(temp, path, overwrite: true)` inside
  the D2 retry; every reader of an atomic-written file opens it through `AtomicFile.OpenRead` / `ReadAllText` with
  `FileShare.ReadWrite | FileShare.Delete`. `File.Replace` is not used (stress test above). Supersedes the first D1
  (option C with `File.Replace`).
- **Spec review:** all findings R1–R13 of `spec-review.md` accepted, including the revised rule wording.
- **D2 — Retry (2026-12-09):** 5 attempts, waits of 50, 100, 200, 400 ms (~0.75 s in all). Only lock-type errors
  are retried; when the budget is spent the last exception is rethrown unchanged. Tests use real timing; a test hook
  for the delays only if the suite gets noticeably slower.
- **Example Mapping (2026-12-09):** yes.
- **Out of scope, parked:** the job surviving a failed manifest save; throttling the Run tab's manifest reloads;
  the pre-existing two-writer race on `project.json` (`ProjectStore.WithRecordedHash` during an upload vs the job
  saving the translated title, both using `project.json.tmp`).
