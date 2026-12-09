# Todo — A translation job dies with "Access to the path is denied" while saving run.json

Spec: `spec.md` (this folder; spec review `spec-review.md`, all findings applied). Branch:
`bug/atomic-write-access-denied` (from `main`). Rules: `Files.AtomicWrite`, `Files.SharedRead` (both new) in
`tests/BookTranslator.Specs/Features/Files.feature`; steps in `tests/BookTranslator.Specs/Steps/FileSteps.cs`.
Production change in `src/BookTranslator.Core/AtomicFile.cs` and five read call sites.

- [x] **1. Feature file, steps and the guard for today's write.** Create `Files.feature` with both `Rule:` blocks and
  their approved descriptions (spec §5), and `FileSteps.cs` (uses the scenario's `TempFolder`; an `[AfterScenario]`
  hook disposes any held stream). Steps: `Given the file {} holds {}`, `When {} is written to the file {}`,
  `Then no half-written file is left`; reuse `Then the file {} holds {}` (`QueueSteps.cs:111`), do not redefine it.
  Scenario: "A file that does not exist is written" (example 1). It passes on today's code.
  Add the `.version/pr-<N>` marker created in Phase 2 to this task's commit.
  Rule: `Files.AtomicWrite` (example 1) · Feature: `Files.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Files"` green, count not 0; `Meta`
  scenarios green (a `Rule:` with a scenario, ID format); `git diff --stat src` empty.
  **Done note:** `Files.SharedRead` Rule block added in task 3 (a Rule without a scenario turns the overview red); `_held` field added in task 2 (unused field fails the build).

- [x] **2. The write waits out a short lock and fails cleanly on a long one.** First the scenarios, then the fix.
  New steps: `Given the file {} is open in another program with the share {}` and its `… for {int} ms` form (a
  `FileStream` with the named `FileShare`; the timed form starts `Task.Delay` then `Dispose`),
  `Then the write fails with a lock error` (the `When` step catches the exception; asserts `IOException` or
  `UnauthorizedAccessException`, not the message). Scenarios: "A short lock is waited out" (example 2) and "A lock
  that outlasts the wait fails the write and keeps the old content" (example 3: lock error, holds "old", no
  half-written file left). Run them: example 2 red on today's code (output shown); example 3 red on the
  half-written-file check.
  Then in `AtomicFile.WriteAllText`: `File.Move(temp, path, overwrite: true)` in up to 5 attempts with
  `Thread.Sleep` 50, 100, 200, 400 ms; retry `UnauthorizedAccessException` and `IOException` except
  `DirectoryNotFoundException`, `DriveNotFoundException`, `PathTooLongException`, only while the temp exists; when the
  swap gives up, delete the temp (best effort) and `throw;`. Class summary states the read/write contract (spec §3).
  Rule: `Files.AtomicWrite` (examples 2, 3) · Feature: `Files.feature`.
  **Verification:** both scenarios red before the fix, green after; `--filter "Description=Files"` green, count not
  0; example 3 takes under ~1.5 s.

- [x] **3. The app's own read never holds up a write.** New `AtomicFile.OpenRead` (`FileShare.ReadWrite |
  FileShare.Delete`) and `AtomicFile.ReadAllText` (on `OpenRead`, `StreamReader` with UTF-8 and BOM detection).
  New steps: `Given the app is reading the file {}` and its `… for {int} ms` form (a stream from
  `AtomicFile.OpenRead`), `Given the file {} holds {} after a UTF-8 BOM`, `When the file {} is read`,
  `Then another program can write and rename the file {}` (opens with `FileAccess.Write` and
  `FileShare.ReadWrite | FileShare.Delete`, then `File.Move` to another name), `Then the text read is {}`.
  Scenarios: "The app's read lets another program write and rename the file" (example 1), "A write waits for the
  app's read to end" (example 2), "A file with a BOM reads without it" (example 3).
  Rule: `Files.SharedRead` (examples 1–3) · Feature: `Files.feature`.
  **Verification:** example 1 red when `OpenRead` is temporarily given `FileShare.Read` (checked once, then
  reverted; noted in the done note); `--filter "Description=Files"` green, count not 0.
  **Done note:** `OpenRead` / `ReadAllText` were already added in task 2 (the class summary crefs them); task 3 added the scenarios. Example 1 checked red with `OpenRead` on `FileShare.Read` (error: file used by another process), then reverted. Share args use `{string}` to avoid ambiguity with the timed step forms; the BOM step reads "begins with a UTF-8 BOM, then the text" because "holds" would clash with `the file {} holds {}`.

- [x] **4. Every reader of an atomic-written file uses the shared read.** Replace `File.ReadAllText(path)` with
  `AtomicFile.ReadAllText(path)` in `Json.Read`, `QueueFile.Load`, `ChunkStore.Read`, `RunPlan.ReadGlossary`
  (`TranslationRun.cs`), `ProjectService.ReadGlossary`. `File.Exists` checks and error handling stay. No new
  scenario: the behaviour is the rules' and the existing scenarios cover these readers.
  **Verification:** `grep -rn "File.ReadAllText" src` lists none of the five sites; `dotnet build BookTranslator.slnx`
  without new warnings; `dotnet test BookTranslator.slnx` green.
  **Done note:** the running app locks `src/BookTranslator.App/bin`, so `dotnet build BookTranslator.slnx` fails at the copy step (MSB3021, not a code error). Checked instead: App built to a scratch folder, 0 warnings / 0 errors, same as baseline; Specs suite green.

- [x] **5. Rules overview and full suite.** Regenerate with
  `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.
  **Verification:** `.doc/rules-overview.md` lists `Files.AtomicWrite` and `Files.SharedRead`; `dotnet test
  BookTranslator.slnx` green including `Meta`.

