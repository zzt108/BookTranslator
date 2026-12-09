# Spec — Atomic write access denied bug

Issue: `001 issue.md` (log, analysis, experiments, decisions). Spec review: `spec-review.md` (findings R1–R13, all
accepted 2026-12-09 and applied below).

## 1. Context & Goal

`AtomicFile.WriteAllText` replaces its target with `File.Move(temp, path, overwrite: true)` (Win32 `MoveFileEx`).
`MoveFileEx` cannot replace a file that another handle holds open, whatever share mode that handle uses, and fails
with `UnauthorizedAccessException`. The Run tab re-reads `run.json` on every progress event while the job saves it
after every chunk, so a translation job dies at random with "Access to the path is denied". Antivirus, indexer and
OneDrive scans of the file can cause the same failure.

Goal (decision D1 as revised after the spec review, R1):

1. The writer keeps `File.Move(temp, path, overwrite: true)` and retries it (decision D2): our readers hold the file for
   milliseconds, so a short wait always outlasts them; it also covers third-party programs. When the wait is spent,
   the last exception is rethrown unchanged. (`File.Replace` was measured to make concurrent readers fail with
   `FileNotFoundException` and sharing violations, so it is not used.)
2. Every reader of an atomic-written file opens it with `FileShare.ReadWrite | FileShare.Delete`, through one helper
   next to the writer, so a reader never fails while the writer swaps the file.

Not in scope (parked in the issue file): the job surviving a failed manifest save; throttling the Run tab's reloads;
the pre-existing two-writer race on `project.json` (§4).

## 2. Affected Files

Modify:

- `src/BookTranslator.Core/AtomicFile.cs` — retried swap, temp cleanup on failure, new `OpenRead` and `ReadAllText`.
- `src/BookTranslator.Core/Json.cs` — `Read` uses `AtomicFile.ReadAllText`.
- `src/BookTranslator.Core/Translation/QueueFile.cs` — `Load` uses `AtomicFile.ReadAllText`.
- `src/BookTranslator.Core/Translation/ChunkStore.cs` — `Read` uses `AtomicFile.ReadAllText`.
- `src/BookTranslator.Core/Translation/TranslationRun.cs` — `RunPlan.ReadGlossary` uses `AtomicFile.ReadAllText`.
- `src/BookTranslator.App/Services/ProjectService.cs` — `ReadGlossary` uses `AtomicFile.ReadAllText`.
- `.doc/rules-overview.md` — regenerated.

Create:

- `tests/BookTranslator.Specs/Features/Files.feature` — rules `Files.AtomicWrite`, `Files.SharedRead`.
- `tests/BookTranslator.Specs/Steps/FileSteps.cs` — the new steps of `Files.feature`.

Not changed, checked:

- `Rdr2StringTableFormat.Read` / `EndsWithNewline` and `StringTableFormats.Detect` read the user's source table, which
  `AtomicFile` never writes.
- `AppSettings`, `ProfileStore`, `ProjectStore`, `RunManifest` read through `Json.Read` and are covered by it.
  `JobService` and `RunTab.razor` need no change.
- `source.md` (`ProjectService.AnalyzeAsync`), the output Markdown (`ChunkedBook`) and the output string table
  (`Rdr2StringTableFormat.Write`) are written by `AtomicFile` but read by no code of the app; the retry protects their
  writes from an editor or Calibre holding them.
- Test steps that read atomic-written files with `File.ReadAllText` (`DriftSteps`, `MetadataSteps`, `ProjectSteps`,
  `QueueSteps`, `OutputSteps`, `StringTableSteps`) run after the write on one thread and need no change.

## 3. Architecture & Data Flow

### `AtomicFile` (static, Core)

```csharp
public const string TempExtension = ".tmp";
public static void WriteAllText(string path, string content);   // signature unchanged
public static FileStream OpenRead(string path);                  // new
public static string ReadAllText(string path);                   // new
```

`WriteAllText`:

1. Create the directory if missing (as today); write `path + ".tmp"` as UTF-8 without BOM (as today).
2. Swap with `File.Move(temp, path, overwrite: true)`, up to 5 attempts, waiting 50, 100, 200, 400 ms between them
   (`Thread.Sleep`; ~0.75 s in all).
