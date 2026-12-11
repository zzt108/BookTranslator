# Small fixes 2 — spec (Phase 1, draft)

## 1. Context & Goal

**ETA.** `TranslationRun` computes `Remaining` only when a chunk is done (`elapsed / translatedWords * remainingWords`;
string table repair: `elapsed / asked * pending`) and `JobPanel` re-renders only on `JobService.Changes`, so the
shown duration is frozen for the length of a chunk. `elapsed` is measured from before the first request, so the model
load and the title proposal inflate the time per word. Goal: the time per word comes from the model calls only; the
progress carries a finish time; the job line counts down every second and shows the finish time.

**Unsaved Source fields.** `Project.razor` keys the tab area by `Slug/_tab`, so `SourceTab` is recreated when the user
switches tab: draft values (languages, chunk size, PDF pages, profile, project title) are dropped without a word, and
the job then runs with the stored values. Goal: the user is warned before that happens.

## 2. Affected Files

Modify:
- `src/BookTranslator.Core/Translation/TranslationRun.cs` — `RunProgress` gets `Finish` (`DateTimeOffset?`); the run
  and the repair measure time inside the model calls only.
- `src/BookTranslator.App/Components/Shared/JobPanel.razor` — 1 s re-render while a job with `Finish` runs; text
  `ETA <duration> (~HH:mm)`.
- `src/BookTranslator.Core/Status/TrayStatus.cs`, `src/BookTranslator.App/Hosting/TrayTooltip.cs` — the tooltip may
  show `~HH:mm`; only if the tooltip length rule (`Tray.TooltipLength`) still holds.
- `src/BookTranslator.App/Components/ProjectTabs/SourceTab.razor` — reports whether its draft differs from the stored
  project (`EventCallback<bool> DirtyChanged`), and marks it next to Save.
- `src/BookTranslator.App/Components/Pages/Project.razor` — keeps the flag; leaving the Source tab with a dirty draft
  asks first (see open question 1).
- `tests/BookTranslator.Specs/Features/Run.feature`, `Tray.feature`, `tests/BookTranslator.Specs/Steps/RunSteps.cs`.
- `.doc/plans-issues.md` — move both issues to Done at the end.

## 3. Architecture & Data Flow

- **Clock:** `TranslationRun` already has `TimeProvider`. A running total of the time spent inside
  `source.Translator.TranslateAsync` (and `repairer.RepairAsync`) replaces `time.GetElapsedTime(started)` in the
  estimate. The title proposal and anything before the first request are not counted. Retries stay in (they are part of
  the real cost per word).
- **Estimate:** `Remaining = modelTime / translatedWords * remainingWords` (repair: `modelTime / asked * pending`);
  unchanged shape, so `Remaining` stays; `Finish = time.GetUtcNow() + Remaining` is added next to it.
- **Display:** `JobPanel` shows `Finish - now` (never below zero), re-rendered by a 1 s `PeriodicTimer` while
  `Progress.Finish` is set; text `ETA 1 h 1 min (~14:35)` (local time). Before the first chunk: "known after the first
  chunk", as now.
- **Unsaved warning:** `SourceTab` compares its fields with `Project` (the existing `LanguagesUnsaved` is the model) and
  raises `DirtyChanged`; `Project.razor` holds `_sourceDirty`.
- SOLID: no new service; `RunProgress` stays a plain record; the UI never computes the estimate, it only counts down.

## 4. Edge Cases & Risks

- Resumed run: only chunks translated in this session count towards `translatedWords`; chunks already on disk are not
  in `remainingWords`. Unchanged.
- No model time yet (first chunk running): `Finish` is `null`. A chunk of 0 words: no division by zero.
- Finish time passes while the last chunk runs: the countdown stops at 0, it does not go negative or wrap.
- Timer lifetime: the `PeriodicTimer` is cancelled on dispose of the component (memory leak and
  `ObjectDisposedException` as in `Logs.razor`).
- Daylight saving: `~HH:mm` is local time from a UTC instant. A finish on another day shows the day too: `ddd HH:mm`
  on the job line, `yyyy-MM-dd HH:mm` in the tray tooltip (the existing `TrayStatus.Time` format). Corrected
  2026-12-11 to the as-built behaviour (`review.md` F3, F5).