- [ ] **6. Manual check (the user runs it).** Start the app, run a full translation with the Run tab open until at
  least 50 chunks are saved; the job does not fail on the manifest save. Once more in a OneDrive-synced projects root
  if one is available. Record the result here.
  **Verification:** the user confirms; no "Access to the path is denied" in the log.
  **Parked (2026-12-09):** not run yet; listed in `.doc/plans-issues.md` under "Waiting for a manual check".

## Test review follow-ups (`test-quality.md`, accepted 2026-12-09)

- [x] **7. `Files.SharedRead` wording covers the BOM example (T1).** Replace the `Rule: Files.SharedRead` description
  in `Files.feature` with the approved wording (spec §5): "Reading a file the app writes never keeps the app from
  replacing it for longer than the read takes, and reads it the way the app always has, with or without a UTF-8 BOM."
  Regenerate the overview with
  `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.
  Rule: `Files.SharedRead` · Feature: `Files.feature`.
  **Verification:** `.doc/rules-overview.md` shows the new wording; `--filter "Description=Meta"` green;
  `--filter "Description=Files"` green, count 6.

- [x] **8. An unexpected write failure is reported as itself (T3).** In `FileSteps`, a `[BeforeStep]` hook: when
  `_error` is set and the step about to run is not `Then the write fails with a lock error`, fail with a message that
  names the write and carries `_error` (inner exception / its message). `ThenLockError` clears or marks `_error` as
  asserted. No new step phrase. Same file, ride-along: move the misplaced `<summary>` "A foreign lock …" from
  `GivenFileWithBom` to `GivenOpenWithShare` (review F1).
  Rule: `Files.AtomicWrite`, `Files.SharedRead` (all write scenarios) · Feature: `Files.feature`.
  **Verification:** temporarily make `AtomicFile.WriteAllText` throw an `InvalidOperationException` first thing:
  "A file that does not exist is written" fails with that exception in the message (not "file not found" or
  "expected \"new\""); revert, show `git diff src` empty; `--filter "Description=Files"` green, count 6.
  **Done note:** probe `throw` in `WriteAllText` made all three write scenarios fail with "The write failed unexpectedly: InvalidOperationException: TEMP-PROBE" (the lock-error scenario via the `ThenLockError` assertion, which names the actual exception); reverted, `git diff src` empty. `ThenLockError` sets `_error = null` after asserting, so the following steps run normally. The probe needed `if (path.Length > 0) throw …` (a bare `throw` is an unreachable-code build error).

- [x] **9. Say what "A write waits for the app's read to end" guards (T2).** A Gherkin `#` comment above the scenario:
  it guards the retry; `MoveFileEx` is blocked by any open handle whatever its share mode, so the share mode of
  `AtomicFile.OpenRead` is checked by "The app's read lets another program write and rename the file". No code change.
  Rule: `Files.SharedRead` · Feature: `Files.feature`.
  **Verification:** `--filter "Description=Files"` green, count 6; `dotnet test BookTranslator.slnx` green
  (overview unchanged by a comment: `Meta` green).
