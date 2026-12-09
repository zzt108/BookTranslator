# Spec review — Atomic write access denied bug

Reviewed: `001 issue.md`, `spec.md`, and the code the spec names (`AtomicFile.cs`, `Json.cs`, `QueueFile.cs`,
`ChunkStore.cs`, `TranslationRun.cs`, `RunManifest.cs`, `ProjectService.cs`, `JobService.cs`, `RunTab.razor`), every
reader and writer found by grep in `src/`, and the step definitions in `tests/BookTranslator.Specs/Steps`.

## 1. Summary & verdict

**Verdict: needs changes before Phase 2.**

The diagnosis is right and the call-site list is nearly complete. Two things found by experiment change the design,
though:

1. **`File.Replace` moves the failure from the writer to the readers.** A stress test on this machine (one process
   replacing `run.json` in a loop for 4 s, another process reading it in a loop with
   `FileShare.ReadWrite | FileShare.Delete`, run twice) gave:

   | Writer | Writer failures | Reader failures |
   |---|---|---|
   | `File.Replace(tmp, path, null)` | 0 of 350 / 0 of 820 | 1370 `FileNotFoundException` + 162 `IOException` (sharing violation, 0x80070020) of ~33 000 reads; 3029 + 377 of ~25 000 in the second run |
   | `File.Move(tmp, path, overwrite: true)` | 854 of 1633 / 1188 of 2229 `UnauthorizedAccessException` (single attempt, no retry) | **0** of 17 455 / 17 473 |
   | `File.Move` + the D2 retry (5 attempts, 50/100/200/400 ms), reader with share `Read` | 0 of 143 failed after the retry (14 needed one) | 22 sharing violations of 36 673 (the reader did not share `Delete`) |

   So `ReplaceFile` has a window in which the target does not exist and a window in which it is held without
   sharing. The spec's §4 says this is "not known" and leaves it unhandled; it is real and frequent. With option C as
   written, the Run tab would show "Could not find file …run.json" in its error box during a run, and
   `ProjectStore.Load` could return null for a project whose `project.json` is being replaced.
2. **`ReplaceFile` with no backup name can fail half way** (Win32 `ERROR_UNABLE_TO_MOVE_REPLACEMENT` 1176 and
   `ERROR_UNABLE_TO_MOVE_REPLACEMENT_2` 1177): the target is gone and the new content is only in the temp file. If that
   happens on the last attempt, step 4 ("delete the temp file") deletes the only copy. That breaks the rule's own
   promise ("fails the write with the old content").

The simplest design that the measurements support is **`File.Move` plus the D2 retry, with readers opening through
`AtomicFile.ReadAllText` (`FileShare.ReadWrite | FileShare.Delete`)**: the writer never failed after the retry even
against a reader in a tight loop, and readers never failed. This changes decision D1, so it is the user's call
(finding R1). If the user keeps `File.Replace`, R2 and R3 become mandatory.

The other findings are smaller: an ambiguous step binding (R5), a `Files.SharedRead` example that cannot test the
helper's share mode (R4), some imprecise claims in §4 (R6, R7), and wording nits.

## 2. Findings

### R1 — major — §1, §3, §4, D1: `File.Replace` makes readers fail; `File.Move` + retry is simpler and measured better

**What is wrong.** §4 (spec.md:94-97) says whether `ReplaceFile` leaves a moment where the target is missing "is not
known", and decides "not handled". The experiment above shows readers get `FileNotFoundException` and sharing
violations during `File.Replace`, several per replace. Today's readers are not ready for that:

- `Json.Read` (Json.cs:19) catches only `JsonException`; a `FileNotFoundException` after the `File.Exists` check
  escapes. `RunTab.LoadAsync` (RunTab.razor:113-115) calls `RunManifest.Load` and `Jobs.Drift` on every progress
  event; the exception lands in `Try` (LiveComponent.cs:26-30) and shows in the error box during a run.
- `ProjectStore.Load` returns null through `Json.Read` (ProjectStore.cs:230) — if the read is changed to treat
  "not found" as null, a project would vanish from the list for a moment while the job saves its title
  (TranslationRun.cs:184).

