# Review — Atomic write access denied bug (Phase 4)

Branch `bug/atomic-write-access-denied` vs `main` (commits `52d92e2`, `a3016cf`, plus the uncommitted test-review
follow-ups, todo tasks 7–9). Spec: `spec.md`. Reviewed 2026-12-09; re-run after Phase 3 of the follow-ups (second pass,
same day): the production diff (`src`) is unchanged since the first pass. Third pass (same day): working tree
unchanged since the second pass; build and suite re-run, one new nit (F6).

## 1. Summary & Verdict

The fix matches the spec: `AtomicFile.WriteAllText` keeps `File.Move(temp, path, overwrite: true)` and retries it
5 times (50/100/200/400 ms) on lock-type errors while the temp exists, deletes the temp and rethrows with `throw;` when
it gives up. `AtomicFile.OpenRead` / `ReadAllText` open with `FileShare.ReadWrite | FileShare.Delete`, and all five
read call sites named in the spec use them. Six new scenarios cover both rules.

- Specs suite: **451 passed, 0 failed**.
- `dotnet build BookTranslator.slnx`: fails with MSB3021 only because the running app locks
  `src/BookTranslator.App/bin` (same as the task 4 done note). App built to a scratch folder: **0 warnings, 0 errors**.

Second pass (todo tasks 7–9, test-only changes): the `Files.SharedRead` wording now covers the BOM example, a
`[BeforeStep]` hook reports an unexpected write failure as itself (checked with a temporary `throw` in
`WriteAllText`, reverted, `git diff src` empty), and a comment says what "A write waits for the app's read to end"
guards. Specs suite still **451 passed, 0 failed**; `Files` 6, `Meta` 21 green.

Third pass: `dotnet build BookTranslator.slnx` now succeeds in place (the app is no longer running): **0 warnings,
0 errors**. `dotnet test BookTranslator.slnx`: **451 passed, 0 failed** (includes `Meta`, so the overview matches the
new `Files.SharedRead` wording).

**Verdict: ready to merge once the manual check (todo task 6) is done.** No blocking or major findings; six minor/nit
findings below, all optional (F1 is fixed).

## 2. Spec Compliance Checklist

| Spec item | Status |
|---|---|
| §3 Swap with `File.Move(..., overwrite: true)`, 5 attempts, 50/100/200/400 ms, `Thread.Sleep` | ✅ |
| §3 Retry `UnauthorizedAccessException` + `IOException` except `DirectoryNotFound` / `DriveNotFound` / `PathTooLong`, only while temp exists | ✅ (`IsLock` + `File.Exists(temp)` in the filter) |
| §3 On give-up: delete temp best effort, `throw;` with original stack | ✅ (`DeleteQuietly` swallows only `IOException` / `UnauthorizedAccessException`) |
| §3 `OpenRead` share `ReadWrite \| Delete` | ✅ |
| §3 `ReadAllText` via `StreamReader`, UTF-8 + BOM detection | ✅ |
| §3 Class summary states the read/write contract | ✅ |
| §2 Call sites: `Json.Read`, `QueueFile.Load`, `ChunkStore.Read`, `RunPlan.ReadGlossary`, `ProjectService.ReadGlossary` | ✅ all five; `grep File.ReadAllText src` returns none |
| §2 "Not changed, checked" readers (`Rdr2StringTableFormat`, `StringTableFormats.Detect`, `ProjectStore` source hash, `Logs.razor`) | ✅ none of them reads an `AtomicFile`-written file |
| §5 `Files.AtomicWrite` examples 1–3 | ✅ 3 scenarios |
| §5 `Files.SharedRead` examples 1–3 | ✅ 3 scenarios |
| §5 Reuse `Then the file {} holds {}`, no redefinition | ✅ |
| §5 `[AfterScenario]` disposes the held stream | ✅ `ReleaseHeldFile` |
| §5 `.doc/rules-overview.md` regenerated, `Meta` green | ✅ Files section, 75 ✅ |
| `.version/pr-12` marker committed | ✅ |
| Manual check (todo task 6) | ⏳ open, the user runs it |

Deviations (all recorded in todo done notes, none changes behaviour):

- Step wording `Given the file {} begins with a UTF-8 BOM, then the text {}` instead of `… holds {} after a UTF-8 BOM`
  (ambiguity with `the file {} holds {}`).
- Share-mode and app-reading steps take `{string}` instead of `{}` (ambiguity with the timed `… for {int} ms` forms).
- `OpenRead` / `ReadAllText` landed in task 2 (the class summary `cref`s them), scenarios in task 3.

## 3. Findings