- Tray tooltip length limit (Windows 127 characters): `~14:35` must not break `Tray.TooltipLength`.
- Unsaved flag: a field set back to the stored value is clean again; a Save clears it; a failed Save keeps it.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (decided 2026-12-11). One new rule; the wording below is a draft for the user's approval.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Run.RemainingTime` | New (the existing scenario "The remaining time follows the words that are left" moves here from `Run.TrialLimit`) | see the block below | Q3, Q4 | `Run.feature` |
| `Tray.StatusTooltip` | Changed only if Q3 is "yes" | a tooltip with `~HH:mm` stays within `Tray.TooltipLength` | Q3 | `Tray.feature` |

Draft `Rule:` block:

```gherkin
Rule: Run.RemainingTime
  The remaining time and the finish time of a run are estimated from the time the model calls took per word so far;
  the time before the first request, such as the model load or the title proposal, is not counted. A repair
  estimates from the time per asked line. Nothing is estimated before the first chunk is done.

  Scenario: The remaining time follows the words that are left
    Given a book with chunks of "10", "100" words
    And every request takes 10 seconds
    When a trial of 2 chunks is run
    Then the remaining time after chunk 1 is 100 seconds
    And the finish time after chunk 1 is 100 seconds after chunk 1 was done

  Scenario: The title proposal does not count
    Given a book with chunks of "10", "10" words
    And the title proposal takes 50 seconds
    And every request takes 10 seconds
    When a full run is made
    Then the remaining time after chunk 1 is 10 seconds

  Scenario: A repair estimates from the asked lines
    Given a repair of 4 lines in 2 chunks, every line takes 10 seconds
    Then the remaining time after chunk 1 is 20 seconds

  Scenario: Nothing is estimated before the first chunk is done
    Given a book of 3 chunks
    When a full run is started
    Then the first reported progress has no remaining time and no finish time
```

Notes: the first scenario keeps its current steps plus one new step phrase for the finish time (reason: the finish time
is the new output). "The title proposal takes {int} seconds" is new too, needed to prove the exclusion. "A repair of
… lines" may reuse the repair steps of `StringTable.Repair`; to be checked in Phase 2.

UI parts (the 1 s countdown, the dirty marker, the leave confirmation) are Blazor components with no bUnit in the
repo; they are checked by hand (manual check task in `todo.md`).

## 6. Diagrams

```plantuml
@startuml
participant TranslationRun
participant JobService
participant JobPanel
participant TrayTooltip

TranslationRun -> TranslationRun : time spent in model calls only
TranslationRun -> JobService : RunProgress(Remaining, Finish)
JobService -> JobPanel : Changes
loop every second while Finish is set
  JobPanel -> JobPanel : show Finish - now, "(~HH:mm)"
end
JobService -> TrayTooltip : Changes (Finish -> "~HH:mm")
@enduml
```

```plantuml
@startuml
start
:User edits a Source field;
:SourceTab: draft differs from the stored project;
:DirtyChanged(true) -> Project.razor;
if (User switches tab?) then (yes)
  :Ask: stay or discard;
  if (Discard?) then (yes)
    :Draft dropped, tab changes;
  else (stay)
  endif
else (no)
endif
stop
@enduml
```

## Open questions

1. ~~What does "warning" mean when the draft is lost on tab switch?~~ Decided 2026-12-11: a marker "Unsaved changes"
   next to **Save**, and a stay / discard question when switching tabs with a dirty draft.
2. ~~Example Mapping~~ Decided: yes, see §5.
Q3 and Q4 decided 2026-12-11: as recommended (finish time in the tooltip if it fits the length rule; fake-clock seconds
in the scenario). The wording of `Run.RemainingTime` is approved; no Phase 1b.

3. **Finish time in the tray tooltip?** Today `~1 h 20 min left` is frozen between chunks as well, so a finish time
   (`~14:35`) is the part that does not go stale. Cost: a changed tooltip text and its table in `Tray.feature`.
   Recommendation: yes, if it fits the length rule; otherwise leave the tooltip as it is.
4. **The "finish time" scenario needs an exact instant.** With a fake clock the finish is start + elapsed + remaining;
   the scenario states it as seconds after the moment the chunk was done. Recommendation: keep it so, no wall-clock
   times in the feature file.