With `File.Move`, readers sharing `ReadWrite | Delete` saw no failure at all, and the D2 retry was enough for the
writer even against a reader in a tight loop (0 failures after retry). The readers in this app hold the file for
milliseconds, so a 0.75 s retry budget is far more than needed. `File.Replace` only helps a reader that keeps the file
open longer than the retry budget *and* shares `Delete` — that is only our own readers, which never do that; third
parties (Defender, indexer) do not share `Delete` reliably, so the retry covers them either way.

**Recommended fix.** Ask the user to revisit D1: writer keeps `File.Move(temp, path, overwrite: true)` inside the D2
retry; readers keep `AtomicFile.ReadAllText` with `FileShare.ReadWrite | FileShare.Delete` (it removes the residual
reader-side sharing violations measured with share `Read`, and costs one line per call site). This drops the
replace-or-move branch, the `File.Exists` re-check, the 1176/1177 states (R2) and the attribute/ACL behaviour of
`ReplaceFile` from the design. Record the experiment in the issue file. If the user keeps `File.Replace`, apply R2
and R3 instead.

### R2 — major (blocker if `File.Replace` is kept) — §3 step 4, Rule `Files.AtomicWrite`: the final temp deletion can lose the file

**What is wrong.** spec.md:64-65: "After the last attempt fails: delete the temp file". `ReplaceFile` without a backup
name documents two partial failures: 1176 (the replaced file no longer exists, the replacement keeps its temp name) and
1177 (the replaced file exists under another name, the replacement keeps its temp name). .NET surfaces both as
`IOException`. On attempts 1-4 the next attempt sees the target missing and moves the temp in, which recovers. On
attempt 5 the spec deletes the temp, leaving neither `run.json` nor `project.json`: `Json.Read` returns null and the
project disappears from the list (ProjectStore.cs:230). The rule's "fails the write with the old content" is then
false.

**Recommended fix.** Only if `File.Replace` stays: after the last failure, delete the temp only when the target exists;
when the target is missing, try one `File.Move(temp, path)` and otherwise leave the temp in place (the error still
propagates). Add this to §4. With R1's `File.Move` design the problem does not arise (`MoveFileEx` either renames or
leaves both files as they were).

### R3 — major (only if `File.Replace` is kept) — §3 `ReadAllText`: readers need the same retry

**What is wrong.** See R1: with `File.Replace`, `FileNotFoundException` and sharing violations on the reader side are
routine, not hypothetical. `ReadAllText` in spec.md:67-68 has no retry.

**Recommended fix.** If `File.Replace` stays, `ReadAllText` retries on `FileNotFoundException` and on `IOException`
sharing violations with the same D2 schedule, and §5 gets an example for it. Callers keep their `File.Exists` checks,
so a genuinely missing file never reaches the retry.

### R4 — major — §5 `Files.SharedRead` example: it cannot test `ReadAllText`'s share mode

**What is wrong.** spec.md:127: "target "old" read by the app (`AtomicFile.ReadAllText` handle held open)".
`ReadAllText` (spec.md:67-68) opens, reads to the end and closes; it never hands out a handle. A step that "holds a
ReadAllText handle open" would have to open its own `FileStream` with a share mode it chooses, which is example 2 of
`Files.AtomicWrite` again. The scenario stays green if `ReadAllText` is later changed to `File.ReadAllText`
(silent green).

**Recommended fix.** Split the helper: `public static FileStream OpenRead(string path)` (the shared share mode) and
`ReadAllText` built on it. The `Files.SharedRead` scenario holds the stream from `AtomicFile.OpenRead`, then writes;
with R1's `File.Move` design the write must still succeed after the reader releases within the retry budget, so the
example becomes "held by `AtomicFile.OpenRead`, released after 100 ms → written". Alternatively assert the share mode
directly: while `AtomicFile.OpenRead` holds the file, another `FileStream` opened with `FileAccess.Write,
FileShare.ReadWrite | FileShare.Delete` succeeds (fails if the helper used `FileShare.Read`). Add one `ReadAllText`
example for content: a file starting with a UTF-8 BOM reads as the text without it (data already on disk, e.g. a
glossary saved by an external editor).

