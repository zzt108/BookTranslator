# DRY and SOLID — DRY SOLID refactor, part 2

Phase 6 analysis, 2026-12-12. Scope: the production code in `git diff main` on `feature/dry-solid-part-2` (working
tree): `JobRunner`, `JobService`, `ProgressMeter`, `GlossaryFile`, `TranslationRun`, `RunSettings`, `RunManifest`,
`TranslationSource`, `ProjectService`, `NumberedLines`, `StringTableSource`, `ProfileStore`, `Program.cs`; plus the
code it calls or duplicates (`ChunkId`, `RunPlan`, `EngineService`, `RunTab.razor`). IDs continue part 1's series
(`DS1`–`DS11`), so they do not clash with `R<n>` (`review.md`) or `TQ<n>` (`test-quality.md`).

Abbreviations: DRY (Don't Repeat Yourself), SRP (Single Responsibility Principle), OCP (Open/Closed Principle), LSP
(Liskov Substitution Principle), ISP (Interface Segregation Principle), DIP (Dependency Inversion Principle), YAGNI
(You Aren't Gonna Need It).

## 1. Summary & verdict

Part 2 did what part 1 parked for it, and did it without a new abstraction that has one user:

- **SRP:** `JobService` (502 lines, was 609) keeps the queue; `JobRunner` (119 lines) runs one job. `ExecuteAsync`
  is cut into five named steps over one `RunState`.
- **DRY:** the remaining-time arithmetic has one home (`ProgressMeter`, two users), the glossary file one
  (`GlossaryFile`, five users), the source load one (`LoadSource`, seven users), the warning write one
  (`RunManifest.SetWarning`, four users), the "parse or refuse" of numbered lines one (`NumberedLines.TryParse`,
  five calls), the "profile not found" text one (`ProfileStoreGuards.Existing`), and the drift refusal one
  (`RunSettings.EnsureNoDrift`, three moments, one rule).
- **DIP:** `RunSettings` is injected instead of being created inside `JobService`.
- **LSP:** no new problem. The `as ILineRepairer` cast in `CheckLinesAsync` is S3, still parked.

What is left is small. Four Low findings, all about knowledge that sits next to the code this feature touched:
the job kind told twice (DS12), the warning key on the read side (DS13), the batch index in `StringTableSource`
(DS14), and `RunState` being half an object (DS15). One part 1 leftover (DS10) is still open.

**Verdict: nothing blocks the merge.** DS10, DS12, DS13 and DS14 are cheap and mechanical; they can ride along with
the `review.md` R1/R2 and `test-quality.md` follow-ups in one Phase 2 → 3 loop. DS15 is optional and sits at the same
spot as R1.

| # | Principle | Location | Severity |
|---|---|---|---|
| DS12 | consistency, OCP | `JobRequest` / `JobRunner.RunAsync` dispatch | Low |
| DS13 | DRY (knowledge) | run manifest warnings read with `GetValueOrDefault(id.ToString())` in 5 places | Low |
| DS14 | DRY | `StringTableSource`: `_batches[id.Index - 1]` 4× | Low |
| DS15 | cohesion | `TranslationRun.RunState` (speed rule split, warnings alias) | Low (pre-existing part) |
| DS10 | cohesion | `EngineService` still imports `Projects` (part 1) | Low, still open |

## 2. Part 1 findings, status

| # | Status | Note |
|---|---|---|
| DS1 `ProjectWriteGate` | parked | Own feature, Phase 1 first (behaviour change, `[HIGH]` output-lock gap). Unchanged. |
| DS2 `JobRunner` | done | As agreed (option A). `JobService` no longer depends on `ILlamaServerHost`, `TranslationRun`, `JobGate`. |
| DS4 glossary | done | `GlossaryFile`; `glossary.txt` occurs once in `src` (`ProjectPaths`). |
| DS5 `LoadSource` | done | Two private overloads, seven callers. |
| DS6 + S4 `IProfileReader` | parked | YAGNI decision of Phase 1. Unchanged. |
| DS9 (S3, S6, S7) | parked | Unchanged. |
| DS10 stale `Projects` using | **open** | `EngineService.cs:4` still has `using BookTranslator.Core.Projects;`; no type of that namespace is used in the file (checked against every public type in `Core/Projects`). |
| DS11 `Clone` via the guard | done | F4; the doc comment is corrected. |
| D1 (issue file) | write side done | `RunManifest.SetWarning`. The read side is DS13. |
| D5, D6/S2 | done | `TryParse`; `ProgressMeter` and the `ExecuteAsync` steps. |
| D2, D3 | parked | Not touched. |

## 3. Findings

### DS12 — The kind of a job is told twice: `Kind` and the optional fields (Low; consistency, OCP)

**Evidence.** `JobRequest` carries `Kind` and three optional fields (`Limit`, `Chunk`, `FromScratch`) whose presence
also means a kind. `JobRunner.RunAsync` reads both, for the same decision:

- `JobRunner.cs:35` and `:38` decide by `Kind` (drift check, needs the model);
- `JobRunner.cs:78` dispatches a retranslation by `job.Chunk is { } chunk`, `:83` a repair by `Kind`, and everything
  else falls through to `ExecuteAsync`, where `plan.IsTrial` again means `Limit is not null`.

Today the four constructions in `JobService` (`Trial`, `Retranslate`, `Repair`, `TakeNext`) are all consistent, so
nothing is wrong at run time. But `JobRequest` became **public** with this feature, and the record accepts states that
the dispatch silently reads in another way: `Kind = Retranslate` without a `Chunk` runs a **full run** (with the
drift check of a retranslation and no yield), and `Kind = Trial` without a `Limit` also runs a full run. Adding a fifth
kind means checking four places in two classes, one of which does not look at `Kind` at all.

**Proposal.** Make `Kind` the one discriminator in the dispatch:

```csharp
switch (job.Kind)
{
    case JobKind.Retranslate: /* job.Chunk ?? throw new InvalidOperationException("A retranslation names its chunk.") */
    case JobKind.Repair: ...
    default: /* Full, Trial: ExecuteAsync */
}
```

Weighed and rejected: static factories (`JobRequest.Trial(...)`, `.Retranslate(...)`) with a private constructor
would make the bad states unconstructible, but they add four members for four call sites, all in one class (YAGNI).
Cost: about six lines in `JobRunner.cs`; no behaviour change, the `Jobs.*` scenarios are the check. Benefit: one
discriminator, and a bad request fails loudly instead of running a full run.

### DS13 — The warning key is still known on the read side (Low; DRY of knowledge)

**Evidence.** D1 gave the warning *write* one home: `RunManifest.SetWarning` is now the only code that turns a
`ChunkId` into the dictionary key. The *reads* still do it themselves, five times:

- `ProjectService.cs:155`, `StringTableSource.cs:148`, `StringTableSource.cs:158`:
  `warnings.GetValueOrDefault(<id>.ToString())`;
- `TranslationRun.cs:272`, `TranslationSource.cs:100`:
  `RunManifest.Load(paths)?.Warnings.GetValueOrDefault(id.ToString())`.

And "the stored warnings, or none" is written three times: `ProjectService.cs:150`, `:167`, `TranslationRun.cs:73`
(`RunManifest.Load(paths)?.Warnings ?? []`).

The key is `ChunkId.ToString()`, which is `Path.GetFileNameWithoutExtension(FileName)`: a display and file-name format
that is also the **persisted** key in `run.json`. Anyone who changes `ChunkId.ToString()` (for the progress text, say)
would orphan the warnings of every run already on disk, and seven separate places would have to be found to see it.

**Proposal.** Two static members next to `SetWarning` in `RunManifest`:

```csharp
public static string? WarningOf(IReadOnlyDictionary<string, string> warnings, ChunkId id);
public static IReadOnlyDictionary<string, string> WarningsOf(ProjectPaths paths); // empty without a run
```

The five reads and the three "or none" lines use them; the key then lives only in `RunManifest`. `ExecuteAsync` keeps
its mutable `state.Warnings` (it writes). Cost: two one-line members, eight call sites. Benefit: the persisted key
format has one home, and D1 is finished on both sides.

### DS14 — "Chunk → batch" is written four times in `StringTableSource` (Low; DRY)

**Evidence.** The rule "a string table chunk's `Index` is the 1-based number of its batch" is spelled out as
`_batches[chunk.Id.Index - 1].Texts` in `CheckEdit` (`StringTableSource.cs:88`), `CheckLine` (`:106`) and
`RepairAsync` (`:170`), and as `batches[job.Chunk.Id.Index - 1].Texts` in the nested translator (`:277`). D5 touched
the first three methods right next to these lines.

**Proposal.** One private `IReadOnlyList<string> TextsOf(ChunkId id) => _batches[id.Index - 1].Texts;` for the three
methods of the class. The nested translator works over its own `batches` list; it may keep its line, or receive the
lookup, whichever reads better (one place either way). `StoredBatches` loops by position and stays. Cost: one member,
three call sites. Benefit: the off-by-one lives in one line. Small; worth it only because it rides along.

### DS15 — `RunState` is half a bag, half an object (Low; cohesion; the alias is pre-existing)

**Evidence.** The nested `RunState` (spec §3.2) encapsulates part of its rules and leaves the rest to its caller:

- **Speed is split.** `RunState.Count` keeps the speed sum and `AverageSpeed`; the fallback when the model reports no
  speed (`Tokens / elapsed` since `Started`) lives in `TranslationRun.ProgressOf` (`TranslationRun.cs:166-170`),
  which reads three of `RunState`'s properties to compute it. The speed rule has two homes, and `review.md` R1 (the
  `Started` timestamp) sits exactly on that seam.
- **The warnings are an implicit alias.** `RunState.Warnings` is the manifest's own dictionary
  (`manifest?.Warnings ?? []`). `AdvanceManifest` and `Finish` replace `Manifest` with `manifest with { ... }`,
  which copies the reference, so the warnings that `ExecuteAsync` sets on `state.Warnings` are saved only because the
  two stay the same object. Nothing in the code says so. The old loop had the same alias (`warnings =
  manifest?.Warnings`), so this part is not new, but the split now puts the setter and the save in different methods.

**Proposal.** (1) Move the fallback into `RunState` as `double? Speed(TimeSpan elapsed)` (or let it take the
`TimeProvider` it already receives), so `ProgressOf` asks one question. R1's fix (take `Started` after
`remainingWords`) then lands in the same class. (2) One comment on `Warnings`: "the manifest's own dictionary: saved
with every `Manifest` replacement". Not proposed: making every setter private. `Retries++` comes from the `ChunkJob`
retry callback and `Completed` / `Previous` from the loop; wrapping them in methods adds names, not rules (YAGNI).
Cost: about six lines. Benefit: the speed rule in one place, and an alias that a future reader cannot break by
accident. Optional.