| ID | Severity | Where | Finding | Recommendation |
|---|---|---|---|---|
| F1 | Nit — **fixed** (task 8) | `tests/BookTranslator.Specs/Steps/FileSteps.cs` | The `<summary>` "A foreign lock …" sat on `GivenFileWithBom`, not on `GivenOpenWithShare`. | Moved. |
| F2 | Minor | `FileSteps.GivenOpenWithShareFor`, `GivenAppReadingFor` | Silent-green risk: the release timer starts in the Given step. If the When step starts after 100 ms (a heavily loaded machine), the first `File.Move` succeeds and the scenario passes without exercising the retry. Today the gap is microseconds, and task 2 showed example 2 red before the fix, so the scenario does test the retry in practice. | Accept. Revisit only if a delay test hook (decision D2) is ever added; it could then count attempts. |
| F3 | Minor | `AtomicFile.WriteAllText` | Two branches have no scenario: a non-lock error (temp deleted, rethrown without retry) and a missing temp (not retried). Spec §5 did not ask for them; both are small and read correct. | Accept, or add one scenario to Phase 5 if run. |
| F4 | Info | `AtomicFile.WriteAllText`, `File.WriteAllText(temp, …)` | Writing the temp file itself is not retried. A program holding `<path>.tmp` (only possible for a leftover temp) still fails the write at once. Pre-existing and outside the spec (only the swap was in scope). | Accept; park in `plans-issues.md` only if it is ever seen in a log. |
| F5 | Nit | `FileSteps.cs` | One step file mixes `{}` + `TextArg` and `{string}` parameters. Justified by the ambiguity note, but the `{string}` steps do not accept `(null)` like the others. | Accept; a Phase 5 vocabulary point at most. |
| F6 | Nit | `FileSteps.ReportUnexpectedWriteFailure` (`[BeforeStep]`), `ReleaseHeldFile` (`[AfterScenario]`) | Reqnroll hooks without `[Scope]` are global: the new `[BeforeStep]` runs before every step of all 451 scenarios, not only `Files.feature`. Harmless today (`_error` is only set by this class's `When` step, and the unscoped `[AfterScenario]` already made Reqnroll create `FileSteps` and its `TempFolder` for every scenario, so no new cost of note), and it matches the other step classes (`OutputSteps`, `ProjectSteps`, `HealthSteps` hooks are unscoped too). | Accept; or add `[Scope(Feature = "Files")]` to both hooks if a step class ever gets an expensive constructor. |

No memory leak: every stream is in a `using` or disposed by the timer and again by `[AfterScenario]` (double
`Dispose` is safe). No concurrency regression: readers now share more, the writer only waits longer.

## 4. Recommended Follow-ups

1. Todo task 6: the user's manual check (full translation with the Run tab open, ≥ 50 chunks; OneDrive root if
   available). The third-pass build in place is fresh; if the app is restarted from another build, close it before
   rebuilding (the running instance locks `App/bin`).
2. Commit the test-review follow-ups (todo tasks 7–9, `.doc` files, `Files.feature`, `FileSteps.cs`,
   `rules-overview.md`); not committed yet, the user approves the message first.
3. Parked items from the issue file stay parked (job surviving a failed manifest save, Run tab reload throttling,
   two-writer race on `project.json`).

## 5. As-built Diagrams

The as-built design matches the spec diagrams (§6). No deviations. (The test-only follow-ups change no diagram.)

Writer flow, as built:

```plantuml
@startuml
start
:Directory.CreateDirectory (if missing);
:File.WriteAllText(path.tmp, UTF-8 no BOM);
:delay = 50 ms;
repeat
  :File.Move(tmp, path, overwrite: true);
  if (succeeded?) then (yes)
    stop
  endif
  if (attempt < 5 and IsLock(e) and File.Exists(tmp)?) then (yes)
    :Thread.Sleep(delay), then delay *= 2;
  else (no)
    :DeleteQuietly(tmp);
    :rethrow with the original stack;
    end
  endif
repeat while (next attempt)
@enduml
```

Readers and writers of atomic-written files, as built:

```plantuml
@startuml
component "AtomicFile.WriteAllText\n(retried Move)" as W
component "AtomicFile.ReadAllText\n(share ReadWrite | Delete)" as R
[TranslationRun / RunManifest] --> W : run.json, chunks
[JobService / QueueFile] --> W : queue.json
[ProjectService / ProjectStore] --> W : project.json, glossary
[Json.Read] --> R
[QueueFile.Load] --> R
[ChunkStore.Read] --> R
[RunPlan.ReadGlossary] --> R
[ProjectService.ReadGlossary] --> R
[RunTab.razor] ..> [Json.Read] : reload on progress
@enduml
```