### R5 — major — §5 step sketch: `Then the file {} holds {}` already exists

**What is wrong.** QueueSteps.cs:111-113 binds `[Then("the file {} holds {}")]` (reads `temp.File(name)` with
`File.ReadAllText`). Defining the same phrase in a new `FileSteps.cs` makes Reqnroll report an ambiguous step binding,
and the spec states (spec.md:107-109) that new phrases are needed without listing this one as reused.

**Recommended fix.** Reuse the existing Then step (it already resolves the name in the scenario's `TempFolder`; the
new Given steps must write to the same `temp.File(name)`). The Given `the file {} holds {}` is a different keyword and
does not clash. For the temp check, prefer the existing vocabulary of Run.feature:119/133 ("half-written file"):
`And no half-written file is left` instead of "no temporary file is left". List the reused and new phrases in §5 with
a one-line reason for each new one.

### R6 — minor — §4 "Blocking wait": several waits happen on the circuit or under a lock

**What is wrong.** spec.md:90-91 says callers are "job thread, UI handlers via `Task.Run` or short saves". Verified:

- On the Blazor circuit's synchronization context (no `Task.Run`): `ProjectService.SaveGlossary` (GlossaryTab.razor:24
  via `Try`), `ProjectService.Save` (SourceTab.razor:218), `SaveTranslation` (ReviewTab.razor:97-99),
  `ProfileStore.Save` (Profiles.razor:145-156), `SettingsStore.Update`. A lock blocks that user's circuit for up to
  0.75 s.
- Under a lock: `JobService.Save` → `QueueFile.Save` runs inside `lock (_lock)` (JobService.cs:297-307, 496-499), so
  every reader of `Jobs.Current` / `Queue` (used during rendering, e.g. `Jobs.IsBusyWith`) waits too.
  `SettingsStore.Update` writes under its own lock (AppSettings.cs:69-74).

Acceptable for a single-user tray app and only when a lock is hit, but the spec should say so instead of implying
the waits are off the UI.

**Recommended fix.** Reword the bullet (diff below). No design change.

### R7 — minor — §4 "Concurrency of writers": the claim "do not exist today" is not quite true

**What is wrong.** spec.md:100-101. `ProjectStore.WithRecordedHash` (ProjectStore.cs:80-99), reached from
`FindBySource` on an upload (ProjectService.cs:62, `Task.Run`), writes `project.json` of a legacy project without
`SourceSha256`, while that project's job may be saving the translated title to the same file
(TranslationRun.cs:184). The comment at TranslationRun.cs:148 ("The UI cannot save a project while a job of it
exists") does not cover this path. Both writers use the same `project.json.tmp`; the second `File.WriteAllText(temp)`
fails with a sharing violation outside the retry, or one writer's swap finds the temp gone (`FileNotFoundException`,
not retried by design). Rare and pre-existing.

**Recommended fix.** State it as a known, pre-existing, out-of-scope race (and park it in the issue file), instead of
"do not exist today".

### R8 — minor — §2: atomic-written files that nothing in the app reads are not mentioned

**What is wrong.** §2 "Not changed, checked" (spec.md:41-43) does not cover three `AtomicFile.WriteAllText` targets:
`source.md` (ProjectService.cs:102; only shown as a path in SourceTab.razor:104), the output Markdown
(ChunkedBook.cs:96) and the output string table (Rdr2StringTableFormat.cs:95). No code in `src/` reads them, so no
change is needed, but they are exactly the files a user opens in an external editor or Calibre while a rebuild runs —
the retry is what protects them.

Also not mentioned: the test steps that read atomic-written files with `File.ReadAllText` (DriftSteps.cs:31,
MetadataSteps.cs:68, ProjectSteps.cs:87, QueueSteps.cs:113, OutputSteps.cs:230, StringTableSteps.cs:70). They run
after the write, single-threaded, so no change is needed.