## 4. Weighed and not a finding

- **`JobRunner` has ten dependencies and a 90-line `RunAsync`.** Each dependency is used, and they all serve one
  reason to change: how one job runs. The engine policy (ensure, restart once) and the four result messages each have
  one user; pulling them into classes would split one story across files (YAGNI).
- **`JobService` is still 502 lines.** What is left is the queue plus the project-job facade (`Drift`,
  `RestoreSettings`, `ResetRun`, `UnfinishedRuns`). The facade belongs here: `RestoreSettings` and `ResetRun` need
  `EnsureIdle`, which is the queue's knowledge, and `RunTab.razor:115` reads `IsBusyWith ? [] : Drift` from one
  service. `Drift` is a one-line pass-through, but moving it would make the page inject `RunSettings` next to
  `JobService` for one call.
- **`JobRunner` depends on concrete `TranslationRun`, `RunSettings` and `JobGate` (DIP).** They are Core policy
  classes whose I/O seams (`ILlmClient`, `IProjectStore`, `IProfileStore`, `ILlamaServerHost`) are already
  abstractions; the tests use the real classes over fakes. An interface each would have one implementation (YAGNI).
- **`JobOptions` is shared by the service and the runner (ISP).** Decided in spec §3.1 (each half has one user); the
  doc comment is `review.md` R2.
