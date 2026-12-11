# Small fixes 2 — QA review (Phase 4)

Branch `feature/small-fixes-2` against `main` (commits `c5eca5f`, `1b74884`; PR #25).

## 1. Summary & verdict

Both items are implemented as specified: the run estimate counts only the time inside the model calls, `RunProgress`
carries a `Finish` instant, the job line counts down every second with `(~HH:mm)`, the tray tooltip shows
`done ~HH:mm`, and the Source tab marks unsaved changes and asks Stay / Discard changes when it is left.

- Build: `dotnet build BookTranslator.slnx` — succeeded, 0 warnings, 0 errors (App included).
- Tests: `dotnet test BookTranslator.slnx` — 907 passed, 0 failed, 0 skipped.
- Rules overview: regenerated, `Run.RemainingTime` (4/4) present, `Run.TrialLimit` 5 → 4, `Tray.*` counts updated.

**Verdict: ready to merge after the manual check (todo task 9).** No blocking or high findings; four low findings and
three notes below.

> **Re-review after the follow-ups (tasks 10–12), 2026-12-11:** see §6. Verdict there: ready to merge; the manual
> check was skipped by the user, so the UI parts (including F2's fix) are verified only by the build.

## 2. Spec compliance checklist

| Spec item | Status | Where |
|---|---|---|
| `RunProgress.Finish` (`DateTimeOffset?`) | ✅ | `TranslationRun.cs` (defaulted parameter, so no other caller changes) |
| Run estimate from model-call time only, title proposal excluded, retries included | ✅ | `ExecuteAsync`: timer around `Translator.TranslateAsync` only |
| Repair estimate from model time per asked line | ✅ | `RepairAsync`: timer around `repairer.RepairAsync` |
| No estimate before the first chunk, no division by zero | ✅ | `translatedWords > 0` / `asked > 0` guards |
| `Finish = now + Remaining` | ✅ | both paths |
| `JobPanel` 1 s countdown, never below zero, timer cancelled on dispose | ✅ | `TickAsync`, `Dispose` (same pattern as `Logs.razor`) |
| Text `ETA <duration> (~HH:mm)` in local time | ✅ | `JobPanel.Eta` |
| Finish after midnight: "only `HH:mm`" | ⚠ deviation | shows `ddd HH:mm` (job line) and `yyyy-MM-dd HH:mm` (tooltip), see F3 |
| Tray tooltip finish time within `Tray.TooltipLength` | ✅ | new scenario with a 200-character title, 127 characters |
| `SourceTab.DirtyChanged` + "Unsaved changes" marker | ✅ | title, languages, chunk size, PDF pages, profile |
| Set back → clean; Save → clean; failed Save → stays dirty | ✅ | `Dirty` compares with `Project`; failed Save does not reload |
| Leaving Source with a dirty draft asks Stay / Discard | ✅ | `Project.razor` `Select` / `Switch` |
| Scenarios of `Run.RemainingTime` (4) | ✅ | `Run.feature` |
| `Tray.StatusTooltip` examples | ✅ | `Tray.feature` |
| Backlog updated | ✅ (plus more, see F4) | `.doc/plans-issues.md` |
| Manual check | ⏳ open | todo task 9 |

## 3. Findings

### F1 — Low — the repair scenario does not prove the model-time change

`A repair estimates from the asked lines` expects 10 seconds after chunk 1. The old code (`elapsed since the repair
started / asked * pending`) also gives 10 seconds here, because nothing in the repair takes fake time outside the
requests. So for the repair only the new `Finish` is proven; a regression back to wall-clock time would stay green.
Small detail in the same place: `store.Read(id)` is evaluated inside the timed region (argument of `RepairAsync`);
negligible in practice.
**Recommendation:** accept as is (the run scenario 2 proves the principle), or add a step that advances the clock
outside the requests during a repair. Not worth a new step phrase now.

### F2 — Low — the unsaved flag survives a change of project on the same page

`Project.razor` resets `_sourceDirty` and `_pendingTab` only in `Switch`. Blazor reuses the page component when the
route goes from `/projects/a` to `/projects/b`; `OnParametersSet` only reloads the project. If that navigation happens
while the Source draft of A is dirty, B's new `SourceTab` starts clean and reports nothing, but the page still holds
`_sourceDirty = true`: the next tab switch in B asks about unsaved changes that do not exist (and A's draft was dropped
silently). I found no link today that goes from one project page straight to another (the layout has none), so this
needs a typed URL or a future link.
**Recommendation:** reset both fields when `Slug` changes (one line in `OnParametersSet`). Cheap; can wait for a
follow-up.

### F3 — Low — finish on another day: format differs from the spec and between the two places

The spec said a finish after midnight shows only `HH:mm`. As built, the job line shows `ddd HH:mm` (day name from the
server culture) and the tray tooltip `yyyy-MM-dd HH:mm` (the existing `TrayStatus.Time` helper, also used for the queue
start and the last outcome). Both are better than the spec (the day is no longer a guess) and both are recorded in the
todo done notes, but they are not the same.
**Recommendation:** accept, and correct the spec line in §4. Optional: use one format in both places.

### F4 — Low — the backlog change goes beyond task 8

Task 8 said "no other entry changed". The diff of `.doc/plans-issues.md` also moves "String table batches fail with
`unnumbered line`" to Done and adds three entries to "Waiting for a manual check" (Repair follow-ups, Chinese source
language, Drag and drop a book). The content looks right; it is housekeeping outside the task.
**Recommendation:** confirm that these edits were meant; nothing to revert if so.

### N1 — Note — tokens per second still use wall-clock time

The `token/s` value next to the ETA is still `tokens / elapsed since the run started`, so the model load and the title
proposal still lower it. Out of scope (the spec covers the estimate only).

### N2 — Note — leaving the project page by another link drops the draft silently

Only the tab switch is guarded, as agreed; the backlog Done line says so. A browser-level "leave page?" guard would be
its own design.

### N3 — Note — the countdown timer runs while no job is running

`JobPanel` ticks once per second for its whole life and re-renders only when `Finish` is set. Negligible cost; the
timer is cancelled on dispose, so no leak.

## 4. Recommended follow-ups

1. F2: reset `_sourceDirty` / `_pendingTab` on a `Slug` change (append to `todo.md` if accepted).
2. F3: correct spec §4 ("a finish after midnight shows the day"); optionally align the two formats.
3. Todo task 9: the manual check with the real model.

## 5. Diagrams (as built)

Run estimate and display. Deviation from the spec diagram: the tooltip shows the finish time as text (`done ~HH:mm`,
or with the date on another day) instead of the duration; the job line shows the day name on another day.

```plantuml
@startuml
participant TranslationRun
participant "Translator /\nRepairer" as Model
participant JobService
participant JobPanel
participant TrayStatus

TranslationRun -> TranslationRun : title proposal (not timed)
loop every chunk
  TranslationRun -> Model : TranslateAsync / RepairAsync
  note right : only this call adds to modelTime
  Model --> TranslationRun : result
  TranslationRun -> TranslationRun : Remaining = modelTime / done * left\nFinish = now + Remaining
  TranslationRun -> JobService : RunProgress(Remaining, Finish)
  JobService -> JobPanel : Changes
  JobService -> TrayStatus : Changes -> "done ~HH:mm"
end
loop every second while Finish is set
  JobPanel -> JobPanel : max(Finish - now, 0) "(~HH:mm)"
end
@enduml
```

Unsaved Source changes. Matches the spec diagram; the reset paths are added.

```plantuml
@startuml
start
:User edits a Source field;
note right
  Added by task 12: when Slug changes
  (OnParametersSet, _loadedSlug),
  _sourceDirty and _pendingTab are cleared
end note
:SourceTab renders, Dirty differs from the last report;
:DirtyChanged(true) -> Project._sourceDirty;
if (User clicks another tab?) then (yes)
  :_pendingTab = target, question card shown;
  if (Answer) then (Discard changes)
    :Switch: flags cleared, project reloaded, tab changes;
    :SourceTab recreated from the saved project;
  else (Stay, or Save / set back)
    :_pendingTab cleared, stays on Source;
  endif
else (no)
endif
stop
@enduml
```

## 6. Re-review of the follow-ups (tasks 10–12)

Scope: the uncommitted changes on top of `1b74884` (`Project.razor`, `Run.feature`, `RunSteps.cs`,
`.doc/rules-overview.md`, `todo.md`).

- Build: `dotnet build BookTranslator.slnx` — Core and Specs built; the App failed only at the copy step (MSB3027,
  `bin\Debug\...\BookTranslator.dll` locked by the running app, `dotnet.exe` 67556). The App built into the scratchpad
  with `-o`: 0 warnings, 0 errors.
- Tests: `dotnet test BookTranslator.slnx --no-build` — 908 passed, 0 failed, 0 skipped (907 + the new scenario).
- Rules overview: `Run.RemainingTime` 4/4 → 5/5; nothing else changed. `Meta` green.

**Verdict: ready to merge.** All three follow-ups are done as written; one low finding and one note.

| Follow-up | Status | Check |
|---|---|---|
| T5 — task 5 done note names `it will be done at {}` | ✅ | `todo.md` task 5 |
| T4 — "A chunk already on disk gives no estimate" | ✅ | The on-disk chunk is reported with `Completed = 1` and `translatedWords = 0`, so `ReportAfter(1)` really hits the resumed case, not the start report. Without the guard, `TimeSpan.Zero / 0` gives NaN and throws, so the scenario can fail. The generalised step keeps the old check for chunk 0 (`ReportAfter(0)` is the start report of the last run). |
| F2 — unsaved flag cleared on a `Slug` change | ✅ (build only) | `_loadedSlug` compared in `OnParametersSet`; the first call also sets it (fields are already clear then). `Reload()` still runs on every parameter set, as before. |

### F5 — Low — F3's spec correction was not carried out

Follow-up 2 of §4 (correct `spec.md` §4: "a finish after midnight shows the day") is not in the accepted list and the
spec still says "shows only `HH:mm`". The as-built behaviour is recorded in the todo done notes and in F3, so nothing
is lost, but the spec and the code disagree.
**Recommendation:** fix the one line in `spec.md` §4 (back in Phase 1 terms, the user approves the wording), or accept
F3 explicitly as a known deviation.
**Resolved 2026-12-11:** the user chose the fix; `spec.md` §4 now describes both formats.

### N4 — Note — "Task 9 stays open" no longer matches the todo

The follow-up header says the manual check stays open and task 12's verification is "folded into task 9", but task 9 is
marked `[x]` as skipped. So F2's fix, the countdown, the marker and the Stay / Discard question have no hands-on check.
That is the user's decision (2026-12-11); the backlog's "Waiting for a manual check" line still covers it.
