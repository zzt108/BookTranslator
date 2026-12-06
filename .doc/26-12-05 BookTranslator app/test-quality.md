# Test quality — BookTranslator app (Phase 5)

Two rounds, newest first. Round 1 findings are TQ1–TQ9; round 3 continues the numbering. (The round 2 follow-ups,
tasks 29–52, had no Phase 5 of their own.)

# Round 3 — tasks 53–60 (`review.md` round 3)

Scope: the scenarios and step definitions changed in `git diff 4c85c86 074d7dc`: `Engine.feature` (new rule
`Engine.ServerLog`, 2 scenarios; 3 new `Engine.HealthStates` scenarios), `Models.feature` (the `416` scenario,
the `Models.ModelLocation` comment), `Translation.feature` (2 new examples, the renamed context steps), and
`HealthSteps`, `DownloadSteps`, `RunSteps`, `BookArgumentTransformations`. Checklist: `test-review`
`process.md` §5; only failing items are recorded. Date: 2026-12-06.

## R3.1 Summary

No `[BUG]`, no `[HIGH]`. One `[MED]`: the scenario for the new `Engine.HealthStates` sentence models a server
that exits late but not one that holds its port meanwhile, so it stays green over `review.md` P1 (TQ10). The rest
is `[LOW]`. Every new scenario has a recorded break check, the TQ fixes of round 1 still hold, and the N3 accessor
(`Result` / `Calls`) removes the misleading-error risk for all `Run` and `Translation` result steps.

## R3.2 Findings per scenario

### TQ10 — [MED] `Engine.HealthStates` "A start asked after a stop is not stopped by it": the fake old server does not hold the port

Checklist 1 and 12. `the first server process exits late` delays only the exit; the host's port check in the test
is `_ => !_portTaken` (`HealthSteps.Host`), so it says "free" while the old process is still alive. A real
`llama-server` keeps port 8080 (and its VRAM) until it exits, so in the app the same sequence can end in
`Failed` / `PortInUse`, and then in `Stopped` (`review.md` P1). The scenario checks the session order, which is
correct, but the rule sentence "A stop ends the starts asked before it, not the ones asked after it" is green
here and not in production.

Fix (with P1): a fake process that exits late also holds the port until it exits (the port check asks the fake
launcher), and the scenario expects `Ready` for the second start. Today that goes red, which is the point.

### TQ11 — [LOW] `Engine.HealthStates` "A stop while a start waits launches nothing": the name and the count disagree

Checklist 3. The `Then` says `the number of launched servers is 1`. The one launch belongs to the first start
(stopped while loading); the title means the **waiting** start. Rename to "A start that waits when the engine is
stopped launches nothing", or keep the title and say so in the `Then` (no new phrase needed if only the title
changes).

### TQ12 — [LOW] `Engine.HealthStates` "A profile that moves the server fails the start without a process": the argument is not named

Checklist 4. N2 asked that the refusal names the argument. The scenario asserts the kind (`Unknown`) and the
suggestion, not the message, so a refusal that says "an extra argument is not allowed" without `--port` stays
green. The Profiles page path (save refused) is a manual check only. Fix: assert that the failure message
contains `--port`, e.g. reuse `the failure is {word} with the suggestion {}` pattern or one more `Then`.

### TQ13 — [LOW] `\r` in `ListArg` / `LinesArg`

Checklist 11. Task 57 made `Unescape` turn `\r` into a carriage return (needed for the CRLF example). The doc
comments of `ListArg` and `LinesArg` still say only `\n` is special. A Windows path in a list or lines argument
(`"C:\reports\new"`) is now mangled in two places instead of one. No current example has one. Fix: name `\r` in
both comments; keep paths in `TextArg` (as today).

### TQ14 — [LOW] `Engine.ServerLog`: the day's file depends on the wall clock

Checklist 6. `the day's log file ends with {}` expects exactly one `llama-server-*.log`; its name comes from
`time.GetLocalNow()`. A run that crosses midnight between the first line and the check writes two files and
fails (loudly, not silently). Acceptable; a fixed `FakeTimeProvider` date would remove it.

## R3.3 Vocabulary

All new phrases have a reason in their done note (tasks 53–59). One overlap: `the failure suggests {}`
(`HealthSteps`) next to `the failure is {word} with the suggestion {}` (`DiagnosisSteps`). The reason given
(different subject: the host status vs. the log diagnosis) holds, but a reader sees two ways to say one thing;
`the engine failed with {word}` + `the failure suggests {}` could become one phrase mirroring the diagnosis step
`[LOW]`. The old `request {int} has …` phrases are gone, as planned. `RunSteps.NotRefused` and `RequestFor` are
test plumbing (state check, lookup by chunk), not app logic.

