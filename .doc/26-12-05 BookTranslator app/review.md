# Review — BookTranslator app (Phase 4)

Four rounds, newest first. Round 4 reviews the follow-ups of round 3 (P1–P3, TQ10–TQ14); round 3 those of
round 2 (N1–N8); round 2 those of round 1 and `test-quality.md`; round 1 is kept for the record, its findings
are referred to as F1–F12.

# Round 4 — follow-ups (`todo.md` section I, tasks 61–65)

Reviewed: `git diff c47268a 779aa78` (commit "fix: address the third review round findings"; code and tests:
`LlamaServerHost.cs`, `Engine.feature`, `Translation.feature`, `HealthSteps.cs`,
`BookArgumentTransformations.cs`) against `spec.md` as updated in tasks 61–62 (C1, C2 approved by the user).
Date: 2026-12-06.

## R4.1 Summary & verdict

Every task of section I is done, with its break check recorded in `todo.md`. P1 is fixed: a start after a stop
waits for the old server's end (`_ending`) before it launches, so it no longer meets the old server's port, and
the late `Stopped` can no longer overwrite a launch failure, because no start publishes before the old end has.
P2 is fixed with the narrowed `Engine.HealthStates` wording (C1). The deviation in task 61 (no `Stopping` check
in `EndAsync`, the "newer session" guard removed) was approved by the user, and I agree with its reasoning: I
checked every caller of `Launch` and `Publish`, and each one either runs after the wait for `_ending` or holds
the session being ended.

- Build: `dotnet build BookTranslator.slnx`: green, 0 warnings, 0 errors.
- Tests: `dotnet test BookTranslator.slnx`: 142 passed, 0 failed, 0 skipped (round 3: 141). The `Engine`
  feature (33 scenarios) ran green three more times in a row.
- Rules overview: ✅ 32 · ◐ 1 (`Meta.OverviewCurrent`, template gap) · ❌ 0; `Engine.HealthStates` 13
  scenarios, description as C1.

**Verdict: approve.** No High, Medium or Low finding; three Nits. Task 27 (manual checks) is still the only
open item before the merge.

## R4.2 Round 3 findings: status

| Finding | Task | Status | Note |
|---|---|---|---|
| P1 start after a stop meets the old port | 61 | ✅ fixed | `_ending`; scenario holds the port until the exit; see Q2 for the 10 s limit |
| P2 temperature / name restarts the server | 62 | ✅ fixed | `IsReadyWith` compares `Id`, `Model`, `Server`; drift still sees the request settings (`RunFingerprint`) |
| P3 misaligned `Translation.ResponseCleanup` tables | 65 | ✅ fixed | whitespace only |
| P4 refusal in `Build` unreachable from `Launch` | — | ✅ no change | as recommended |
| TQ10 port not modelled by the fake | 61 | ✅ fixed | `FakeLauncher.HoldsPort` |
| TQ11 scenario name | 63 | ✅ fixed | |
| TQ12 refused argument not named | 63 | ✅ fixed | `the failure says {}` (drafted phrase clashed, reason recorded) |
| TQ13 `\r` in the doc comments | 64 | ✅ fixed | |
| TQ14 log file day | 64 | ✅ fixed | premise did not hold; the `Then` now names `llama-server-20000101.log` |

## R4.3 Spec compliance (changed items only)

| Spec item | Status | Note |
|---|---|---|
| §3.3 interface: `IsReadyWith(profile)`, ready with the same `Id`, `Model` and `Server` | ✅ | |
| §3.3 `LlamaServerHost` 1: the name and the request settings do not restart | ✅ | `JobService` (`JobService.cs:244`) uses the same check |
| §3.3 `LlamaServerHost` 4: a start after a stop waits for the old server's exit, launches after its state | ✅ | "exit" means at most 10 s (Q2) |
| §5 `Engine.HealthStates` row and description (C1, C2) | ✅ | matches the feature file and the overview |

## R4.4 Findings

Severity as in round 1.

### Q1 — Nit: a stop that loses the race to another stop returns before the server has exited

`StopAsync` (`src/BookTranslator.Core/Engine/LlamaServerHost.cs:117`) returns as soon as `StopCoreAsync` finds no
session. When two stops overlap (a double click, or a stop next to a start's own `StopCoreAsync`), the one that
does not get the session returns at once, while the status is still `Stopping` and the process may still run.
Nothing in the app depends on it today: a following start waits for `_ending` anyway. Fix if it ever matters:
let `StopAsync` await `_ending` after `StopCoreAsync`.

### Q2 — Nit: "waits for the old server to exit" means at most 10 seconds

`EndAsync` (`LlamaServerHost.cs:283`) gives the killed process 10 s, then publishes `Stopped` and releases the
waiting start. A process that is still alive after that (a stuck driver call) makes the start fail with
`PortInUse` or out of memory, which is a correct and explained failure. Spec §3.3 step 4 could say "up to 10 s";
no code change.

### Q3 — Nit: the in-step check in "A start asked after a stop" does not prove the wait

`HealthSteps` (`tests/BookTranslator.Specs/Steps/HealthSteps.cs:142`) asserts `Launches == 1` with the reason "the
old server has not exited yet". Without the wait for `_ending` the count is also 1 at that point (the start
fails on the held port instead of launching), so this line is green either way; the final
`the number of launched servers is 2` is what catches the break (the break check of task 61 confirms it). A
check that the status is still `Stopping` (not `Failed`) at that point would make the step's own reason true.
Test-review material, not a defect.

