# Spec review — DRY SOLID refactor, part 2

Phase 1b. Inputs: `001 DRY SOLID refactor part 2.md` (with "Decisions"), `spec.md`, the part 1 reviews, and the code and
tests the spec names (Core, App `Program.cs`, `tests/BookTranslator.Specs`). Nothing was built or run; every claim below
is read from the files. Severity: High (the spec cannot be implemented as written, or breaks behaviour), Medium (a
step, example or signature in the spec fails or is ambiguous when implemented as written), Low (gap or imprecision that
Phase 3 would find and fix on its own), Info (no change needed, recorded).

## 1. Summary & verdict

**Verdict: needs changes (small), then ready for Phase 2.**

The production half of the spec holds up. I traced the `JobRunner` cut line by line against `JobService.RunAsync`
(`JobService.cs:409-491`): the moved block touches only `_sleep`, `_projects`, `_profiles`, `_options`, `_gate`, `_run`,
`_engine`, `_logger`, `_time`, `SetPhase`, `Update` (through the progress callback) and `Load`/`Profile`, so the
constructor lists in §3.1 are complete, and the catch blocks, `Settle` and the queue really can stay behind. The
`ProgressMeter` arithmetic (`TranslationRun.cs:164`, `293`) maps one to one onto `Add` / `Estimate`. `GlossaryFile`
covers all four places the glossary file is known (`TranslationRun.cs:17`, `RunSettings.cs:20, 33`,
`ProjectService.cs:141, 148`; no other reader or writer exists in `src` or `tests`). `LoadSource` covers exactly 5 + 2
methods. `RunManifest.SetWarning` covers the four places (`TranslationRun.cs:140, 241, 285`,
`TranslationSource.cs:109-110`). F4 is safe: the only callers of `Clone` are `Profiles.razor:25` and `Setup.razor:252`,
both inside `LiveComponent.Try`, which catches `Exception` (`LiveComponent.cs:31`); no test or code catches
`ArgumentException` around it. The T8 change is safe: no step ever changes `context.Profile.Id`, no step creates
`context.Project` with `new`, and `RunFingerprint` does not contain the profile id.

The problems are in the test half (§3.8, §5): one new step phrase would be ambiguous with an existing one, the U1
example uses a text that is not a suspect line, the "engine is starting" step waits on a condition that is already true,
and the T6 `Refusal` design leaves out the async refusals and the owner of the shared `Then` bindings. Medium findings
SR1 to SR5 are wording fixes in the spec; none changes the design.

```plantuml
@startuml
left to right direction
rectangle "Production (DS2, D6, DS4, DS5, D1, D5, F4)\nverified against code, no blocking finding" as P #DDEEDD
rectangle "Tests (U1, MED rows, T5-T8, test DRY)\nSR1 .. SR4, SR6, SR7 need spec changes" as T #FFEECC
@enduml
```

## 2. Findings

| ID | Severity | Where in the spec | One line |
|---|---|---|---|
| SR1 | Medium | §5 new phrases, Diagnostics row | `the rejected answers folder holds {int} file(s) of {}` is ambiguous with an existing phrase; a deterministic existing step does the job |
| SR2 | Medium | §5 row U1 | `"Alpha"` is not a suspect line; the example would end "Nothing to fix." |
| SR3 | Medium | §3.8 held start, §5 phrase 2 | `JobPhase.StartingEngine` is true before the engine start is reached; wait on the host, not the phase |
| SR4 | Medium | §3.8 T6 | `Refusal.Attempt(Action, ...)` cannot serve the two async refusals; the owner of the single `Then` is not named |
| SR5 | Medium | §3.2 | the `ExecuteAsync` split needs shared mutable state; the spec forbids a new type and leaves the title step's timing implicit |
| SR6 | Low | §3.8 test-side DRY, §2 | `TestStores.Projects(temp, clock)` cannot serve `ProjectSteps` (recycler instance, bin folder name) |
| SR7 | Low | §3.8 T8, §4 T8 fallout | a second substitution in `JobSteps.Start`; the `RunContext` initializer cannot read `Profile`; the fallout paragraph is moot |
| SR8 | Low | §3.6 | call counting ("fifth Parse call") and the "pre-checked" claim are imprecise |
| SR9 | Low | §4 T5 | `FakeTimeProvider` already defaults to UTC; three Razor places keep `.LocalDateTime` |
| SR10 | Low | §3.2 | `ProgressMeter` lifetime (per run, not DI) and the `Add` parameter name are unstated |
| SR11 | Info | issue file T6 vs §3.8 | the issue says `the refusal reads {}`; the spec rightly uses another phrase |
| SR12 | Info | §3.7 | F4 verified; no caller catches `ArgumentException` |