**Recommended fix.** Add one sentence each to the "Not changed, checked" paragraph (diff below).

### R9 — minor — §3 vs §6: when is the temp file deleted?

**What is wrong.** §3 step 4 (spec.md:64) deletes the temp "after the last attempt fails". The writer-flow diagram
(spec.md:163-168) deletes it on every exit through the `else` branch, which also covers a non-retried error on attempt
1 (e.g. `DirectoryNotFoundException`). The two disagree on the non-retried case.

**Recommended fix.** Say "when the swap gives up (an error that is not retried, or the last attempt)" in §3, which
matches the diagram — subject to R2's "only when the target exists" if `File.Replace` stays.

### R10 — minor — §5 example 4: name what "the write fails" asserts

**What is wrong.** spec.md:126 example 4 "the write fails". With `File.Replace` the exception is `IOException`
(sharing violation), with `File.Move` it is `UnauthorizedAccessException`. A step that asserts one type breaks when
R1 is decided; a step that asserts "any exception" also passes on unrelated failures (e.g. a wrong path).

**Recommended fix.** The Then step asserts `IOException` or `UnauthorizedAccessException` (the two lock errors this
rule is about), not the message. Example 4 takes ~0.75 s of real time, as D2 accepts. Example 3's 100 ms release
against a 750 ms budget is a safe margin; the release must run on a timer (`Task.Delay` then `Dispose`) started in
the Given step, and the `[AfterScenario]` hook disposes the stream again (double `Dispose` is safe).

### R11 — minor — §4: cloud-synced project folders

**What is wrong.** The default projects root is `MyDocuments\BookTranslator` (AppSettings.cs `ProjectsRoot`), which is
often redirected to OneDrive; ChunkStore.cs:29-32 already works around OneDrive. The OneDrive client opens freshly
written files to upload them, which is one of the third-party locks the retry is for. If `File.Replace` is kept,
`ReplaceFile` on OneDrive placeholder files has not been tried.

**Recommended fix.** Add the case to §4 and run the manual check (spec.md:142-143) once in a OneDrive-synced projects
root if the user has one.

### R12 — nit — §2, §3: `TranslationRun.ReadGlossary` is `RunPlan.ReadGlossary`

**What is wrong.** spec.md:32 and :74 name `TranslationRun.ReadGlossary`; the method is on the `RunPlan` record in
TranslationRun.cs:16. Its callers are TranslationRun.cs:63, :200 and JobService.cs:230.

**Recommended fix.** Rename in the text (diff below).

### R13 — nit — §3 retry classification

**What is wrong.** spec.md:62-63 excludes `DirectoryNotFoundException` and `PathTooLongException` from the retried
`IOException`s. `DriveNotFoundException` is also an `IOException` that no wait cures. Harmless (0.75 s later, same
error).

**Recommended fix.** Optionally add it to the exclusion list.

## 3. Proposed spec changes

The rule wording belongs to the user: the `Files.AtomicWrite` / `Files.SharedRead` changes below are proposals only.

### If the user accepts R1 (`File.Move` + retry)

```diff
-Goal (decision D1, option C):
+Goal (decision D1 as revised after the spec review; see `spec-review.md` R1):
 
-1. The writer replaces an existing target with `File.Replace` (Win32 `ReplaceFile`), which succeeds while a reader
-   holds the target with `FileShare.Delete`; a missing target is still created with `File.Move`.
-2. Every reader of an atomic-written file opens it with `FileShare.ReadWrite | FileShare.Delete`, through one helper
-   next to the writer.
-3. A short retry (decision D2) waits out a lock the share mode cannot prevent: a third-party program, a reader that
-   was missed. When the wait is spent, the last exception is rethrown unchanged.
+1. The writer keeps `File.Move(temp, path, overwrite: true)` and retries it (decision D2): our readers hold the file
+   for milliseconds, so a short wait always outlasts them; it also covers third-party programs. When the wait is
+   spent, the last exception is rethrown unchanged. (`File.Replace` was measured to make concurrent readers fail with
+   `FileNotFoundException` and sharing violations, so it is not used.)
+2. Every reader of an atomic-written file opens it with `FileShare.ReadWrite | FileShare.Delete`, through one helper
+   next to the writer, so a reader never fails while the writer swaps the file.
```