## R3.4 Silent-green risks

| Risk | State |
|---|---|
| Edge whitespace | New cells are quoted and go through `TextArg` / `LinesArg`. OK. |
| Null vs empty | Not touched. OK. |
| Culture | Not touched (the round 1 guard scenario stays). OK. |
| Time / clock | `Engine.ServerLog` uses the local date (TQ14). `EndAsync` waits up to 10 s on the wall clock (`Task.Delay` without `TimeProvider`); the scenarios that kill a process all let it exit, so none waits. OK. |
| Fakes too kind | Port held by an exiting process (TQ10). |
| Escapes | `\r` (TQ13); the `\\` table escape is now explained above `Models.ModelLocation`. |

## R3.5 Declarative steps

The new scenarios read as behaviour. `the engine is stopped and started again before the old server has exited`
is long but says what matters (the order). `Translation.ResponseCleanup` tables are misaligned (`review.md` P3).

## R3.6 Rules overview

`Meta` is part of the 141 green tests, so `Meta.OverviewCurrent` confirms `.doc/rules-overview.md` matches the
feature files. The overview changes match the diff: `Engine.ServerLog` new (2 scenarios), `Engine.HealthStates`
9 → 12, `Models.ResumableDownload` 5 → 6, `Translation.ResponseCleanup` 4 → 6 cases (scenarios unchanged at 3:
the blank-response scenario became an outline). The descriptions equal the B1–B3 wording in spec §5.

## R3.7 Recommended follow-ups

1. TQ10 together with `review.md` P1 (the fake change makes the P1 scenario).
2. TQ11, TQ12, TQ13 (small edits, no wording change of any rule).
3. TQ14 and the vocabulary overlap, or leave them.

---

# Round 1

Scope: every scenario and step definition added on `feature/booktranslator-app` (9 project feature files,
25 rules, 82 project scenarios/examples; `Meta.feature` and `Catalog/` are the unchanged `test-review` template
and are out of scope). Checklist: `test-review` `process.md` §5; only failing items are recorded.
Coverage gaps outside spec §5 are in `review.md` §4 and are not repeated here.

Severity: `[BUG]` the test pins a defect as expected behaviour · `[HIGH]` cannot fail or asserts the wrong
thing · `[MED]` · `[LOW]`.

## 1. Summary

No `[BUG]`. Two `[HIGH]`: two scenarios stay green when the behaviour their rule names is removed (TQ1, TQ2).
Six `[MED]`: assertions that check less than the rule promises, or a step that re-implements app logic.
The rest is `[LOW]` hygiene. The suite is otherwise in good shape: exact assertions, quoted cells, `(null)`,
per-scenario temp folders, a fake clock for every delay, `missingOrPendingStepsOutcome: Error`.

## 2. Findings per scenario

### TQ1 — [HIGH] `Run.Resume` "A half-written chunk is translated again" cannot fail on the cleanup

Checklist 1. The scenario writes `chunks\0003_0001.txt.tmp`, runs, and expects no `.tmp` for chunk 3.
`ChunkStore.Write` for chunk 3 goes through `AtomicFile`, which writes the **same** `0003_0001.txt.tmp` and
moves it away. So the file disappears even if `ChunkStore.CleanupTemp()` is never called; the second `Then`
(chunks 3, 4, 5 asked) does not depend on it either.

Fix: leave the half-written file next to a chunk that is **not** written in this run, e.g. a `.tmp` for chunk 2,
which is already translated, or a stray `.tmp` with another name. Only `CleanupTemp` can remove it then.
(Spec example: "`0001_0003.txt.tmp` exists → deleted, chunk 3 translated"; both halves stay covered if the
scenario keeps chunk 3 missing and adds the `.tmp` of chunk 2.)

### TQ2 — [HIGH] `Chunking.LongParagraph` "A long paragraph is split after a sentence end" cannot tell a sentence split from a word split