### SR1 — Medium — the Diagnostics example needs no new step phrase, and the proposed one is ambiguous

Spec: §5 "New step phrases", third bullet, and the `Diagnostics.RejectedAnswerFile` row.

Evidence: `DiagnosticsSteps.cs:63` already binds `[Then("the rejected answers folder holds {}")]`. In Reqnroll the
anonymous `{}` matches any text, so `the rejected answers folder holds 1 file of "book"` matches both that binding and
the proposed `the rejected answers folder holds {int} file(s) of {}`. Two matching bindings are reported as an
ambiguous step, and the scenario fails before it checks anything.

The existing step is enough, and it checks more. `JobSteps.cs:56` passes `temp.File("rejected")` as `RejectedFolder`,
which is the folder `DiagnosticsSteps.Folder` reads (`DiagnosticsSteps.cs:14`). The file name is deterministic
(`RejectedAnswer.cs:16-18`: `{slug}-{chunk}-{yyyyMMdd-HHmmssfff}-a{attempt}.txt`):

- slug: a string table scenario lays the project out under `temp/projects/book` (`StringTableSteps.cs:335-337`), so the
  folder name, and with it the slug the job uses (`JobSteps.cs:39`), is `book`;
- time: `_clock` starts at 2026-12-07 12:00:00 UTC (`JobSteps.cs:25`), and with the local zone pinned to UTC (T5) the
  `GetLocalNow()` the job passes in (`JobService.cs:435`) is the same instant;
- chunk `0001_0001`, attempt 1.

So the check is `the rejected answers folder holds "book-0001_0001-20261207-120000000-a1.txt"`. This pins the real
name and the real folder in one line, and removes one new step. One condition: `JobSteps` must give the `JobRunner` the
fake `_clock` as its `TimeProvider` (today it also gives it to `JobService`, `JobSteps.cs:57`); with
`TimeProvider.System` the name is not repeatable.

Why it matters: an ambiguous binding is a failure at the first run of the new example; the fix is cheap now.

### SR2 — Medium — the U1 example is not a suspect line

Spec: §5 row `Jobs.StepAside` (U1): "string table "Alpha" stored with a suspect line".

Evidence: `SuspectLines.cs:43` flags `unchanged` only for a source of at least 4 words that ends like a sentence;
`SourceEchoed` needs at least 3 words (`:45`); `Repeated` needs three equal translations (`:31`). `"Alpha"` is none
of these. The neighbouring scenario `Jobs.feature:89-93` uses exactly this text and ends "Nothing to fix." A stored
`"[1] Alpha"` with a "source text kept" warning is `KeptBefore`, hence not `Open` (`TranslationRun.cs:75`), so a repair
would also find nothing.

The repair scenarios in `StringTable.feature:837-863` use `"Das ist ein Test."`, 4 words with a full stop. With
`a string table project with the texts "Das ist ein Test."` and `batch 1 is stored as "[1] Das ist ein Test."`, the
repair asks the one line (the default answer is `FakeLlmClient.Numbered`, set by `GivenEntries`,
`StringTableSteps.cs:343`), the answer `[1] hu Das ist ein Test.` is accepted, and `RepairAsync` returns 1 chunk, 1
line, 0 failed. The message is then exactly "Fixed 1 chunk: 1 line handled again, 0 still not translated."
(`JobService.cs:470-473`, `Plural.Of`). No `run.json` is needed (`StringTable.feature:856-863`), so the button-time
drift check passes. Add `the engine was started 1 time`: it proves the `Repair => NeedsRepair` engine decision, the
mirror of the existing "does not start the engine" scenario.