```diff
-2. Swap, up to 5 attempts, waiting 50, 100, 200, 400 ms between them (`Thread.Sleep`; ~0.75 s in all):
-   - target exists → `File.Replace(temp, path, destinationBackupFileName: null)`;
-   - target missing → `File.Move(temp, path, overwrite: true)` (`overwrite` covers a target created in between).
-   The existence check runs again on every attempt.
+2. Swap with `File.Move(temp, path, overwrite: true)`, up to 5 attempts, waiting 50, 100, 200, 400 ms between them
+   (`Thread.Sleep`; ~0.75 s in all).
 3. Retried: `UnauthorizedAccessException`, and `IOException` other than `DirectoryNotFoundException` and
    `PathTooLongException` — only while the temp file still exists (a missing temp is a real error, not a lock).
-4. After the last attempt fails: delete the temp file (best effort, its own failure ignored), then rethrow the last
-   exception with its original stack (`throw;` inside the catch of the last attempt).
+4. When the swap gives up (an error that is not retried, or the last attempt): delete the temp file (best effort, its
+   own failure ignored), then rethrow the exception with its original stack (`throw;` inside the catch).
 
-`ReadAllText`: `new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)`,
-read through a `StreamReader` with UTF-8 and BOM detection — the same result as `File.ReadAllText`.
+`OpenRead`: `new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)`.
+`ReadAllText`: `OpenRead`, read through a `StreamReader` with UTF-8 and BOM detection — the same result as
+`File.ReadAllText`.
```

```diff
-- **`File.Replace` attributes.** `ReplaceFile` keeps the target's attributes and ACL and its creation time. Same
-  folder, same volume, so no cross-volume failure.
-- **Reader during a replace.** A reader that opened the old file keeps reading the old content to the end; the next
-  read gets the new one. Whether `ReplaceFile` leaves a moment where the target is missing (so `File.Exists` true, then
-  `FileNotFoundException` on open) is not known. Not handled; if it shows up, `Json.Read` would treat it like a missing
-  file. Watched in Phase 3 by the scenarios, not a stress test.
+- **Reader during a swap.** `MoveFileEx` renames in one step: a reader that opens the file gets the old or the new
+  content, never a missing file (measured: 0 reader failures in ~17 000 reads during ~1 000 swaps, reader sharing
+  `ReadWrite | Delete`). A reader holding the file makes the writer wait (retry), not fail.
```

### Whichever writer is chosen

```diff
-- **Blocking wait.** `Thread.Sleep` blocks the caller for up to ~0.75 s, only when a lock is hit. Callers are
-  synchronous today (job thread, UI handlers via `Task.Run` or short saves); no async change.
+- **Blocking wait.** `Thread.Sleep` blocks the caller for up to ~0.75 s, only when a lock is hit. Some callers run on
+  the Blazor circuit (`SaveGlossary`, `ProjectService.Save`, `SaveTranslation`, `ProfileStore.Save`,
+  `SettingsStore.Update`) and freeze that page for the wait; `JobService.Save` writes `queue.json` under the
+  service's lock, so readers of `Jobs.Current` wait too. Accepted for a single-user app; no async change.
```

```diff
-- **Concurrency of writers.** Two writers of the same file in one process do not exist today (the job owns `run.json`,
-  the UI writes other files); the temp name is shared, so this is not made safe and not claimed.
+- **Concurrency of writers.** The temp name is shared, so two writers of the same file are not made safe and not
+  claimed. One pre-existing case remains: `ProjectStore.WithRecordedHash` (an upload matching a legacy project
+  without a source hash) can write `project.json` while that project's job saves its translated title. Rare; parked.
+- **Cloud-synced projects root.** The default root under Documents is often OneDrive; its client opens new files to
+  upload them. The retry covers it; checked once in the manual check if a OneDrive root is available.
```