- **`GlossaryFile` is static.** Same style as `AtomicFile`, `ChunkStore` and `RunManifest.Load`; the test seam is the
  temp folder, as for the rest of the file layer.
- **`ProgressMeter` has two users, both in `TranslationRun`.** Still worth a type: the arithmetic was duplicated
  (D6), and the type is what keeps the "no estimate before the first unit" rule in one place.
- **`ExecuteAsync` and `RepairAsync` keep separate counters.** They count different things (chunks vs. lines, and a
  repair's `total` shrinks), so a shared `RunState` would mix two meanings.
- **The two starting reports `new RunProgress(0, total, "", null, null, 0)`.** Two lines of data; a
  `RunProgress.Starting(total)` factory would add a name, not knowledge.
- **`CheckLine` calls `TryParse` twice with the same message.** The second call is the read-back that refuses an empty
  text or a character XML cannot hold; it is a different check that happens to share the wording.
- **`NumberedLines.Parse` at `StringTableSource.cs:468` stays a `try`.** It catches one type, salvages and rethrows
  (spec §3.6).
- **Three drift checks (button, `EnsureQueueable`, run time).** One rule, one home (`RunSettings.EnsureNoDrift`),
  three moments by design.

## 5. Proposed order

1. **With this feature, one Phase 2 → 3 loop** (if the user agrees): DS10 (one line), DS12, DS13, DS14, together with
   `review.md` R1/R2 and the `test-quality.md` follow-ups (TQ-C1–C3, TQ1–TQ3). DS15 optional, in the same task as
   R1, because both touch `RunState`. No new scenario is needed for the DS items; the suite stays the check, with the
   `Jobs`, `Run` and `StringTable` filters green and their counts not 0.
2. **Backlog.** The parked items live only in feature folders today: DS1 (`ProjectWriteGate`), DS6 + S4
   (`IProfileReader`), D2 (`OutputFolder`), D3 (`SourceFormats`), S3, S6, S7, and the queue and engine coverage rows
   of part 1. None of them is in `.doc/plans-issues.md`. Once both parts are merged, a reader of the backlog will not
   find them. Proposal: one backlog entry per item, pointing at the feature folder that holds the evidence.
3. **Own feature, Phase 1 first:** DS1. Unchanged.

## 6. Diagram

Where the four findings sit in the as-built design (same components as `review.md` §5).

```plantuml
@startuml
left to right direction
package "Core/Jobs" {
  [JobService] as JS
  [JobRunner] as JR
}
package "Core/Translation" {
  [TranslationRun] as TR
  [RunState (nested)] as ST
  [ProgressMeter] as PM
  [RunManifest] as RM
}
package "Core/StringTables" {
  [StringTableSource] as STS
}
[ProjectService] as PS
JS --> JR : RunAsync(JobRequest)
JR --> TR : Execute / Retranslate / Repair
TR --> ST : loop state
ST --> PM : estimate
TR --> RM : SetWarning (write)
PS --> RM : warnings (read)
STS --> RM : warnings (read)
note right of JR : DS12 dispatch by Chunk and by Kind
note bottom of RM : DS13 key id.ToString() read in 5 places
note right of ST : DS15 speed fallback in ProgressOf;\nWarnings aliases Manifest.Warnings
note right of STS : DS14 _batches[id.Index - 1] 4x
@enduml
```