This also settles the open note in the row ("Phase 3 picks the `Given`"): the step phrase exists, so `@partial` is not
needed.

### SR3 — Medium — "the engine is starting" must wait on the host

Spec: §3.8 "Held engine start" and §5 phrase `the engine is starting`: "waits for the observable
`JobPhase.StartingEngine` together with the held start".

Evidence: `TakeNext` creates the current job already in `JobPhase.StartingEngine` (`JobService.cs:323`), before the
runner loads the project, builds the plan or reaches `StartAsync`. A wait on the phase is therefore true at once and
proves nothing about the held start; the trial could be asked before the full run enters `StartAsync`. The outcome would
probably be the same (the start token is already cancelled, `StartAsync` is still called and counted), but only by luck
of ordering, and the scenario's name says something else.

Change: the condition is the host's own signal, `_host.Starts == 1` (the held start has been entered; it is counted at
entry, §4 already says so). The phase can stay as a second condition, or go. Also state two things the held start must
do: (a) after cancellation it throws `OperationCanceledException` (for example `await Task.Delay(Timeout.Infinite, ct)`),
it must not return normally, otherwise `EnsureEngineAsync` (`JobService.cs:493-502`) would throw "The engine did not
start" instead of yielding; (b) once the trial is asked, the phase turns to `Yielding` (`JobService.cs:521`), so a
later wait on `StartingEngine` would hang.

Why it matters: a scenario that waits on an always-true condition is the "silent green" the suite is built to avoid.

### SR4 — Medium — the `Refusal` design is incomplete

Spec: §3.8 T6: `Refusal` with `Exception? Last` and `void Attempt(Action request, params Type[] kinds)`.

Evidence and gaps:

1. Two of the three recording classes record from async code: `ProjectServiceSteps.AttemptAsync(Func<Task>)`
   (`ProjectServiceSteps.cs:127-135`, which also sets `_saved`) and `EngineServiceSteps.WhenTestTranslation`
   (`EngineServiceSteps.cs:85-89`). An `Action`-only `Attempt` cannot wrap them. Add `Task AttemptAsync(Func<Task>,
   params Type[])` or `void Record(Exception)`.
2. The spec keeps `the request is refused with {}` in `JobSteps` implicitly. The old `[Then]` bindings in
   `ProjectServiceSteps.cs:89` and `EngineServiceSteps.cs:100` must be deleted, not just renamed, or the same phrase is
   bound twice. Say which class owns the single binding. `JobSteps` works but is odd for the Projects and Engine
   features (the class starts a job loop lazily and has an `[AfterScenario]`; both are harmless); a small
   `RefusalSteps` class holding the two `Then` bindings (`the request is refused with {}` and the existing
   `the request is refused for the changed settings {}`) is cleaner and costs one file.
3. `the request is refused for the changed settings {}` (`JobSteps.cs:203-208`) reads `_refusal` as well and has to move
   to `Refusal.Last`; the spec lists only the message assertion.
4. `kinds` semantics are unstated. Today the three classes catch `InvalidOperationException`, and `JobSteps` also
   `SettingsDriftException` (`JobSteps.cs:193`). State "assignable to any of kinds"; with an empty `kinds` nothing is
   recorded (or everything): pick one.

Why it matters: without 1 and 2 the T6 task cannot be finished as specified.

### SR5 — Medium — the `ExecuteAsync` split needs a place for its state

Spec: §3.2 "cut into private steps ... The split adds no new public type besides `ProgressMeter`."