3. Retried: `UnauthorizedAccessException`, and `IOException` other than `DirectoryNotFoundException`,
   `DriveNotFoundException` and `PathTooLongException` — only while the temp file still exists (a missing temp is a
   real error, not a lock).
4. When the swap gives up (an error that is not retried, or the last attempt): delete the temp file (best effort, its
   own failure ignored), then rethrow the exception with its original stack (`throw;` inside the catch).
   `MoveFileEx` either renames or leaves both files as they were, so the target keeps its old content.

`OpenRead`: `new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)`.

`ReadAllText`: `OpenRead`, read through a `StreamReader` with UTF-8 and BOM detection — the same result as
`File.ReadAllText`.

The class summary states the contract: files written by `WriteAllText` are read by `OpenRead` / `ReadAllText`.

### Call sites

`Json.Read`, `QueueFile.Load`, `ChunkStore.Read`, `RunPlan.ReadGlossary`, `ProjectService.ReadGlossary`:
`File.ReadAllText(path)` → `AtomicFile.ReadAllText(path)`. Their `File.Exists` checks and error handling stay.

### SOLID notes

- One class owns both sides of the file contract (retried swap, shared read); call sites keep a single line and learn
  nothing about share modes.
- No interface or injected clock for the delays: the class stays static like today, and the tests use real timing
  (decision D2). A test hook for the delays is added only if the suite gets noticeably slower.

## 4. Edge Cases & Risks

- **Reader during a swap.** `MoveFileEx` renames in one step: a reader that opens the file gets the old or the new
  content, never a missing file (measured: 0 reader failures in ~17 000 reads during ~1 000 swaps, reader sharing
  `ReadWrite | Delete`). A reader holding the file makes the writer wait (retry), not fail.
- **Real access errors look like locks.** A read-only target or a denied ACL also throws `UnauthorizedAccessException`;
  it is retried for ~0.75 s, then rethrown unchanged. Acceptable: the error reaches the user as before, only later.
- **Blocking wait.** `Thread.Sleep` blocks the caller for up to ~0.75 s, only when a lock is hit. Some callers run on
  the Blazor circuit (`SaveGlossary`, `ProjectService.Save`, `SaveTranslation`, `ProfileStore.Save`,
  `SettingsStore.Update`) and freeze that page for the wait; `JobService.Save` writes `queue.json` under the service's
  lock, so readers of `Jobs.Current` wait too. Accepted for a single-user app; no async change.
- **Temp file left behind.** Today a failed swap leaves `<path>.tmp`; now it is deleted when the swap gives up.
  `ChunkStore` still deletes stray temps on start (unchanged).
- **Concurrency of writers.** The temp name is shared, so two writers of the same file are not made safe and not
  claimed. One pre-existing case remains: `ProjectStore.WithRecordedHash` (an upload matching a legacy project without
  a source hash) can write `project.json` while that project's job saves its translated title. Rare; parked.
- **Cloud-synced projects root.** The default root under Documents is often OneDrive; its client opens new files to
  upload them. The retry covers it; checked once in the manual check if a OneDrive root is available.
- **Data already on disk.** Files with a UTF-8 BOM (e.g. a glossary saved by an external editor) read as before:
  `ReadAllText` detects the BOM like `File.ReadAllText`.
- **Culture, null, whitespace:** not involved; paths and content are passed through unchanged.

## 5. Verification Strategy — Rules & Examples

New feature file `tests/BookTranslator.Specs/Features/Files.feature`. Scenarios use the scenario's `TempFolder`. A
held-open file is released by a timer started in the Given step (`Task.Delay`, then `Dispose`) and disposed again in
an `[AfterScenario]` hook (double `Dispose` is safe), as `OutputSteps` does for its open file.

### Rules (wording approved by the user, 2026-12-09, revised after the spec review)

```gherkin
Rule: Files.AtomicWrite
  A file is written whole or not at all: a short lock, such as a program reading the file, is waited out, and a lock
  that outlasts the wait fails the write with the old content and no half-written file left.

Rule: Files.SharedRead
  Reading a file the app writes never keeps the app from replacing it for longer than the read takes, and reads it
  the way the app always has, with or without a UTF-8 BOM.
```

