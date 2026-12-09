# Review: XML string table translation (Phase 4)

## Round 2 — follow-ups (2026-12-09)

Reviewed: commit `c0e0a93 fix: report an unrestorable layout drift and close the review findings` (tasks 23–32)
against round 1's findings below and `test-quality.md`; the branch as a whole against `main` (29 source files,
+1,051 / −149) re-checked for build and tests.

### R2.1 Summary & verdict

- Build: 0 errors, 0 warnings (the App built into a separate folder: the running app holds its `bin` DLLs, so the
  plain `dotnet build BookTranslator.slnx` fails with `MSB3021` on the copy step only).
- Tests: `dotnet test BookTranslator.slnx` → **445 passed, 0 failed** (round 1: 438; +7 scenarios / examples).
  `rules-overview.md` matches: `Run.SettingsDrift` 15 / 15, `StringTable.Fallback` 6 / 7, `NumberedLines` 2 / 11,
  `Rdr2Structure` 2 / 8, `UnknownFormat` 3 / 3.
- Every accepted round-1 finding is closed (table below). No High or Medium findings; one Low, two Nits, all new
  and all in the follow-up code.

**Verdict: ready to merge.** Open before merge: the rest of task 21 (warnings, output name, byte compare in the app),
or the user accepts it as is; the T1 rule wording stays unchanged until the user approves it. R2-F1 can be fixed now
(small) or parked in the backlog.

### R2.2 Round-1 findings

| Finding | Status | How it was closed |
|---|---|---|
| F1 Restore on an unfixable layout drift | ✅ | `RunRestore.From` takes `layoutOf` and compares the restored settings' layout with `was.SourceLayout`; two scenarios (reported / `ChunkWords` restored, nothing reported). In the app the note now has its own field (`_unrestored`), because the reload after a restore cleared `Error` before it was drawn (found while checking task 30). |
| F2 transport error while asking alone loses done strings | — accepted | by the spec; now at least tested (T4) |
| F3 table read on the UI thread / without a run | ✅ | `JobService.Drift` returns `[]` without `run.json`; `RunTab.LoadAsync` reads in `Task.Run`, one read at a time with a "stale" flag, and ignores results after `Dispose`. Triple read noted in the `NeedsModel` backlog item. |
| F4 fallback ladder gaps | ✅ | "A model lost while asking a string alone stops the run" (6 requests); "A batch of one…" asserts the warning. |
| F5 layout drift guards for Review Save / Translate again | ✅ | two `Run.SettingsDrift` scenarios; both assert nothing was stored (and no request for Translate again). |
| F6 Title tooltip mentions the EPUB | ✅ | `TitleHint` by source kind |
| F7 statistics recomputed | ✅ | three `Lazy<int>` |
| T1 invalid character in a response | ✅ (wording ⏳) | row `"[1] A\u0001"` → `"invalid character in 1"`; `Unescape` knows only `\u0001`. Rule description unchanged, waits for the user. |
| T2 "chunk N" with two meanings | ✅ | `chunk {int} is stored as` → `batch {int} is stored as`; `the run warns … for chunk` is used only by `Translation.feature` (book) now. |
| T3, T6–T10 | ✅ | Scenario Outline with "no warning"; system message sentence; exact `.epub` + `.md`; `the string table is refused` without the localized text; `0x1=` entry; root text row; plain path-note phrase. |
| T11 | — accepted | |

### R2.3 Findings

#### R2-F1 — Low — A failing drift read leaves "Checking the settings…" on the Run tab for good

`_drift` starts as `null` and is set only when `Task.Run` returns. When the read throws (the source file is missing
or unreadable, a glossary that cannot be read), `Try` shows the error, but `_drift` stays `null`: the tab says
"Checking the settings…" with no end and hides the Start / Schedule card. Before the change `_drift` started as `[]`,
so the card stayed. Starting would fail anyway (`EnsureNoDrift` reads the same files), so nothing is lost but the
wording is wrong.

Fix: when the read fails, set `_drift = []` (or a separate "could not check" state), so the error box is the only
message. No scenario (App only); check in the app by renaming the source file of a test project.

**Status: fixed** (`todo.md` task 33: `_drift ??= []` in the `finally` of `LoadAsync`; not checked in the running app).

#### R2-F2 — Nit — Restore still reads the table on the UI thread

`JobService.RestoreSettings` now calls `TranslationSources.LayoutHashOf`, which loads and batches the whole table
(0.6–1.5 s for the 21.8 MB file), inside the button's `Try` on the circuit. A button press, not a render loop, so
acceptable; `Task.Run` around `RestoreSettings` would match `LoadAsync`.

#### R2-F3 — Nit — `Given` after `When` in the new drift scenarios