Evidence: `ExecuteAsync` (`TranslationRun.cs:81-178`) carries `completed`, `translated`, `retries`, `tokens`,
`speedSum`, `speedCount`, `previous`, `project`, `titleNote`, `manifest` and `warnings` across the loop, and `retries`
is mutated from a lambda (`TranslationRun.cs:126`, `() => retries++`) that the retry policy calls later. Five private
methods that all read and write these either take 6 to 8 parameters (`ref` is not allowed in an `async` method) or
need a holder. "No new public type" does not exclude a private nested class (for example `RunState`), but the spec
should say it, otherwise Phase 3 improvises or the "split" ends up as the same method with comments.

One more ordering fact to pin in the spec: the title proposal sits between creating the `ChunkJob`
(`TranslationRun.cs:126`) and starting the model timer (`:136`), and its retries go through `job.OnRetry`. The title
step therefore needs the `ChunkJob` and must stay before `modelStarted`, so that the title's seconds are not added to
the `ProgressMeter` (the scenario `Run.RemainingTime` "The title proposal does not count" guards this, `Run.feature:202`).
Add one sentence to §4 "Behaviour must not move": the title step runs before the timer starts.

### SR6 — Low — `TestStores` does not fit `ProjectSteps`

Spec: §3.8 `TestStores.Projects(TempFolder temp, TimeProvider? clock = null)`; §2 lists `ProjectSteps` as a user.

Evidence: `ProjectSteps.cs:26-28` builds the store over a recycler that the same class asserts on later
(`ProjectSteps.cs:229`, `Recycler.Recycled`); the recycler instance is shared across the `Store` property's calls.
`ProjectServiceSteps.cs:18` and `SupportingSteps.cs:19` use `temp.File("bin")`, `ProjectSteps` uses
`temp.File("recycle-bin")`. A helper with only `(temp, clock)` either hides the recycler (then `ProjectSteps` cannot
assert) or creates its own (then the assertion breaks). Also, `RunContext.StoreProject()` roots the store at the parent of
`context.Paths.Root` (`JobSteps.cs:41`, `DriftSteps.cs:94`, `MetadataSteps.cs:48`), which is not always
`temp.File("projects")` (book scenarios use `temp.Path` as the project folder). Two helpers over two roots is fine, but
say so.

Simplest fix: `TestStores.Projects(TempFolder temp, IFolderRecycler? recycler = null, TimeProvider? clock = null)` for the
three `temp.File("projects")` users; `ProjectSteps` passes its own recycler. Or leave `ProjectSteps` out of the list and
keep two users (`ProjectServiceSteps`, `SupportingSteps`, which are identical) — the DRY gain is then one line each,
which is a reason to ask whether `TestStores` is worth a file at all.

### SR7 — Low — T8 details

- `JobSteps.cs:52` also substitutes: `_second with { ProfileId = context.Profile.Id }`. `_second` is derived from
  `context.Project` (`JobSteps.cs:105`), so after T8 it already carries `"test"`. The spec's "`JobSteps.Start()` saves
  `context.Project` as it is" should cover `_second` too.
- `RunContext.Project`'s initializer (`RunContext.cs:18-21`) cannot read the `Profile` property (a property initializer
  cannot use instance members). Use one constant, for example `public const string ProfileId = "test"`, in both
  initializers, or build `Profile` first from a private static field.
- §4 "T8 fallout" assumes steps that create `context.Project` with `new()`. There are none: the only `new` is the
  initializer (`RunContext.cs:18`); all other steps use `with` or load from a store. The paragraph can be cut to one
  line; Phase 3 has nothing to hunt for. `RunFingerprint` has no profile id (`RunFingerprint.Create(project, profile,
  glossary, layout)`; no `ProfileId` use in it), so fingerprints stay equal.

### SR8 — Low — `TryParse` details

- `StringTableSource.cs` has six `Parse` calls: 90, 114, 117, 180, 226, 484. Five sites (`CheckEdit`, `CheckLine` with
  two calls, `RepairAsync`, `StoredBatches`) move to `TryParse`; line 484 is the sixth call and the fifth site. §3.6
  says "The fifth `Parse` call (around line 484)". Say "the call at line 484", with the reason the spec already gives
  (catches only `NumberedLinesException`, salvages, rethrows).