## R4.5 Recommended follow-ups

1. Task 27: the manual checks on this build (`Open folder`, `Start with Windows`, `Reset run`, "Re-run from
   scratch" on a real OneDrive folder). Still the only item before the merge.
2. Q1–Q3: none needed for the merge; Q2 is one phrase in the spec, Q3 one line in a step. Park them in
   `.doc/plans-issues.md` or take them with the next edit of those files.

## R4.6 Diagrams (as built)

### Stop, then start before the old server has exited

Matches spec §3.3 step 4; replaces the P1 diagram of round 3.

```plantuml
@startuml
participant User
participant LlamaServerHost as Host
participant "old llama-server" as Old
participant "new llama-server" as New
User -> Host : StopAsync
Host -> Host : take the session, publish Stopping
Host -> Host : _ending = end of this stop
Host -> Old : kill
User -> Host : StartAsync(profile)
Host -> Host : take _lifecycle, no session to stop
Host -> Host : await _ending
Old --> Host : exited (or 10 s passed)
Host -> Host : publish Stopped, complete _ending
Host -> Host : port free?
alt port free
  Host -> New : launch, publish Starting
  Host -> New : GET /health until 200
  Host --> User : Ready
else old process outlived the 10 s
  Host -> Host : publish Failed PortInUse
  note right of Host : Q2 - not overwritten any more
end
@enduml
```

### Ready engine, edited profile

```plantuml
@startuml
start
:StartAsync(profile);
if (Ready and same Id, Model and Server?) then (yes)
  :Leave the server alone;
  note right: name and request settings\nare sent with each request
  stop
else (no)
  :Stop the running server;
  :Wait for _ending;
  :Launch with the new settings;
  stop
endif
@enduml
```

---

# Round 3 — follow-ups (`todo.md` section H, tasks 53–60)

Reviewed: `git diff 5cea0f0 c47268a` (commit "fix: address the second review round findings", 16 files,
+295 / −89) against `spec.md` as updated in task 60 (B1–B4 approved by the user). Date: 2026-12-06.

## R3.1 Summary & verdict

Every task of section H is done, with its break check recorded in `todo.md`. N1 is fixed the simple way (Stop no
longer takes the start lock), and task 53 also fixed a second, unplanned problem: an old session's end
overwrote a newer session's status. N2 is checked at save and at launch with one shared message. The spec §5
table is whole again and matches the overview.

- Build: `dotnet build BookTranslator.slnx`: green, 0 warnings, 0 errors.
- Tests: `dotnet test BookTranslator.slnx`: 141 passed, 0 failed, 0 skipped (round 2: 133). The `Engine`
  feature (32 scenarios, the concurrent ones included) ran green five times in a row.
- Rules overview: ✅ 32 · ◐ 1 (`Meta.OverviewCurrent`, template gap) · ❌ 0, with the new `Engine.ServerLog`.

**Verdict: approve.** No High or Medium finding. Two Low findings (P1, P2), both about engine restarts in edge
cases, and two Nits. Task 27 (manual checks) is still the only open item before the merge.

## R3.2 Round 2 findings: status

| Finding | Task | Status | Note |
|---|---|---|---|
| N1 stop hits a later start | 53 | ✅ fixed | second stop removed; two scenarios; see P1 for the port |
| N2 refused arguments found late | 54 | ✅ fixed | Profiles save refuses; launch fails before the process, "Edit the profile." |
| N3 misleading error on unexpected drift | 58 | ✅ fixed | `Result` / `Calls` accessors; break check names `Temperature` |
| N4 spec lags | 60 | ✅ fixed | §3.3, §3.4, §4, §5, §6.2, §6.3 |
| N5 late log line | 55 | ✅ fixed | new rule `Engine.ServerLog` |
| N6 "request 1" | 59 | ✅ fixed | `the request for chunk {int} …`, old phrases removed |
| N7 job phase on restart | 56 | ✅ fixed | `ILlamaServerHost.IsReadyWith(ModelProfile)` |
| N8 backslash forms | 59 | ✅ fixed | comment above the table, aligned |
| R2.2 open: `416`, CRLF, unclosed `<think>` | 57 | ✅ fixed | |
| R2.2 open: `NeedsModel` reads the book twice | 60 | ⏸ parked | `.doc/plans-issues.md` |
| Launch / stop race (found in task 53) | — | ⏸ parked | `.doc/plans-issues.md`, older than this branch's fixes |

## R3.3 Spec compliance (changed items only)

| Spec item | Status | Note |
|---|---|---|
| §3.3 `ServerArguments.RefusedArgument`, refusal at save and at launch | ✅ | |
| §3.3 `LlamaServerHost` 4: stop without the start lock, later start untouched, old end does not overwrite | ◐ | true for the session; not for a failed launch (P1) |
| §3.4 `RunScheduler.NextStart(at, now, zone?)`, `RunPlan.FromScratch` | ✅ | |
| §4 Concurrency: semaphore in `LlamaServerHost`, one-job queue in `JobService` | ✅ | |
| §5 table: every overview rule present, B1–B4 wording | ✅ | `Engine.HealthStates` "restarted only when its profile changed" — see P2 |
| §6.2 `IsReadyWith(profile)`, §6.3 host decides | ✅ | |

## R3.4 Findings

Severity as in round 1.

### P1 — Low: a start right after a Stop does not wait for the old server to exit

`StopAsync` (`src/BookTranslator.Core/Engine/LlamaServerHost.cs:109`) takes the session and then waits up to
10 s in `EndAsync` for the killed process to exit. A start asked meanwhile gets the semaphore, its own
`StopCoreAsync` finds no session and returns at once, and `Launch` checks the port (line 170) while the old
process may still hold it, or still hold the VRAM. Result: `Failed` / `PortInUse` (or an out-of-memory exit).
Then the old `EndAsync` finishes: `_session` is null (the failed launch never set one), so it publishes
`Stopped` over the `Failed` (line 272–277). The user clicked Start and sees `Stopped`, with no error.

The scenario "A start asked after a stop is not stopped by it" passes because the test host's port check
always says free (`HealthSteps.Host`, `_ => !_portTaken`); it checks the session order, not the port. The
window is short in practice (a killed process usually exits within a second), so this is Low. It was partly
there before task 53 too; the new rule text ("A stop ends the starts asked before it, not the ones asked after
it") makes it visible.

Fix: keep the end of the last stop as a task (`_ending`) and let `StartAsync` await it under the semaphore
before `Launch`; and publish the final status in `EndAsync` only while the status is still that session's
`Stopping`. Scenario: the first process exits late **and** holds the port until it exits → the start after the
stop ends `Ready`, not `PortInUse`.

### P2 — Low: a changed temperature or name restarts the server

`IsReadyWith` (`LlamaServerHost.cs:138`) compares the whole `ModelProfile` record: `Name`, `RequestSettings`
(temperature, thinking, prompt) and `BuiltIn` as well as the model and the server settings. Since task 56
`JobService` uses the same check. Editing only the temperature or the name of the ready profile, or "Restore
previous settings" to a profile that differs only in temperature, stops and reloads the model: minutes for the
29 GB Qwen file, for a value sent with each request anyway. This was already so after F1; it is not a wrong
result, only a wasted load.

Fix: compare `Model` and `Server` only (plus `Id`). This narrows the rule wording of `Engine.HealthStates`
("restarted only when its profile changed" → "… when its model or server settings changed"), so it needs the
user's approval. Scenario: "A ready engine whose temperature changed is not restarted".

### P3 — Nit: misaligned table in `Translation.ResponseCleanup`

`Translation.feature` lines 11–24: the cells of both tables do not line up (the new `"<think>hmm"` row is the
widest). Cosmetic.

### P4 — Nit: the refusal in `ServerArguments.Build` is now unreachable from `Launch`

`Launch` refuses `--host` / `--port` before it calls `Build`, so the `throw` inside `Build` only guards other
callers. Keep it as a guard; no change needed, noted so nobody removes the `Launch` check thinking `Build`
covers it with the right message (it would surface as "llama-server did not start: …" without the suggestion).

## R3.5 Recommended follow-ups

1. Task 27: the manual checks on this build (`Open folder`, `Start with Windows`, `Reset run`, "Re-run from
   scratch" on a real OneDrive folder).
2. P1 (small code change + one scenario), before or after the merge.
3. P2 if the user approves the rule wording; otherwise park it in `.doc/plans-issues.md`.
4. P3 together with any later edit of `Translation.feature`.

## R3.6 Diagrams (as built)

### Stop, then start before the old server has exited

Deviation from the spec §3.3 step 4 text: the late end does not overwrite a newer **session**, but it does
overwrite a launch failure (P1); the new launch does not wait for the old process.

```plantuml
@startuml
participant User
participant LlamaServerHost as Host
participant "old llama-server" as Old
participant "new llama-server" as New
User -> Host : StopAsync
Host -> Host : take the session, publish Stopping
Host -> Old : kill
note right of Old : may need a moment to exit
User -> Host : StartAsync(profile)
Host -> Host : take _lifecycle, no session to stop
Host -> Host : port free?
alt port free
  Host -> New : launch, publish Starting
  Old --> Host : exited
  Host -> Host : a newer session exists, Stopped not published
  Host -> New : GET /health until 200
  Host --> User : Ready
else port still held by the old server
  Host -> Host : publish Failed PortInUse
  Old --> Host : exited
  Host -> Host : no session, publish Stopped
  note right of Host : P1 - the failure is overwritten
end
@enduml
```

---

# Round 2 — follow-ups (`todo.md` section G, tasks 29–52)

Reviewed: the uncommitted working tree on `feature/booktranslator-app` against `HEAD` (`git diff`, 42 files,
+1063 / −203, plus the new `src/BookTranslator.Core/ApiRequest.cs`), against `spec.md` as updated on 2026-12-06
(A1–A7 approved by the user). Date: 2026-12-06.

## R2.1 Summary & verdict

Every task of section G is done and its break check is recorded in `todo.md`. The engine fixes (F1, F2) are
correct: a ready server is reused only for an equal profile, and overlapping starts launch one server. The
Phase 5 findings are fixed. Task 49 found a real bug that the old code had: `..\..\x.gguf` in repository `a/b`
was accepted.

- Build: `dotnet build BookTranslator.slnx`: green, 0 warnings, 0 errors.
- Tests: `dotnet test BookTranslator.slnx`: 133 passed, 0 failed, 0 skipped (round 1: 103).
- Rules overview: ✅ 31 · ◐ 1 (`Meta.OverviewCurrent`, template gap) · ❌ 0. It includes the two new rules
  `Projects.Storage` and `Models.ModelLocation`. `Meta` is green, so the overview is current.

**Verdict: approve.** No High or Medium finding. Five Low findings and three Nits, all small: one race at
the edge of Stop (N1), one validation that comes too late (N2), spec housekeeping (N4), and test hygiene.
Task 27 (manual checks) is still open. It should run on this build before the merge.

## R2.2 Round 1 findings: status

| Finding | Task | Status | Note |
|---|---|---|---|
| F1 engine reused after a profile edit | 30 | ✅ fixed | `JobService` always asks the host; two scenarios |
| F2 starts not serialized | 31 | ✅ fixed | `SemaphoreSlim` in `LlamaServerHost`; see N1 |
| F3 restart after a failed first start | 32 | ✅ fixed | `wasReady`; checked by hand |
| F4 re-translate skips drift | 33 | ✅ fixed | checked at the button and in the job |
| F5 stop kills at once | 29 | ✅ spec updated | |
| F6 sleep blocked while waiting | 29 | ✅ spec updated | |
| F7 path inputs, `--host` in `ExtraArgs` | 29 | ✅ spec + code | refused at launch only (N2) |
| F8 log growth, late lines | 44 | ◐ fixed | the "late line" part is neither tested nor checked by hand |
| F9 API calls can hang | 42 | ✅ fixed | `ApiRequest`, 30 s, `TimeProvider` |
| F10 copied project writes into the original | 45 | ✅ fixed | `Load` takes the folder name |
| F11 truncated answer accepted | 43 | ✅ fixed | `finish_reason` `length` → error, retried |
| F12 names, docs | 29 | ◐ | spec lists the added types. Still open: `TranslationRun.NeedsModel` reads and chunks the book twice |
| Round 1 §4 test gaps | 45–49 | ◐ | open: the `416` restart path of `ResumableDownloader`, `ProjectService.SaveTranslation` (app-only) |
| TQ1–TQ8 | 34–41 | ✅ fixed | break checks recorded |
| TQ9, §3–4 hygiene | 50–52 | ◐ | open: CRLF and unclosed `<think>` responses, "request 1" naming (N6) |

## R2.3 Spec compliance (changed items only)

| Spec item | Status | Note |
|---|---|---|
| §3.3 `ServerArguments`: `--host` / `--port` refused | ✅ | |
| §3.3 `LlamaServerHost` 1: equal profile left alone, changed profile restarted, serialized | ✅ | N1 |
| §3.3 `LlamaServerHost` 4: stop kills at once | ✅ | |
| §3.4 drift check before re-translating a chunk | ✅ | |
| §3.4 "Re-run clears that trial folder first" | ✅ | now cleared inside the job (`RunPlan.FromScratch`), not in the spec text (N4) |
| §3.5 `JobService` names, sleep block, restart only after `Ready` | ✅ | |
| §4 Concurrency: "`JobService` and `EngineService` … `SemaphoreSlim`" | ⚠️ | the semaphore is in `LlamaServerHost`; `JobService` uses a lock and a one-job queue (N4) |
| §4 Security and Robustness paragraphs | ✅ | |
| §5 rule table | ⚠️ | broken rows; examples behind the feature files (N4) |

## R2.4 Findings

Severity as in round 1.

### N1 — Low: Stop can wait for a start that was asked after it, and then kill it

`LlamaServerHost.StopAsync` (`src/BookTranslator.Core/Engine/LlamaServerHost.cs:107`) first kills the current
server outside the semaphore, then waits for `_lifecycle` and calls `StopCoreAsync()` again. The second call
adds nothing for the starts asked before the stop: those are already handled by the kill and by the
`_stopRequests` check in `Launch` (line 180). It does affect a start asked **after** the stop. Example: the
user clicks Stop, then Start while the stopped server is still exiting. `EndAsync` gives the server up to
10 s to exit, so there is a window. If the new start gets the semaphore first, Stop waits for the whole
model load (up to 10 minutes), then kills the server the user had just started. The engine ends `Stopped`,
although the user's last action was Start.

The window is small: the start has to win the semaphore before Stop reaches it. Fix: drop the second
`StopCoreAsync` (and with it the wait for the semaphore), or let it stop only a session whose start came
before the stop (keep `stopsBefore` on the `Session`). Add a scenario: "a start asked after a stop is not
stopped by it". The `_stopRequests` path itself (a stop while a start waits for the semaphore) has no scenario
either.

### N2 — Low: `--host` / `--port` in the extra arguments is found only at engine start

The Profiles page (`src/BookTranslator.App/Components/Pages/Profiles.razor:155`) saves any `ExtraArgs`. The
refusal comes from `ServerArguments.Build` inside `Launch`. There it is caught as a launch failure: the engine
goes `Starting` → `Failed`, kind `Unknown`, message "llama-server did not start: The extra argument --host is
not allowed…", with no suggestion. A scheduled overnight run fails at its start time for a setting the user
could have been told about when saving. Fix: a public check (e.g. `ServerArguments.RefusedArgument(extraArgs)`)
used by the Profiles form on save, and the launch failure mapped to `ModelFileInvalid`-style guidance
("Edit the profile.").

### N3 — Low: an unexpected drift in a Run scenario fails with a misleading error

`RunSteps.RunAsync` (`tests/BookTranslator.Specs/Steps/RunSteps.cs:141`) catches `SettingsDriftException`
for **every** scenario, not only the one that expects a refusal. This is not a silent green: I checked every
`Then` used after `the book is translated`, and each one dereferences `_result` or `_llm.Calls`. But a future
drift would show up as a `NullReferenceException` or an index error instead of the drift message. Fix: keep
the exception and assert in the result steps that `_drift` is null, or catch only when a `Given` announced
the refusal.

### N4 — Low (docs): `spec.md` lags the as-built code in a few places

- §5 table: the `Models.ResumableDownload` row has lost its "Open questions" and "Feature file" cells, and
  `Models.ModelLocation` has them twice (`| — | Models.feature | — | Models.feature |`). The table renders
  shifted.
- §5 examples added in tasks 34–52 are not in the table: `Run.Resume` still names
  `0001_0003.txt.tmp` → chunk 3 (now the `.tmp` of translated chunk 2), the three new `Run.SettingsDrift`
  scenarios, the daylight-saving row of `Run.ScheduledStart`, the assets and the missing `cudart` row of
  `Engine.CudaVariant`, the time-out of `Engine.ReleaseResolution`, "stop while loading" of
  `Engine.HealthStates`, checksum and paging of `Models.CatalogListing`, re-translation in
  `Translation.PreviousContext`, three `Projects.Slug` rows, the `hu-HU` row of `Monitoring.NvidiaSmi`.
  The feature files and the generated overview are correct. Only the spec copy is behind.
- §4 Concurrency names `JobService` and `EngineService` as holders of the `SemaphoreSlim`. As built, it is
  `LlamaServerHost`.
- §3.4: `RunScheduler.NextStart` now takes an optional `TimeZoneInfo`; "Re-run" is `RunPlan.FromScratch`,
  cleared inside the job. After an engine restart the re-run continues from what it already translated.
- §6.3 diagram: "Engine Ready with project profile?" is now decided by the host (see R2.5).

### N5 — Low (test gap): the late log line after a stop

Task 44 added `Session.Ended` so that a line arriving after `CloseLog` does not reopen the day's file. No
scenario and no manual check covers it (the done note says so). A scenario with the fake launcher can emit
one line after `the engine is stopped` and assert that the log file is not written again.

### N6 — Nit: "request 1" again

The new scenario "A chunk translated again gets the previous chunk's end and a new warning" sends one
request, for chunk 2, and calls it "request 1". This is the readability point of TQ6, which was left as is.

### N7 — Nit: the job phase during a restart for an edited profile

`JobService.EnsureEngineAsync` (`JobService.cs:244`) sets `StartingEngine` only when the engine is not ready
with that profile **id**. For a scheduled job whose ready profile was edited, the phase stays at `Waiting`
while the host restarts the server. The Dashboard engine card still shows `Stopping` / `Starting`.

### N8 — Nit: two backslash forms in `Models.ModelLocation`

The table cell needs `"..\\..\\x.gguf"` (Gherkin unescapes `\\` in tables), while the step text says
`"models\a\b\m.gguf"`. This is correct, but it is the two-forms trap that task 50 removed for `\n`. A comment
above the table, or forward slashes in the refused example (`../../x.gguf`, also a valid Windows path), would
avoid a wrong edit. The table's columns are also misaligned (cosmetic).

## R2.5 Recommended follow-ups

1. Task 27: finish the manual checks on this build (`Open folder`, `Start with Windows`, `Reset run`;
   "Re-run from scratch" on a real OneDrive folder, since task 40 checked only a read-only folder). The real
   PDF trial in the app was run by the user on 2026-12-06: successful.
2. N1 and N2 (small code changes, one scenario each).
3. N4 spec housekeeping.
4. N3, N5 and the open items of R2.2 (`416`, `NeedsModel`, CRLF / `<think>`), or park them in
   `.doc/plans-issues.md`.

## R2.6 Diagrams (as built)

### Engine start and stop

Deviation from spec §4: the serialization lives in `LlamaServerHost`, not in `JobService` / `EngineService`.

```plantuml
@startuml
participant "Caller A" as A
participant "Caller B" as B
participant LlamaServerHost as Host
participant "llama-server" as Server
A -> Host : StartAsync(profile)
Host -> Host : take _lifecycle
Host -> Server : launch
B -> Host : StartAsync(profile)
note right of B : waits for _lifecycle
Host -> Server : GET /health until 200
Host --> A : Ready
Host -> Host : release _lifecycle
Host -> Host : B takes _lifecycle
Host --> B : Ready with an equal profile, no launch
B -> Host : StopAsync
Host -> Server : kill at once (outside the semaphore)
Host -> Host : take _lifecycle, stop again
note right of Host : N1 - this second stop can hit\na start asked after the stop
@enduml
```

### Full run flow

Changes from round 1 §7.2: the host decides about the restart (F1); a failed first start is not repeated (F3);
re-translating a chunk is checked for drift (F4); a re-run trial is cleared inside the job.

```plantuml
@startuml
start
:User clicks Start, Re-run or Translate again;
if (Translate again and settings drifted?) then (yes)
  :Refused at the button;
  stop
endif
:Block sleep;
if (Scheduled?) then (yes)
  :Wait in 15 s naps until the start time;
endif
if (Full or Translate again, and drifted?) then (yes)
  :Job fails with SettingsDriftException;
  stop
endif
:Enter JobGate;
repeat
  :Ask the host to start the profile;
  note right: no-op only for an equal ready profile
  if (Re-run from scratch?) then (yes)
    :Clear the trial folder;
  endif
  :TranslationRun.ExecuteAsync;
backward :Restart the engine, keep what is translated;
repeat while (Attempt 1 failed after Ready and engine Failed?) is (yes)
:Write output, update run.json;
:Leave JobGate, release sleep block;
stop
@enduml
```

---

# Round 1

Reviewed: `git diff main...feature/booktranslator-app` (5 commits, 134 files, +7688 / −562) against `spec.md`
(approved 2026-12-05, later changes: TranslateGemma removed). Date: 2026-12-06.

## 1. Summary & verdict

The branch delivers what the spec describes: the console prototype is gone, Core holds all logic behind
platform interfaces, the App is a loopback-only Blazor Server tray host with the six pages and six project tabs,
and every spec §5 rule is covered by Reqnroll scenarios.

- Build: `dotnet build BookTranslator.slnx` — green, 0 warnings, 0 errors (`TreatWarningsAsErrors` on).
- Tests: `dotnet test BookTranslator.slnx` — 103 passed, 0 failed, 0 skipped.
- Rules overview: 29 ✅, 1 ◐ (`Meta.OverviewCurrent`, template gap), 0 ❌. All 25 spec §5 rules ✅.
- Manual checklist (spec §5): run by the user on 2026-12-06, all OK (see `todo.md` task 27).

**Verdict: approve with follow-ups.** No blocker. Two medium findings (F1, F2) are worth fixing before the
merge, because they can make a run use a different engine than the one it records, or fail a job for no
reason. Task 27 is still open (four manual checks).

## 2. Spec compliance checklist

| Spec item | Status | Note |
|---|---|---|
| §2 Solution layout, `slnx`, `Directory.Build.props`, no source in the root | ✅ | |
| §2 Core folders `Books`, `Projects`, `Translation`, `Engine`, `Downloads`, `Monitoring`, `Platform` | ✅ | some types share a file (F12) |
| §2 App `Hosting`, `Platform`, `Services`, pages, project tabs | ✅ | extra helpers (F12) |
| §2 Feature files (10) | ✅ | |
| §2 README in English, old one archived; `.gitignore` | ✅ | `CLAUDE.md` untracked, mirrored to AiPrompts (user decision) |
| §3.2 Single instance, loopback Kestrel, `AllowedHosts`, origin check, tray Open/Exit with confirmation, port error box, browser at start | ✅ | |
| §3.2 AutoStart (HKCU Run) | ✅ | not yet exercised by hand (task 27) |
| §3.3 Profiles, `ServerArguments`, release resolver, CUDA selector, installer, catalog, downloader | ✅ | |
| §3.3 `LlamaServerHost`: refuse during a job, port check, Job Object, log ring + daily file, `/health` poll, 10 min timeout, diagnosis | ✅ | |
| §3.3 Stop with 5 s grace | ⚠️ | kills immediately (F5) |
| §3.4 Prompt strategy, client, cleaner, retry, chunk store, fingerprint, manifest, run, trial, drift, scheduler | ✅ | |
| §3.5 `JobService` one job, schedule, drift check, engine start, sleep block, one restart, resume offers | ⚠️ | F1, F3, F4, F6 |
| §3.5 `MonitorService` only while a circuit is connected or a job runs | ✅ | |
| §3.5 Pages unsubscribe in `Dispose` | ✅ | `LiveComponent` |
| §4 Concurrency: engine state changes serialized with a `SemaphoreSlim` | ❌ | F2 |
| §4 Cancellation, atomic writes, `.tmp` cleanup | ✅ | |
| §4 Sleep blocker on a dedicated thread, display may sleep | ✅ | |
| §4 Large downloads: `Range`, disk space +10 %, hash, redirects | ✅ | |
| §4 Security: loopback, host filter, origin check, sanitized upload name | ✅ | wording too broad (F7) |
| §4 Encoding UTF-8 without BOM, culture-invariant parsing | ✅ | |
| §4 Lid hint on the Run tab | ✅ | |
| §5 Every rule has scenarios under its `Rule:` | ✅ | test gaps outside §5 (section 4) |
| §5 Manual checks | ◐ | 4 items still open (section 5) |

## 3. Findings

Severity: **High** (wrong result or data loss, likely), **Medium** (wrong behaviour in a realistic case),
**Low** (edge case, robustness, spec wording), **Nit** (cosmetic, docs).

### F1 — Medium: a job reuses a running engine whose profile was edited

`JobService.EnsureEngineAsync` (`src/BookTranslator.App/Services/JobService.cs:237`) returns early when
`_engine.IsReadyWith(profile.Id)`, which compares the profile **id** only. `LlamaServerHost.StartAsync` would
compare the whole profile record (`IsSameProfile`) and restart, but it is never reached.

Scenario: the engine is `Ready` with a user profile; the user changes that profile's model file, `-c`,
`--n-cpu-moe` or extra arguments on the Profiles page (no guard there) and starts a run. The run uses the old
server. With a changed model file, `run.json` records the new `ModelFile` while the chunks come from the old
model, which is exactly what the fingerprint is meant to prevent.

Fix: always call `_engine.StartAsync(profile, ct)` and let the host decide (it is a no-op for the same profile),
or compare the full profile. Add a scenario under `Engine.HealthStates`: "a ready server whose profile changed
is restarted".

### F2 — Medium: engine start and stop are not serialized (spec §4)

Spec §4 asks for a `SemaphoreSlim` around engine state changes. `LlamaServerHost.StartAsync`
(`src/BookTranslator.Core/Engine/LlamaServerHost.cs:71`) does `StopCoreAsync` → `Launch` → wait without one;
`Launch` only throws `"The engine is already starting."` when it sees a session (line 152).

Two overlapping starts are realistic: a double click on Start, Start on the Dashboard while the Setup test
starts the engine, or a user Start racing a job's `EnsureEngineAsync` before the job enters the `JobGate`.
Outcomes: the second start kills the first server half-way through loading (minutes lost on a 29 GB model), or
the job fails with "already starting".

Fix: a `SemaphoreSlim(1, 1)` in `LlamaServerHost` held across stop + launch + wait (events still raised
outside `_state`); a waiting caller re-checks the status after it gets the semaphore. Add a scenario with two
concurrent starts.

### F3 — Low: "restart once" also repeats a failed first start

The retry filter in `JobService.RunAsync` (`JobService.cs:226`) fires whenever the engine is `Failed` after the
first attempt, including when the very first `EnsureEngineAsync` failed (e.g. out of memory). The model is then
loaded twice before the job fails. Spec §3.5 means a failure **mid-run**. Fix: retry only when the engine had
reached `Ready` in this attempt. This path is neither tested nor in the manual checklist.

### F4 — Low: re-translating one chunk skips the drift check

`RunAsync` checks drift only for `JobKind.Full` (`JobService.cs:204`). "Translate again" on the Review tab uses
the current profile and glossary even when they differ from `run.json`, silently mixing two settings in one
book. Fix: check drift for `Retranslate` too (or show the drift card on the Review tab).

### F5 — Low (spec deviation): stop kills at once

Spec §3.3 step 4: kill after a 5 s grace. `EndAsync` (`LlamaServerHost.cs:226`) kills immediately; the doc
comment explains why (no Ctrl+Break for a GUI parent, so there is nothing to wait for). The code is reasonable;
update the spec.

### F6 — Low (spec deviation): sleep is blocked while a scheduled job waits

Spec §3.5 says during a run; `RunAsync` takes the block before the wait (`JobService.cs:189`), otherwise the
machine may sleep through the start time. The Run tab and README say so. Update the spec.

### F7 — Low: spec §4 security wording vs. path inputs

Spec §4: "no path from the browser is used as a file system path". Setup accepts a path to an existing
`llama-server.exe` (which the app then launches) and to a local `.gguf`; profiles accept `ExtraArgs`, which are
appended after `--host 127.0.0.1` and can override it (`--host 0.0.0.0` exposes llama-server on the LAN). For a
loopback, single-user app guarded by the origin check this is acceptable, but the spec should say what is
actually guaranteed: uploads and downloads never use browser-supplied paths; explicit path settings are trusted
local input. Optionally refuse `--host` / `--port` in `ExtraArgs`.

### F8 — Low: log files grow without limit

`app-<date>.log` and `llama-server-<date>.log` are never pruned. A late output line after `CloseLogFile`
reopens the day's file in `LlamaServerHost.Log` (`LlamaServerHost.cs:289`) and keeps the handle until the next
stop. Fix: keep e.g. the last 14 days; ignore lines of a session that is no longer current.

### F9 — Low: GitHub / Hugging Face calls can hang

The shared `HttpClient` has an infinite timeout (`Program.cs:62`, needed for downloads), and Setup calls
`PlanInstallAsync` and the catalog with `CancellationToken.None`. A stalled API request keeps "Check" disabled
until the page is reloaded; a `TaskCanceledException` is also not mapped to "Cannot resolve llama.cpp build".
Fix: a per-request timeout (about 30 s) for the API calls.

### F10 — Low: a copied project folder writes into the original

`FileProjectStore.Load` (`src/BookTranslator.Core/Projects/ProjectStore.cs:44`) returns the `Slug` stored in
`project.json`. A folder copied by hand (`the-hobbit` → `the-hobbit-2`) loads with slug `the-hobbit`, and every
save goes to the original folder. Fix: set `Slug` to the folder name on load.

### F11 — Low: a truncated model answer is accepted

`LlmClient.ChatAsync` ignores `finish_reason`. An answer cut at the context limit (`"length"`) is stored as a
normal chunk; only a paragraph-count warning may reveal it. Fix: treat `"length"` as an error (retried) or as a
chunk warning.

### F12 — Nit: structure and docs

- `JobService` API names differ from spec §3.5 (`Start` / `StartTrial` / `Cancel` / `Retranslate`, synchronous,
  instead of `ScheduleAsync` / `StartTrialAsync` / `CancelAsync` / `RetranslateChunkAsync`).
- Types not named in the spec: `ChunkedBook`, `OutputBuilder`, `RunRestore`, `AtomicFile`, `Json` (Core);
  `JobGate`, `ChangeNotifier`, `ProjectService`, `DebugLlmClient` / `SwitchingLlmClient`, `FileLogger`,
  `AppSettings` / `SettingsStore` / `AppPaths` (App). Several spec types share a file (`LlamaReleases.cs`,
  `Monitoring.cs`, `Prompting.cs`, `EngineStatus` in `LlamaServerHost.cs`). All are reasonable; record them in
  the spec.
- Danish as a source language was added outside the spec (user request).
- `todo.md` tasks 8 and 13 still mention TranslateGemma / "the two profiles".
- `.gitignore` still holds `*_forditas/` from the prototype.
- `SettingsStore` comment says an unreadable file is "not overwritten"; it is overwritten, a copy is kept as
  `settings.json.invalid`.
- `TranslationRun.NeedsModel` reads and chunks the book once more before `ExecuteAsync` does it again.

## 4. Test gaps

Not required by spec §5, but each covers logic that is easy to break:

- `ModelPaths.Resolve` refuses a model path outside the models folder (security).
- Upload file-name sanitizing in `FileProjectStore` (security, spec §4).
- Disk-space check of `ResumableDownloader` (named in `todo.md` task 14); the `416` restart path.
- `ServerArguments` with a quoted extra argument (spec §3.3: "quoted parts kept").
- `Engine.HealthStates`: port taken before start → `PortInUse`, no process; the 10-minute load timeout.
- `HuggingFaceCatalog` paging via the `Link` header.
- `TranslationRun.RetranslateAsync` (context from the previous chunk, warning update in `run.json`).
- App logic without scenarios by design: `JobService` restart-once (F3), `ProjectService.SaveTranslation`.

## 5. Open manual checks (task 27)

Still open: `Open folder`, `Start with Windows`, `Reset run` in the app (in a OneDrive projects folder
`Directory.Move` of `chunks\` may meet the same read-only problem as "Re-run from scratch"), a trial of the real
PDF in the app. Limitation: the setup from an empty data folder ran once, from a process started inside the
Claude desktop app, so its files landed in that app's package folder (AppData virtualization) and were moved
afterwards; a setup from a normally started `BookTranslator.exe` has not been seen.

## 6. Recommended follow-ups

1. F1 and F2 (before the merge), each with its scenario.
2. F3, F4 (small `JobService` changes).
3. Spec update for F5, F6, F7 wording and F12 names.
4. F8–F11 and the test gaps of section 4, or move them to `.doc/plans-issues.md`.
5. Finish task 27.

## 7. Diagrams (as built)

### 7.1 Components

Deviations from spec §6.1: `ProjectService`, `JobGate` and `SettingsStore` are new; engine start/stop is not
serialized (F2).

```plantuml
@startuml
left to right direction
actor User
package "BookTranslator.exe" {
  [Blazor pages] as Pages
  [TrayIcon] as Tray
  [ProjectService] as Proj
  [JobService] as Job
  [JobGate] as Gate
  [EngineService] as Eng
  [MonitorService] as Mon
  package "BookTranslator.Core" {
    [TranslationRun] as Run
    [LlamaServerHost] as Host
    [EngineInstaller] as Inst
    [ResumableDownloader] as Dl
  }
}
node "llama-server.exe" as Llama
cloud "GitHub / Hugging Face" as Net
folder "Documents\\BookTranslator" as Projects
User --> Pages : browser, 127.0.0.1
User --> Tray
Pages --> Proj
Pages --> Job
Pages --> Eng
Pages --> Mon
Proj --> Projects
Job --> Run
Job --> Eng
Job --> Gate
Host --> Gate : IsJobRunning
Run --> Llama : /v1/chat/completions
Run --> Projects
Eng --> Host
Eng --> Inst
Inst --> Dl
Dl --> Net
Host --> Llama : start, /health, log
note right of Host : F2 - no SemaphoreSlim around start/stop
note right of Gate : new - the job's own calls pass
@enduml
```

### 7.2 Full run flow

Deviations from spec §6.3: sleep is blocked before the wait (F6); the engine check compares the profile id
only (F1); a failed attempt is retried once with an engine restart (F3).

```plantuml
@startuml
start
:User clicks Start (now or at HH:mm);
:Block sleep;
note right: F6 - before the wait, not after
if (Scheduled?) then (yes)
  :Wait in 15 s naps until the start time;
endif
if (Fingerprint differs from run.json?) then (yes)
  :Job fails with SettingsDriftException;
  :Run tab offers Restore or Reset;
  :Release sleep block;
  stop
endif
:Enter JobGate;
repeat
  if (Engine Ready with the same profile id?) then (no)
    :Start llama-server, wait for /health 200;
  else (yes)
  endif
  note right: F1 - id only, edited profile not detected
  :TranslationRun.ExecuteAsync;
backward :Restart the engine once;
repeat while (Attempt 1 failed and engine Failed?) is (yes)
note right: F3 - also after a failed first start
:Write EPUB + Markdown, update run.json;
:Leave JobGate, release sleep block;
stop
@enduml
```