"A changed batch plan refuses a Review edit / translating a batch again" change the source with a second
`Given a string table project with the texts "Beta"` after `When the book is translated`. It reads correctly, and no
existing phrase states "the source changed"; a later vocabulary tidy-up could add `the source text becomes …`.

### R2.4 Checked and fine

- `RunRestore`: a book's layout is `null` on both sides (also for an old `run.json`), so books never get the new line;
  the layout is computed on the restored settings (languages, `ChunkWords`), the profile does not take part in it.
- `RunTab.LoadAsync` runs on the circuit's sync context, so `_loading` / `_stale` need no lock; an exception resets
  `_loading` in `finally`; the slug is read per iteration, so a project switch during a read triggers one more read.
  `JobService.IsBusyWith` reads `Current` under its lock, safe from the thread pool.
- `Reset run` clears the restore note before reloading; a second Restore clears it first.
- `Lazy<T>` default mode is thread-safe; the values are only read after `Load`.

### R2.5 Diagram (as built): restore after a drift

Round 1's component diagram stands; its F1 and F3 notes are resolved as shown here.

```plantuml
@startuml
actor User
participant RunTab
participant JobService
participant RunRestore
participant TranslationSources
User -> RunTab : open Run tab
RunTab -> JobService : Drift(slug) [Task.Run]
JobService -> JobService : no run.json? return []
JobService -> TranslationSources : LayoutHashOf(project)
JobService --> RunTab : changed settings
note right of RunTab : R2-F1: a failure leaves\n_drift null ("Checking…")
User -> RunTab : Restore previous settings
RunTab -> JobService : RestoreSettings(slug)
JobService -> RunRestore : From(run, project, profiles, layoutOf)
RunRestore -> TranslationSources : layoutOf(restored)
note right of TranslationSources : R2-F2: reads the table\non the circuit
RunRestore --> JobService : restored + Unrestored lines
JobService --> RunTab : Unrestored
RunTab -> RunTab : reload project, show _unrestored
@enduml
```

## Round 1