- `StoredBatches` is an iterator; an `out` local in an iterator is fine, and the `yield return` stays outside the old
  `try`, so `TryParse` does not change the iterator shape.
- §4 says the `Format` `ArgumentException` "is pre-checked". Only the new text is pre-checked
  (`StringTableSource.cs:107`). `Format(lines)` in `CheckLine` (`:117`) also formats the other lines of the stored batch,
  and a stored line with a lone `\r` inside (`SplitLines` trims only a trailing `\r`, `NumberedLines.cs:115-119`) would
  throw `ArgumentException` today and after. Not a regression, not a change: reword "pre-checked" to "stays outside
  `TryParse`, as today".
- `StringTableSteps.cs:259-260` has the same `catch (... or ...)` around `Parse` in a step that tests `Parse` itself; it
  should stay as it is. A one-line note in §2 prevents a reviewer from asking.

### SR9 — Low — T5 details

- `FakeTimeProvider.LocalTimeZone` defaults to UTC (the type's documented default; please confirm in Phase 3 by
  reading it once). If so, `_clock.SetLocalTimeZone(TimeZoneInfo.Utc)` is redundant, but it is a good explicit line
  because the literal "Mon 14:00" depends on it. The §4 sentence "has to be set before the first `ExitQuestion` read"
  can become "set in the constructor of the step class for clarity".
- The literal checks out: 2026-12-07 is a Monday; `ddd HH:mm` under `InEnglish` gives "Mon 14:00".
- `JobPanel.razor:42`, `QueuePanel.razor:19` and `RunTab.razor:61` still format a start time with `.LocalDateTime`,
  while `JobPanel.razor:104` and `TrayTooltip.cs:69` use `_time.LocalTimeZone`. Out of scope (Razor, no test), but the
  spec's "Not touched" list should name it, so it is a decision and not an oversight.

### SR10 — Low — `ProgressMeter` details

- State that a `ProgressMeter` is created per run inside `ExecuteAsync` / `RepairAsync` (`new ProgressMeter(time)`),
  not registered in DI: it holds state. §2 and `Program.cs` already omit it, so this is consistent but unwritten.
- `Add(int units, TimeSpan modelTime)`: the parameter is the time of one call, not the total; name it `elapsed`.
- `Add(result.Asked > 0 ? result.Asked : 0, elapsed)` guards a case that cannot happen: `Asked` is a count and the branch
  `result.Asked == 0` is handled above it (`TranslationRun.cs:277`). `Add(result.Asked, elapsed)` is identical.
- Behaviour check, for the record: `translatedWords > 0` (Execute) and `asked > 0` (Repair) both become "total units
  `> 0`"; `translatedWords` grows only for translated chunks and `asked` only when `Asked > 0`, so with `Add(0, ...)`
  for the no-ask repair chunk the totals are equal to today's. `modelTime / units * unitsLeft` with the same operand
  types keeps the `Run.RemainingTime` values exact.

### SR11 — Info — phrase name differs from the issue file

The issue file (T6) and `test-quality.md` T6 say "one `the refusal reads {}`". The spec uses `the request is refused
with {}`. The spec is right: `the refusal reads {}` is already bound in `StringTableSteps.cs:303` with another meaning
(the message of a bad numbered answer). Record the deviation in §3.8 so the next reader does not "correct" it.

### SR12 — Info — F4

Verified: `Profiles.razor:25` and `Setup.razor:252` call `Clone` inside `Try` (`Setup.razor:91`, `Profiles.razor:25`),
which shows `ex.Message` for any exception. `JsonProfileStore.Get` returns null for an invalid id too, so the one text
"There is no profile {id}." covers that case. No test calls `Clone` (`FakeProfileStore.Clone` throws
`NotSupportedException`). The `ProfileStoreGuards` doc comment really says "worded like the project store's"
(`ProfileStore.cs:14`) and the texts differ ("Project not found: {slug}" in the project store), so the correction is
right. Q1's recommendation (no) stands.