`Files.SharedRead` wording extended after the test review (`test-quality.md` T1, approved by the user 2026-12-09): the
BOM example had no sentence of the rule behind it.

### Example Mapping

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Files.AtomicWrite` | New | 1. target does not exist → written, content "new" · 2. target "old", open by another program with share `Read`, released after 100 ms → written, content "new" · 3. target "old", open by another program with share `Read` the whole time → the write fails with a lock error (`IOException` or `UnauthorizedAccessException`, not the message), content "old", no half-written file left (~0.75 s of real time) | – | `Files.feature` |
| `Files.SharedRead` | New | 1. target "old" held open by `AtomicFile.OpenRead` → another program can still open it for writing and rename it (fails if the helper shared only `Read`) · 2. target "old" held open by `AtomicFile.OpenRead`, released after 100 ms → a write succeeds, content "new" · 3. a file starting with a UTF-8 BOM and "old" → `AtomicFile.ReadAllText` returns "old" | – | `Files.feature` |

### Step vocabulary

Reused:

- `Then the file {} holds {}` (`QueueSteps.cs:111`) — reads `temp.File(name)`; the new Given steps write to the same
  place. Not redefined (an ambiguous binding otherwise).

New (final wording in Phase 3, quoted text cells), each because no existing step covers a file in the scenario's
temp folder:

- `Given the file {} holds {}` / `Given the file {} holds {} after a UTF-8 BOM` — set up the target.
- `Given the file {} is open in another program with the share {}` and `… for {int} ms` — a foreign lock; the existing
  `the file {} in the output folder is open in another program` is tied to the output folder and `FileShare.None`.
- `Given the app is reading the file {}` and `… for {int} ms` — a handle from `AtomicFile.OpenRead`.
- `When {} is written to the file {}` — `AtomicFile.WriteAllText`.
- `When the file {} is read` — `AtomicFile.ReadAllText`.
- `Then the write fails with a lock error`, `Then another program can write and rename the file {}`,
  `Then the text read is {}`.
- `Then no half-written file is left` — the vocabulary of `Run.Resume` ("half-written file").

Sketch:

```gherkin
Given the file "run.json" holds "old"
And the file "run.json" is open in another program with the share "Read" for 100 ms
When "new" is written to the file "run.json"
Then the file "run.json" holds "new"
And no half-written file is left
```

Also run: the full suite (`dotnet test BookTranslator.slnx`); regenerate `.doc/rules-overview.md`
(`UPDATE_RULES_OVERVIEW=1`) and keep the `Meta` scenarios green.

Manual check (after Phase 3): run a full translation with the Run tab open; the job no longer fails on the manifest
save. Once in a OneDrive-synced projects root if one is available.

## 6. Diagrams

Writer flow:

```plantuml
@startuml
start
:Create directory if missing;
:Write path.tmp (UTF-8, no BOM);
repeat
  :File.Move(tmp, path, overwrite);
  if (swap succeeded?) then (yes)
    stop
  endif
  if (lock-type error and tmp exists and attempts left?) then (yes)
    :Wait 50 / 100 / 200 / 400 ms;
  else (no)
    :Delete path.tmp (best effort);
    :Rethrow the exception;
    end
  endif
repeat while (next attempt)
@enduml
```

The race that is fixed:

```plantuml
@startuml
participant "TranslationRun\n(job thread)" as Job
participant "AtomicFile" as AF
participant "run.json" as File
participant "RunTab\n(Task.Run)" as Tab

Tab -> AF : ReadAllText(run.json)
AF -> File : open (share ReadWrite, Delete)
Job -> AF : WriteAllText(run.json)
AF -> File : write run.json.tmp
AF -> File : File.Move(tmp, run.json)
note right of File : locked by the reader:\nretry after 50 ms (failed the job before)
AF --> Tab : old content, handle closed
AF -> File : File.Move(tmp, run.json)
AF --> Job : done
Tab -> AF : next ReadAllText
AF --> Tab : new content
@enduml
```