Checklist 1. Ten sentences of 100 words with a limit of 800: a plain cut after the 800th word lands exactly
after sentence 8, gives the same `[800], [200]`, and every piece still ends with `.`. The rule ("split after
sentence ends") is not discriminated.

Fix: a sentence size that does not divide the limit, e.g. 4 sentences of 300 words, limit 800 → sentence split
`[600], [600]`; a word cut would give `[800], [400]`. This changes a spec §5 example (not the rule wording):
needs the user's approval.

### TQ3 — [MED] `Engine.ReleaseResolution` "The stable release names a build": the second request is not checked

Checklist 1/4. The stub answers **every** URL other than `/releases/latest` and `nightly-tag.txt` with the
build's release. A resolver that asks for `/releases/tags/v1.1.1` (the stable tag instead of the build) still
gets `llama-b12977-…` and passes. Fix: the stub answers `404` unless the path ends in `/releases/tags/b12977`,
or the `Then` asserts the requested URLs.

### TQ4 — [MED] `Engine.CudaVariant` asserts the variant name only

Checklist 4. Spec §3.3: the selector picks the `llama-…-cuda-<v>` zip **plus** the matching `cudart-…` zip. The
`Then` checks `Variant` only; a selector that returns one asset passes, and the install then lacks the CUDA
runtime DLLs. Fix: assert the asset list too (an extra `assets` column, `(none)`-style list for the CPU rows).
A CUDA build whose `cudart` zip is missing (must be skipped) is not covered either `[LOW]`.

### TQ5 — [MED] `Models.CatalogListing` does not assert the checksum source

Checklist 4. `RemoteFile.Sha256` comes from `lfs.oid` and feeds the download verification. The fixture holds
both the git `oid` (SHA-1) and `lfs.oid`, but the table asserts name, parts and bytes only. Taking the wrong
`oid` (or none, which silently skips verification) stays green. The outer `size` equals `lfs.size` in every
fixture entry, so the "LFS size wins" branch is not discriminated either. Fix: a `sha256` column (first part)
and one fixture entry whose outer `size` is the pointer size.

### TQ6 — [MED] `Translation.PreviousContext` asserts the prompt wording, and its negative check can go silently green

Checklist 7 and 11. `request 1 has no previous passage` asserts `NotContain("PREVIOUS PASSAGE")`; rewording the
prompt header (for example to "Previous passage") turns it green even when a previous passage is sent.
`request N has the previous passage` asserts the exact framing text around the passage
(`do NOT repeat or translate it):\n…\n\nTEXT TO TRANSLATE:`), so any prompt rewording breaks it without a
behaviour change. Fix: expose the header strings as constants of `ChatTranslatorPrompt` and use them in both
steps, or record the `TranslationRequest.PreviousTranslated` that reaches the strategy (needs a seam: today
`PromptStrategies.For` is static). Minor: in "A chunk read from disk provides the context" the only request is
for chunk 2 but is called "request 1"; "the request for chunk 2" would read better `[LOW]`.

### TQ7 — [MED] `Run.TrialLimit` "…works in a folder that cannot be removed": the step re-implements the app

Checklist 10. `When the trial of N chunks is run again from scratch` calls `ChunkStore.Clear()` and then runs,
i.e. it copies `JobService.RerunTrial`. The regression the user found was in that composition (the folder was
deleted); if `RerunTrial` went back to `Directory.Delete`, this scenario stays green. It does guard
`ChunkStore.Clear` itself. Fix: move "clear the trial, then run it" into Core (e.g. `RunPlan` with
`FromScratch`, or a `TrialRun.Rerun`) and call that from both `JobService` and the step.

### TQ8 — [MED] `Run.SettingsDrift`: the rule's guard and the restore logic are only half covered

Checklist 12 (rule and scenarios agree). The rule says a run "is not resumed with settings that would change the
translation without telling the user". The scenarios test `RunManifest.Drift` / `RunFingerprint.Diff`; no
scenario shows that `TranslationRun.ExecuteAsync` refuses a drifted run (`SettingsDriftException`), which is the
last guard when the app check is bypassed (see `review.md` F4). "Restoring brings back the settings of the run"
changes only the glossary and passes a one-profile list, so `RunRestore`'s profile matching and its
`Unrestored` message are untested. The restore `When` step also asserts (`Unrestored.Should().BeEmpty()`)
`[LOW]`. Fix: a scenario "a drifted run is refused before the first request" and a restore scenario with a
changed temperature and two profiles.

### TQ9 — [LOW] smaller items

- `Translation.ResponseCleanup`: the table cells use `\\n` (Gherkin escapes `\\` to `\`, then `LinesArg` turns
  `\n` into a line break), while step text uses `\n`. It works, but two escape forms for one meaning invite a
  wrong edit. CRLF responses and an unclosed `<think>` (removed to the end, then "empty") are not covered.
- `Translation.Retry` "Three failures end with the last message" does not assert the 20 s of waiting; the rule
  says "10 seconds apart" for every retry.
- `Engine.HealthStates`: the `When` swallows every `InvalidOperationException` and the happy-path `Then`s do
  not assert that no error was caught; "A ready server that exits has failed" does not assert that a
  `Failure` (diagnosis) is attached.
- `Engine.ServerArguments` "Without CPU MoE layers…": `NotContain("--n-cpu-moe")` is token-exact; a form like
  `--n-cpu-moe=40` would pass. Asserting the full argument string (as the first scenario does) is stronger.
- `Run.TrialLimit` "The remaining time follows the words that are left": `every request takes N seconds` only
  works after `a book with chunks of … words` (it reads the chunk count set there). Hidden step order; make the
  behaviour count independent of the book step.
- `Run.ScheduledStart`: runs in the machine's time zone (`TimeZoneInfo.Local`, checklist 6) and the expected
  value drops the offset, so the daylight-saving branch of `NextStart` is neither pinned nor visible.
- `Monitoring.NvidiaSmi`: three near-identical scenarios could be one Scenario Outline (checklist 8).
- `Projects.Slug`: reserved device names (`con` → `con-book`), the 60-character cut and the empty name
  (`book`) are not covered.

## 3. Vocabulary

Each area brought its own phrases when it was created (Phase 3 done notes: only task 24 recorded a new phrase,
removed later with TranslateGemma). No phrase is unused. Inconsistencies:

- Parameter styles are mixed: most steps use `{}` with `TextArg` / `ListArg` / `LinesArg`; `DriftSteps` uses
  Reqnroll's `{string}` (`a chunk file {string} exists`, `the run is reset at {string}`, `the file {string}
  exists in the project`). `{string}` strips the quotes itself, so the `TextArg` guard (unquoted cell → error)
  does not apply there.
- Two phrases for one idea: `Then the paragraphs are …` (Reading) and `Then the translated paragraphs are …`
  (Translation). Acceptable because the subjects differ; keep it at two.
- Steps with logic beyond calling production code and asserting: `WhenTrialAgain` (TQ7), `WhenRestored`
  asserts in a `When` (TQ8), `ThenAskedFor` maps prompts back to chunk numbers by searching `Source n.`
  (acceptable test plumbing; it relies on `Source 1.` not being a substring of `Source 10.`, which holds).

## 4. Silent-green risks

| Risk | State |
|---|---|
| Edge whitespace | Quoted cells and `TextArg` everywhere except three tables: `Reading.PdfParagraphs` strips quotes by hand (`Trim('"')`, an unquoted cell passes silently), `Reading.SpineOrder` and `Models.CatalogListing` (`name`) read raw or hand-trimmed cells. No current example depends on edge whitespace. `[LOW]` |
| Null vs empty | `(null)` used where null matters (`Translation.ParagraphCountCheck`, `Engine.CudaVariant`, `Engine.FailureDiagnosis`); `(none)` for empty lists. OK. |
| Culture | No scenario sets a culture. Core parsing is meant to be culture-invariant (spec §4) and the steps parse with `InvariantCulture`, but nothing proves Core under a comma-decimal culture (e.g. `hu-HU`, the user's machine). Suggest one guard scenario (e.g. `NvidiaSmi` or the temperature in the request body under `hu-HU`). `[LOW]` |
| Time zone / clock | `Run.ScheduledStart` depends on the local zone (TQ9). All delays use `SkippingTimeProvider` / `FakeTimeProvider`. OK otherwise. |
| Platform | `the trial folder is read-only` relies on Windows refusing to delete a read-only folder; on another OS it stays green either way. Acceptable for a Windows-only app. |
| Undefined steps | `reqnroll.json` sets `missingOrPendingStepsOutcome` to `Error`. OK. |

## 5. Declarative steps

Scenarios read as behaviour; no click-by-click scripts. Two readability notes: "request 1" in
`Translation.PreviousContext` (TQ6), and the Scenario Outline in `Translation.PromptStrategy` that swaps
`contains` / `does not contain` through a `<verb>` column, which selects a different step definition per row.
It reads well; keep it, but it is the only outline that does this.

## 6. Rules overview

`dotnet test tests/BookTranslator.Specs --filter "Description=Meta"`: 21 passed, so `Meta.OverviewCurrent`
confirms `.doc/rules-overview.md` matches the feature files. The overview lists 30 rules: the 25 rules of
spec §5, all ✅, plus 5 `Meta` rules (`Meta.OverviewCurrent` ◐ from the template). No rule is ❌, `@defect` or
`@deprecated`. No rule description differs from spec §5 in substance.

## 7. Recommended follow-ups

1. TQ1 and TQ2 (`[HIGH]`); TQ2 changes a spec §5 example, so it needs the user's approval first.
2. TQ3–TQ8 (`[MED]`); TQ7 needs a small Core change, TQ6 possibly a seam.
3. TQ9 and the section 3–4 `[LOW]` items, or park them in `.doc/plans-issues.md`.