## 3. Proposed spec changes

Wording changes as diffs against `spec.md`. Rule wording is untouched; these are step, example and design details.

### SR1 and SR2 (§5)

```diff
-| `Jobs.StepAside` | Changed (U1) | string table "Alpha" stored with a suspect line, model answers it → repair asked → ends "Fixed 1 chunk: 1 line handled again, 0 still not translated." | Phase 3 picks the `Given` for the stored suspect line from `StringTableSteps` (`batch {int} is stored as {}`); if none fits, `@partial` with a `Gaps:` line | `Jobs.feature` |
+| `Jobs.StepAside` | Changed (U1) | string table "Das ist ein Test." (4 words and a full stop: the `unchanged` suspect, `SuspectLines.cs:43`), `batch 1 is stored as "[1] Das ist ein Test."` → a repair of "book" is asked → the repair of "book" ends "Fixed 1 chunk: 1 line handled again, 0 still not translated."; engine started 1 time | — (`"Alpha"` is not a suspect: it would end "Nothing to fix.") | `Jobs.feature` |
```

```diff
-| `Diagnostics.RejectedAnswerFile` | Changed (`[MED]` row) | string table "Alpha", "Beta", model answers once "[1] x" → "book" queued → full run succeeds; the rejected answers folder holds 1 file of "book" | Q2: ... |
+| `Diagnostics.RejectedAnswerFile` | Changed (`[MED]` row) | string table "Alpha", "Beta", model answers once "[1] x" → "book" queued → full run succeeds; the rejected answers folder holds "book-0001_0001-20261207-120000000-a1.txt" | Q2: ... |
```

```diff
-- `the rejected answers folder holds {int} file(s) of {}` (`JobSteps`): `the rejected answers are …` checks the
-  handed-over objects of a direct run, not the folder the job writes through `JobOptions.RejectedFolder`.
+- No new phrase for the rejected-answer folder: the existing `the rejected answers folder holds {}`
+  (`DiagnosticsSteps`) reads `temp.File("rejected")`, the folder `JobSteps` gives `JobOptions.RejectedFolder`. A new
+  phrase `the rejected answers folder holds {int} file(s) of {}` would match both bindings (`{}` is anonymous) and be
+  reported as ambiguous. The name is deterministic: slug `book` (the string table project folder), fake clock 12:00 UTC
+  with the local zone UTC (T5), chunk `0001_0001`, attempt 1. `JobSteps` therefore gives the `JobRunner` the fake
+  `_clock` as its `TimeProvider`.
```

### SR3 (§3.8 and §5)

```diff
-- **Held engine start.** `FakeLlamaServerHost.HoldFirstStart` (bool). When it is set, the first `StartAsync` counts
-  the start and then waits until its token is cancelled. Later starts behave as they do today.
+- **Held engine start.** `FakeLlamaServerHost.HoldFirstStart` (bool). When it is set, the first `StartAsync` counts
+  the start and then waits until its token is cancelled, and then throws `OperationCanceledException` (it must not
+  return normally: `EnsureEngineAsync` would then fail the job with "The engine did not start" instead of yielding).
+  Later starts behave as they do today.
```

```diff
-- `the engine is starting` (`JobSteps`): waits for the observable `JobPhase.StartingEngine` together with the held
-  start. `request {int} is under way` cannot express a moment before the first request.
+- `the engine is starting` (`JobSteps`): waits until the host has entered the held start (`_host.Starts == 1`).
+  The phase is not the condition: `TakeNext` creates the job already in `JobPhase.StartingEngine`
+  (`JobService.cs:323`), so it is true before the runner reaches `StartAsync`, and it turns to `Yielding` once the
+  trial is asked. `request {int} is under way` cannot express a moment before the first request.
```

### SR4 (§3.8 T6)