Reviewed: working tree of `feature/xml-translation` against `main` (all Phase 3 work is still uncommitted; the only
commit on the branch is `8880963 docs: plan the XML string table translation`), compared with `spec.md` and
`todo.md` (tasks 1–20 and 22 done, 21 = the user's manual check, partly reported).

## 1. Summary & verdict

The design was built as specified: one seam (`ITranslationSource`) with `BookSource` and `StringTableSource`, a
generic string pipeline (`StringBatcher`, `NumberedLines`, `TokenCheck`, `StringTablePrompt`) and one format adapter
(`Rdr2StringTableFormat`). The book path moved behind the seam without behaviour change; the batch plan is guarded by
`RunFingerprint.SourceLayout`; upload validation, output assembly, Review Save and the UI follow §2–§3.

- Build: green, 0 errors (the only warning is `NETSDK1194`, caused by the review's own `-o` build option).
- Tests: `dotnet test BookTranslator.slnx` → **438 passed, 0 failed**. `rules-overview.md` lists every
  `StringTable.*` rule as ✅, `Projects.Storage` and `Run.SettingsDrift` updated.
- No High findings. One Medium (Restore after a layout drift that is not from `ChunkWords`), the rest Low / Nit.

**Verdict: ready to merge after the user's manual check (task 21) is finished**, with F1 either fixed (loop back to
Phase 2) or accepted. F2–F7 can be follow-ups or accepted as is.

## 2. Spec compliance checklist

| Spec item | Status | Note |
|---|---|---|
| D1 seam `ITranslationSource` / `IChunkTranslator`, `TranslationSources.Load` | ✅ | plus `EnsureSameLayout`, `SaveEdit`, `LayoutHashOf` (done notes) |
| `SourceChunk(Id, Text, Words, IsOversized)`, `OutputFiles(Files, NotDeleted, PathNote)` | ✅ | |
| `ChunkJob` contents | ✅ deviation | also carries `ILlmClient` and `RetryPolicy` (done note 1–5) |
| `TranslationRun` on the source; no title for a string table; estimate from `Words` | ✅ | |
| `ResponseCutOffException` subclass of `InvalidDataException` | ✅ deviation | `InvalidDataException` is sealed → derives from `Exception`; nothing in `src` catches the old type (done note 5) |
| D2 numbered lines, strict parse, fallback ladder | ✅ | `Parse` also refuses characters XML cannot hold (extra, good) |
| D3 distinct texts once, no-letter copy, no previous context | ✅ | |
| D5 own prompt + adapter notes + glossary | ✅ | |
| D6 `ChunkWords` 300 for `.xml`, max 40 strings | ✅ | |
| D7 byte-faithful write, refusals at upload, output name | ✅ | full English / German files round-trip byte-identical (task 20) |
| D8 UI: upload, Source / Review / Output tabs | ✅ | checked by the implementer in the browser pane with the fake model |
| D10 generic pipeline vs adapter split | ✅ | no RDR2 knowledge outside `Rdr2/` |
| H1 `SourceLayout` drift: run, output write, Review, Retranslate refuse | ✅ | see F1 for Restore, F5 for tests |
| `RunRestore` "a reset is the way out" for a layout drift | ⚠️ | F1 |
| M2 upload validation in `ReceiveAsync` | ✅ | |
| §4 hostile XML: default `XmlReader` settings | ✅ | in both `Detect` and `Read` |
| §4 load cost measured (≤ ~2 s) | ✅ | 1.5 s cold; see F3 for where it runs |
| §5 every rule has scenarios with the listed examples | ✅ | small gaps in F4, F5 |
| Task 21 manual check | ⏳ | translation quality reported; warnings, output name, byte compare in the app not yet |

## 3. Findings

### F1 — Medium — Restore reports success on a layout drift it cannot fix

`RunRestore.From` builds the fingerprint with the manifest's own `SourceLayout` (`was.SourceLayout`), so the layout
always "matches" and `Unrestored` stays empty. When the drift came from `ChunkWords`, restoring `ChunkWords` really
fixes it. When it came from anything else (a new app version that batches differently, a changed token pattern), the
Run tab says everything was restored, reloads, and still shows `SourceLayout` as changed; pressing Restore again does
the same. The spec (§3 *The batch plan is guarded*) says a reset is the way out, but the user is never told.

Fix: in `JobService.RestoreSettings`, after saving the restored project, compute
`TranslationSources.LayoutHashOf(restored, paths)`; when it differs from `run.Fingerprint.SourceLayout`, add an
`Unrestored` line such as "The batches of the string table changed (new app version); reset the run." One scenario
under `Run.SettingsDrift`.

### F2 — Low — A transport error while asking strings alone throws away the batch's finished strings

By design (§3 *Fallback ladder*) a transport error fails the run and the batch is redone on resume. After a bad batch
answer, up to 40 strings are asked alone; a server crash at string 39 loses 38 answers and their retry pauses. Rare
and resumable, so accepted by the spec; recorded so it is a conscious choice. No change recommended now.

### F3 — Low — The string table is read on the UI thread and more often than needed

- `RunTab.Load` is synchronous and calls `Jobs.Drift` → `TranslationSources.LayoutHashOf` → reads and batches the
  whole table (0.6–1.5 s for the 21.8 MB file). It runs on first render and on every job-change event while another
  project's job reports progress, blocking that circuit each time.
- `JobService.Drift` reads the table even when there is no `run.json` (then `RunManifest.Drift` has nothing to compare).
- A full-run start reads the table three times (`EnsureNoDrift`, `NeedsModel`, `ExecuteAsync`), ~3–4.5 s.

Recommended: in `Drift`, return early when `RunManifest.Load(paths)` is null; move the RunTab load into `Task.Run`. The
"read three times" part belongs to the parked backlog item "`NeedsModel` reads twice"; add a line there.

### F4 — Low — Fallback: two ladder paths without a scenario

- A transport error on the last attempt **while asking a string alone** (spec §3: "fails the run too, not drawn") is
  not tested; only the batch-level HTTP error is.
- "A batch of one is not asked in smaller pieces" checks the request count and the stored line, but not the warning
  ("line 1: source text kept (…)").

### F5 — Low — Layout drift guards without a scenario

`Run.SettingsDrift` covers the run and the output rebuild. Not covered: Review Save (`StringTableSource.CheckEdit`
→ `EnsureSameLayout`), the Review list (`ProjectService.ReviewAsync`, App only) and `TranslationRun.RetranslateAsync`
(its new guard; `JobService.Retranslate` also checks drift, so the Core guard is a second line). Recommended: one
example for Review Save in `Run.SettingsDrift` (Core-testable through `TranslationSources.SaveEdit`), and one for
`RetranslateAsync`.

### F6 — Nit — Source tab tooltip of Title mentions the EPUB

For a string table the `Title` field's tooltip still says "The EPUB and the output file names use the translated
title…", which is not true for an `.xml` (the output name comes from the source file name).

### F7 — Nit — `StringTableSource` statistics are recomputed on every access

`DistinctTexts`, `CopiedUnchanged` and `Words` walk all 256,890 units (with a regex per unit) on each call. Today they
are read once per `AnalyzeAsync`, so it is harmless; a `Lazy` would keep it harmless if a page starts reading them in
a loop.

### Checked and fine (no finding)

- Misalignment: the mapping back goes through the batch's own text list and the strict parse; a stored chunk that does
  not parse leaves its strings in source text (`StringTable.Untranslated`).
- Edge whitespace: stored lines are trimmed; `WithEdgesOf` puts the source's edges back; no-letter texts never reach it.
- Structural mismatch inside the retried action: the `attempt` counter matches `RetryPolicy.Attempts`, so the last
  attempt returns the mismatched indices instead of throwing; cancellation (`OperationCanceledException`) is never
  caught as a bad answer.
- Hostile XML: default `XmlReader` settings (DTD prohibited) in `Detect` and `Read`; a character-reference line break
  is refused.
- Output cleanup deletes `.xml` only inside the project's own `output` folder (`ProjectPaths.Output`).
- Existing book `run.json` files: `SourceLayout` reads as null, no drift (scenario added).
- Fixtures are protected from line-end conversion by `Fixtures/.gitattributes`.

## 4. Recommended follow-ups

1. F1 — a Restore line for an unrestorable layout drift (Phase 2 → 3, small).
2. F3 — early return in `JobService.Drift`, RunTab load off the UI thread; note the triple read in the backlog item.
3. F4, F5 — the missing scenarios (can go with F1).
4. F6 — tooltip wording.
5. Finish task 21: warnings, output name and a byte compare of an untranslated rebuild in the app.
6. Commit the Phase 3 work (with `.version/pr-11`), after the user approves the message.

## 5. Diagrams (as built)

### Components

Matches the spec's component diagram; the differences are notes.

```plantuml
@startuml
skinparam componentStyle rectangle
package "BookTranslator.Core" {
  [TranslationRun] --> [TranslationSources]
  [TranslationSources] --> [BookSource]
  [TranslationSources] --> [StringTableSource]
  [TranslationRun] --> [RunFingerprint]
  [RunRestore] --> [RunFingerprint]
  [ProjectStore] --> [StringTableFormats]
  package "Generic string pipeline" {
    [StringTableSource] --> [StringBatcher]
    [StringTableSource] --> [NumberedLines]
    [StringTableSource] --> [TokenCheck]
    [StringTableSource] --> [StringTablePrompt]
    [StringTableSource] --> [StringTableFormats]
  }
  package "Format adapters" {
    [StringTableFormats] --> [Rdr2StringTableFormat]
  }
}
note right of [TranslationSources] : as built: also EnsureSameLayout,\nSaveEdit, LayoutHashOf
note left of [RunRestore] : F1: compares with the manifest's\nown SourceLayout, never reports it
package "BookTranslator.App" {
  [JobService] --> [TranslationRun]
  [JobService] --> [TranslationSources]
  [ProjectService] --> [TranslationSources]
}
note bottom of [JobService] : F3: Drift reads the whole table,\ncalled from RunTab on the UI thread
@enduml
```

### Translating one batch (fallback ladder)

Matches the spec's activity diagram.

```plantuml
@startuml
start
:Numbered lines [1]..[m];
:Ask the batch (RetryPolicy, 3 attempts);
note right: parse + structural check inside;\na mismatch throws until the last attempt
if (transport error on the last attempt?) then (yes)
  :Run fails (resumable);
  stop
endif
if (bad answer on the last attempt?) then (yes)
  if (batch of one?) then (yes)
    :Source text + warning;
  else (no)
    :Mark every string;
  endif
else (no)
  :Mark strings with a structural mismatch;
endif
while (a string is marked?) is (yes)
  :Ask it alone (3 attempts);
  note right: F2: a transport error here\nloses the strings already done
  if (still failing?) then (yes)
    :Source text + warning;
  endif
endwhile (no)
:Format tokens checked: warnings only;
:Store the lines, warning into run.json;
stop
@enduml
```

### Writing the output

```plantuml
@startuml
participant "ProjectService / TranslationRun" as Caller
participant StringTableSource
participant ChunkStore
participant Rdr2StringTableFormat as Format
Caller -> StringTableSource : WriteOutput(project, paths, store)
StringTableSource -> StringTableSource : EnsureSameLayout (run.json SourceLayout)
StringTableSource -> ChunkStore : read every stored batch
StringTableSource -> StringTableSource : parse; unreadable batch adds nothing
StringTableSource -> StringTableSource : OutputName.ForStringTable
StringTableSource -> Format : Write(path, document, textFor)
note right of Format : declaration by hand, XmlWriter LF,\nfull end tags, final newline as source,\nAtomicFile
StringTableSource -> StringTableSource : delete other .xml in output/
StringTableSource --> Caller : OutputFiles([xml], NotDeleted, PathNote)
@enduml
```