```diff
 Not changed, checked: `Rdr2StringTableFormat.Read` / `EndsWithNewline` and `StringTableFormats.Detect` read the
 user's source table, which `AtomicFile` never writes. `AppSettings`, `ProfileStore`, `ProjectStore`, `RunManifest`
 read through `Json.Read` and are covered by it. `JobService`, `RunTab.razor` need no change.
+`source.md` (`ProjectService.AnalyzeAsync`), the output Markdown (`ChunkedBook`) and the output string table
+(`Rdr2StringTableFormat.Write`) are written by `AtomicFile` but read by no code of the app; the retry protects their
+writes from an editor or Calibre holding them. Test steps that read atomic-written files with `File.ReadAllText`
+run after the write on one thread and need no change.
```

```diff
-- `src/BookTranslator.Core/Translation/TranslationRun.cs` — `ReadGlossary` uses `AtomicFile.ReadAllText`.
+- `src/BookTranslator.Core/Translation/TranslationRun.cs` — `RunPlan.ReadGlossary` uses `AtomicFile.ReadAllText`.
```

```diff
-`Json.Read`, `QueueFile.Load`, `ChunkStore.Read`, `TranslationRun.ReadGlossary`, `ProjectService.ReadGlossary`:
+`Json.Read`, `QueueFile.Load`, `ChunkStore.Read`, `RunPlan.ReadGlossary`, `ProjectService.ReadGlossary`:
```

### §5 — examples and steps (rule wording: proposal only, the user decides)

```diff
-| `Files.AtomicWrite` | New | 1. target does not exist → written, content "new" · 2. target "old", open with share `ReadWrite, Delete` the whole time → written, content "new" · 3. target "old", open with share `Read`, released after 100 ms → written, content "new" · 4. target "old", open with share `Read` the whole time → the write fails, content "old", no `.tmp` left | – | `Files.feature` |
-| `Files.SharedRead` | New | 1. target "old" read by the app (`AtomicFile.ReadAllText` handle held open) → a write succeeds, content "new" | – | `Files.feature` |
+| `Files.AtomicWrite` | New | 1. target does not exist → written, content "new" · 2. target "old", open with share `Read`, released after 100 ms → written, content "new" · 3. target "old", open with share `Read` the whole time → the write fails with a lock error (`IOException` or `UnauthorizedAccessException`), content "old", no half-written file left | – | `Files.feature` |
+| `Files.SharedRead` | New | 1. target "old" held open by `AtomicFile.OpenRead` → another program can still open it for writing with share `ReadWrite, Delete` (fails if the helper shared only `Read`) · 2. target "old" held open by `AtomicFile.OpenRead`, released after 100 ms → a write succeeds, content "new" · 3. a file starting with a UTF-8 BOM and "old" → `AtomicFile.ReadAllText` returns "old" | – | `Files.feature` |
```

```diff
 Given the file "run.json" holds "old"
 And the file "run.json" is open for reading with the share "Read" for 100 ms
 When "new" is written to the file "run.json"
-Then the file "run.json" holds "new"
-And no temporary file is left
+Then the file "run.json" holds "new"          # existing step, QueueSteps.cs:111 (reused, not redefined)
+And no half-written file is left              # vocabulary of Run.Resume ("half-written file")
```

Proposed rule wording (only if R1 is accepted; the current text speaks of "a program that only reads it does not stop
the write", which with `File.Move` holds through the wait, not instantly):

```diff
 Rule: Files.AtomicWrite
-  A file is written whole or not at all: a program that only reads it does not stop the write, a short lock is
-  waited out, and a lock that outlasts the wait fails the write with the old content and no temporary file left.
+  A file is written whole or not at all: a short lock, such as a program reading the file, is waited out, and a lock
+  that outlasts the wait fails the write with the old content and no half-written file left.
 
 Rule: Files.SharedRead
-  Reading a file the app writes never stops the app from replacing it.
+  Reading a file the app writes never keeps the app from replacing it for longer than the read takes.
```