```diff
-- **T6 `Refusal`.** A scenario-scoped context class (Reqnroll context injection: one instance per scenario, shared by
-  every step class that asks for it in its constructor) with `Exception? Last` and
-  `void Attempt(Action request, params Type[] kinds)`.
-  - `JobSteps`, `ProjectServiceSteps` and `EngineServiceSteps` record into it.
-  - One phrase, `the request is refused with {}`, replaces `the change is refused with {}` and
-    `the engine page refuses with {}`, so the 3 + 5 rows in `Projects.feature` and `Engine.feature` are renamed.
+- **T6 `Refusal`.** A scenario-scoped context class (Reqnroll context injection: one instance per scenario, shared by
+  every step class that asks for it in its constructor) with `Exception? Last`,
+  `void Attempt(Action request, params Type[] kinds)` and `Task AttemptAsync(Func<Task> request, params Type[] kinds)`.
+  A thrown exception is recorded when it is assignable to one of `kinds`; any other exception propagates. The async
+  form is needed by `ProjectServiceSteps.AttemptAsync` (which keeps its own `_saved` flag) and
+  `EngineServiceSteps.WhenTestTranslation`.
+  - `JobSteps`, `ProjectServiceSteps` and `EngineServiceSteps` record into it.
+  - The two `Then` bindings, `the request is refused with {}` and `the request is refused for the changed settings {}`,
+    live in one class (a new `RefusalSteps`, or `JobSteps`) and read `Refusal.Last`. The old bindings of
+    `ProjectServiceSteps` (`the change is refused with {}`) and `EngineServiceSteps` (`the engine page refuses with {}`)
+    are deleted, not renamed: the phrase is bound once.
+  - The Projects and Engine rows are renamed: 3 in `Projects.feature` (lines 379, 428, 437) and 5 in `Engine.feature`
+    (lines 233, 238, 243, 248, 252).
+  - The issue file says `the refusal reads {}`; that phrase already exists (`StringTableSteps.cs:303`, the message of
+    a bad numbered answer), so the shared phrase is `the request is refused with {}`.
```

### SR5 (§3.2)

```diff
-The split adds no new public type besides `ProgressMeter`. The order of the side effects stays exactly as it is:
-manifest save per chunk, then the report; output before `Finished`.
+The split adds no new public type besides `ProgressMeter`. The loop's mutable state (`completed`, `translated`,
+`retries`, `tokens`, the speed sum and count, `previous`, `project`, `titleNote`, `manifest`) lives in a private nested
+class of `TranslationRun`; `retries` is incremented from the retry callback of the `ChunkJob`, so it cannot be a
+method parameter. The order of the side effects stays exactly as it is: the yield check, then the title proposal (it
+uses the `ChunkJob`'s retry callback and runs before the model timer starts, so its time is not added to the
+`ProgressMeter`), then the model call, manifest save per chunk, then the report; output before `Finished`.
```

### SR6 (§3.8 test-side DRY and §2)

```diff
-  - `TestStores.Projects(TempFolder temp, TimeProvider? clock = null)` returns the store over `temp.File("projects")`
-    that `ProjectSteps`, `ProjectServiceSteps` and `SupportingSteps` build three times today.
+  - `TestStores.Projects(TempFolder temp, IFolderRecycler? recycler = null, TimeProvider? clock = null)` returns the
+    store over `temp.File("projects")` that `ProjectSteps`, `ProjectServiceSteps` and `SupportingSteps` build three
+    times today. `ProjectSteps` passes its own `RecordingFolderRecycler` (it asserts on `Recycled`); the other two use
+    the default (a `RecordingFolderRecycler` over `temp.File("bin")`). `RunContext.StoreProject()` is a second helper
+    on purpose: it roots the store at the parent of `Paths.Root`, which is not `temp.File("projects")` in book
+    scenarios.
```

### SR7 (§3.8 T8 and §4)

```diff
-- **T8.** `RunContext.Project` starts with `ProfileId = "test"`, the default `Profile`'s id. Steps that build a new
-  project carry it over. `DriftSteps.Stored()` and `JobSteps.Start()` save `context.Project` as it is, with no
-  substitution.
+- **T8.** `RunContext.Project` starts with `ProfileId = DefaultProfileId`, a constant that `Profile` also uses for its
+  id (a property initializer cannot read the `Profile` property). `DriftSteps.Stored()` and `JobSteps.Start()` save
+  `context.Project` as it is, with no substitution; `JobSteps.Start()` also saves `_second` as it is (it is derived
+  from `context.Project` and already carries the id).
```

```diff
-- **T8 fallout.** A step that creates `context.Project` with `new()` would lose the profile id and point at the
-  built-in default ("qwen36-35b-a3b-q6k"). The job and drift scenarios would then fail with "There is no profile
-  ...". That is the point of T8: it fails loudly instead of substituting silently. Phase 3 fixes such steps where it
-  finds them.
+- **T8 fallout.** No step creates `context.Project` with `new()` (the initializer is the only one) and none changes
+  `context.Profile.Id`; `RunFingerprint` holds no profile id. A project that points at a missing profile now fails
+  with "There is no profile ..." instead of being substituted silently. That is the point of T8.
```

### SR8 (§3.6 and §4)

```diff
-The fifth `Parse` call (`StringTableSource.cs`, around line 484, inside the batch translation) is not changed. It catches only
-`NumberedLinesException`, salvages, then rethrows, and an empty answer must keep propagating there.
+The `Parse` call at `StringTableSource.cs:484` (inside the batch translation) is not changed. It catches only
+`NumberedLinesException`, salvages, then rethrows, and an empty answer must keep propagating there. The step
+`StringTableSteps.cs:259` has its own catch around `Parse` because it tests `Parse` itself; it stays.
```

```diff
-  - In `CheckLine`, `NumberedLines.Format` can throw `ArgumentException` for a line break. That case is pre-checked
-    ("Not saved, a line cannot hold a line break.") and stays outside `TryParse`.
+  - In `CheckLine`, `NumberedLines.Format` can throw `ArgumentException` for a line break. The new text is pre-checked
+    ("Not saved, a line cannot hold a line break."); `Format` itself stays outside `TryParse`, so any other
+    `ArgumentException` propagates as today.
```

### SR9 (§4 T5)

```diff
-- **T5 time zone.** `FakeTimeProvider.LocalTimeZone` has to be set before the first `ExitQuestion` read. 2026-12-07 is
-  a Monday, so the literal is "Mon 14:00". In production `TimeProvider.System.LocalTimeZone` is `TimeZoneInfo.Local`,
-  the same as `LocalDateTime` today.
+- **T5 time zone.** `JobSteps` sets `_clock.SetLocalTimeZone(TimeZoneInfo.Utc)` once, explicitly (the fake's default is
+  UTC as well; the literal depends on it). 2026-12-07 is a Monday, so the literal is "Mon 14:00". In production
+  `TimeProvider.System.LocalTimeZone` is `TimeZoneInfo.Local`, the same as `LocalDateTime` today. The three Razor
+  places that still use `.LocalDateTime` (`JobPanel.razor:42`, `QueuePanel.razor:19`, `RunTab.razor:61`) are not
+  changed: no test reaches them.
```

### SR10 (§3.2)

```diff
-    /// <summary>Adds model time; units may be 0 (a request that asked nothing still took its time).</summary>
-    public void Add(int units, TimeSpan modelTime);
+    /// <summary>Adds the time of one model call; units may be 0 (a request that asked nothing still took its time).</summary>
+    public void Add(int units, TimeSpan elapsed);
```

```diff
-- `RepairAsync` measures in asked lines: `Add(result.Asked > 0 ? result.Asked : 0, elapsed)` for every chunk, as
-  `modelTime` grows today even when nothing was asked, and `Estimate(pending)`.
+- `RepairAsync` measures in asked lines: `Add(result.Asked, elapsed)` for every chunk, as `modelTime` grows today even
+  when nothing was asked (`Asked` is 0 then), and `Estimate(pending)`.
+- A `ProgressMeter` is created per run (`new ProgressMeter(time)`) and is not registered in DI: it holds state.
```
