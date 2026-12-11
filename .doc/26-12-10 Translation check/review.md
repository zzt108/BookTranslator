# Review — Translation check

Phase 4 QA review of `feature/translation-check` (draft PR #19) against `spec.md` (D1–D14), 2026-12-11.
Diff: `git diff main...HEAD`, 4 commits, 27 files.

## 1. Summary & Verdict

The feature is built as specified: one pure check (`SuspectLines`), used during a run (`AskBatchAsync`,
`AskAloneAsync`) and for stored chunks (`ILineRepairer.FindSuspects`, `RepairAsync`, `CheckLine`), with accepted lines in
`accepted.json` and the Review tab's check, repair, accept, undo and line edit. Every rule of §5 has its scenarios, the
rules overview is current, and the build and the suite are green.

- Build: `dotnet build BookTranslator.slnx` (Debug): 0 warnings, 0 errors. The Release build could not copy
  `BookTranslator.App` because the running app holds its Release DLLs; Core and Specs built.
- Tests: `dotnet test BookTranslator.slnx`: 581 passed, 0 failed, 0 skipped (Debug and Release).

**Verdict: ready to merge after the manual check (task 11).** No finding blocks the merge. The open points are the
manual check itself (F1) and small robustness, test and UI follow-ups (F2–F8).

## 2. Spec Compliance Checklist

| Spec item | Status | Where |
|---|---|---|
| §3.1 `SuspectLines.Check`: three reasons in order, sentence end with closers, tokens removed, words by `CountWords` | ✅ | `SuspectLines.cs` |
| §3.1 / D10 whitespace runs (U+00A0 included) compare as one space, also for `repeated` | ✅ | `SuspectLines.Plain` (`Split(null)` splits on every `char.IsWhiteSpace`) |
| §3.2 batch answer: `again` = gaps ∪ token mismatches ∪ suspects; mismatched lines get null, so no second reason | ✅ | `AskBatchAsync` |
| §3.2 note joins salvage reason, `structural tokens differ`, suspect reasons in §3.1 order | ✅ | `AskBatchAsync`, `SuspectReasons` |
| §3.2 alone answer: suspect → `NumberedLinesException(reason)`, not handed to `OnRejected` | ✅ | `AskAloneAsync` |
| §3.3 `SuspectLine`, `ChunkRepair`, `RepairResult`, `ILineRepairer` | ✅ | `ILineRepairer.cs` |
| §3.3 `FindSuspects`: `EnsureSameLayout` first, missing or unreadable batch skipped, kept before = `unchanged` + `source text kept (` entry | ✅ | `StringTableSource.FindSuspects`, `Suspects` |
| §3.3 `LineWarnings.Format` / `Parse` (split only before `line <n>: `) / `Merge` | ✅ | `LineWarnings.cs` |
| §3.3 `TranslationRun.RepairAsync`: refuses trial and non-repairer, retry count unchanged, writes per chunk, empty result at once | ✅ | `TranslationRun.RepairAsync`, `LoadRepairable` |
| §3.3 / D12 `CheckLine` + `TranslationSources.SaveLine`: only that line and its entry change | ✅ | `StringTableSource.CheckLine`, `TranslationSources.SaveLine` |
| §3.4 `JobKind.Repair` through the interactive slot, drift check at the button and in `RunAsync` | ✅ | `JobService.Repair`, `RunAsync` |
| §3.4 `needsModel` only with an open suspect line | ✅ | `TranslationRun.NeedsRepair` |
| §3.4 outcome messages `Fixed … chunks: …` / `Nothing to fix.` | ✅ | `JobService.RunAsync` |
| §3.4 Review tab: summary with open count first (D11), list, chunk button selects and focuses (D14), list checked again when the job ends | ✅ | `ReviewTab.razor` |
| §3.4 / D13 status next to the buttons, time of the check, buttons disabled while checking or saving, sticky error box | ✅ | `ReviewTab.Status`, `_doing`, `.sticky-error` |
| §3.5 `AcceptedLines`: one lock, `Json.Write`, unreadable → empty for `Load`, refused for `Accept`/`Undo` | ✅ | `AcceptedLines.cs` |
| §3.5 accepted line not asked; `RepairAsync` loads the file per chunk; a chunk with nothing left is not written or counted | ✅ (read in code, as todo 15 asks) | `StringTableSource.RepairAsync`, `TranslationRun.RepairAsync` (`Asked == 0` → `total--`) |
| §3.5 Accept/Undo also while a job runs; a click changes its row only | ✅ | `ProjectService.Accept`/`Undo`, `ReviewTab.SetAccepted` |
| D9 / D11 wording: no `kept before` or `Fix flagged lines` left in UI, README or docs | ✅ | only the code comment in `TranslationRun.OpenSuspects` and the identifier `KeptBefore` |
| §5 rules `SuspectLines`, `SuspectRetry`, `StoredCheck`, `Repair`, `Accepted`, `LineEdit` with every example row | ✅ | `StringTable.feature` |
| §5 `Unescape` knows `\u00A0` | ✅ | `BookArgumentTransformations.cs` |
| Rules overview regenerated, `Meta` green | ✅ | `.doc/rules-overview.md` |
| `.version/pr-19` marker | ✅ | `.version/pr-19` |
| Manual check (task 11) | ❌ open | `todo.md` |

Not in spec §2 but changed: `src/BookTranslator.Core/Translation/TranslationSource.cs` (`SaveLine`, named in §3.3),
`src/BookTranslator.App/wwwroot/app.css` (D13 sticky error, list height), `docs/user-guide.md` (separate docs commit).
All three belong to the feature; §2 is only incomplete (F8).

Checked and found sound:

- A full run that steps aside for the repair leaves through `RunYieldedException` and reloads `run.json` in
  `OpenManifest` when it resumes, so it does not overwrite the warnings the repair saved.
- `Json.Read` returns null for invalid JSON (`"x"` included), which is what `AcceptedLines` relies on.
- `ReviewTab.OnChangedAsync` tells repairs apart by `JobOutcome` value equality; `Finished` makes two equal messages
  distinct, so a second `Nothing to fix.` still refreshes the tab.

## 3. Findings

| # | Severity | Finding |
|---|---|---|
| F1 | Medium (process) | Manual check (task 11) is open. Tasks 16 and 21 also name what was not tried: a refusal on the tab, a click while a job runs, `Saving…` and the waiting text. |
| F2 | Low | A chunk that turns unreadable or missing between the check and its turn stops the whole repair. |
| F3 | Low | `Stop` inside a chunk drops the lines of that chunk already answered. |
| F4 | Low | One repair loads the source 4 times and walks every stored chunk twice before its first request. |
| F5 | Low (tests) | A few refusals and joins have no scenario. |
| F6 | Nit | The status line shows another project's interactive job as "Waiting for its turn" and hides this tab's last outcome. |
| F7 | Nit | Singular counts read as plural: `1 suspect lines in 1 chunks`, `Fixed 1 chunks: 1 lines asked again`. |
| F8 | Nit (docs) | Spec §2 misses three changed files. |

**F1. Manual check open.** The feature's real target, the RDR2 `german-translation` project, has not been checked with
the final build: the D10 counts (about 86 `unchanged`, 8 `source echoed`, `0001_0260` line 30), the full repair with
progress and `Stop`, the second check, accept/undo across a restart, the row edit and the D13/D14 feedback. Run it before
the merge; F4 can be timed at the same time.

**F2. Changed chunk mid-repair.** `StringTableSource.RepairAsync` parses the stored text with `NumberedLines.Parse`, and
`TranslationRun.RepairAsync` reads it with `store.Read`. A chunk edited outside the app (broken numbering) or deleted
after `FindSuspects` throws `NumberedLinesException` or `FileNotFoundException`, which ends the job with a raw message.
The chunks done so far stay saved, and the app's own `Save` and `SaveLine` are refused while the job runs, so only an
edit outside the app reaches this. Suggested: skip such a chunk like `FindSuspects` does (`total--`, no write).

**F3. Stop inside a chunk.** A chunk is written only when all its open lines are answered. `Stop` during chunk 135
(20 suspect lines, about 30 s) discards the answers of that chunk. The spec's "`Stop` keeps what is fixed" holds at chunk
level, so this is not a deviation. Worth a sentence in the README if users stop often; otherwise leave it.

**F4. Repeated loading.** For one click: `EnsureNoDrift` at the button and again in `RunAsync` (each loads the source),
`NeedsRepair` (load + `FindSuspects` over every chunk), then `RepairAsync` (load + `FindSuspects` again). On the RDR2
table (49 365 lines, 1407 chunks) this is a delay before `Starting the engine…`; it was not measured. Accept it if the
manual check shows a delay of a second or two. Otherwise, have `NeedsRepair` and `RepairAsync` share one loaded source.

**F5. Test gaps.** In line with §5, which lists only these rows, but cheap to add:

- `StringTable.LineEdit`: a line break, a character XML cannot hold, a changed batch plan (spec §3.3 names all three
  refusals; only the empty text has a scenario).
- `StringTable.Repair`: a trial plan and a book refused; no `run.json` (chunks fixed, no warning stored).
- `StringTable.SuspectRetry`: a note that joins two reasons, for example `(structural tokens differ; unchanged)` or
  `(unchanged; repeated)`. The join order of §3.2 is otherwise untested.

**F6. Status of other jobs.** `ReviewTab.Status` falls back to `Jobs.IsInteractiveBusy`, which is also true for a trial or
retranslation of another project. The tab then reads "Waiting for its turn…" although nothing waits for this tab, and a
`Saved 0001_0115 line 38.` outcome is hidden until that job ends. Suggested: show the waiting text only while this
project's repair is pending.

**F7. Plurals.** `ReviewTab.Summary` and the outcome message in `JobService.RunAsync` always use the plural.

**F8. Spec §2.** Add `TranslationSource.cs`, `app.css` and `docs/user-guide.md`, or note that the user guide came as a
separate docs commit.

## 4. Recommended Follow-ups

1. F1: the manual check on `german-translation` (task 11), timing the start of a repair for F4.
2. F2 and F5 as tasks in `todo.md` if accepted (small, Core only, with scenarios).
3. F6 and F7 as one small UI task.
4. F8: a one-line spec fix.
5. F3, F4: only if the manual check shows they matter.

## 5. As-built Diagrams

One line of a batch answer in a run: as in spec §6. No deviation.

```plantuml
@startuml
start
:line of a batch answer;
if (gap or token mismatch?) then (yes)
  :ask alone;
elseif (suspect? (unchanged, echoed, repeated)) then (yes)
  :ask alone;
  note right: suspect check gets null for gaps and mismatches
else (no)
  :keep the line;
  stop
endif
if (tokens right and not suspect\nwithin 3 attempts?) then (yes)
  :keep the answer;
else (no)
  :keep the source text;
  :warning "source text kept (reason)";
endif
stop
@enduml
```

Fixing stored chunks, as built. Deviation from spec §6: `NeedsRepair` walks the chunks once more before the engine
starts (F4), and each chunk loads `accepted.json` and recomputes its open lines at its turn.

```plantuml
@startuml
actor User
participant "Review tab" as UI
participant "JobService" as Jobs
participant "TranslationRun" as Run
participant "StringTableSource" as Source
database "chunks, run.json,\naccepted.json" as Files
participant "ILlmClient" as Llm

User -> UI : Translate open lines again
UI -> Jobs : Repair(slug)
Jobs -> Jobs : EnsureNoDrift
Jobs -> Run : NeedsRepair(plan)
note right : extra FindSuspects walk (F4)
Run -> Source : FindSuspects
Jobs -> Run : RepairAsync(plan)
Run -> Source : FindSuspects (open lines only)
loop each chunk with open lines
  Run -> Source : RepairAsync(stored, warning)
  Source -> Files : load accepted.json
  loop each line still open
    Source -> Llm : the line alone
    Llm --> Source : answer or failure
  end
  alt nothing left to ask
    Source --> Run : Asked = 0
    Run -> Run : total - 1, no write
  else
    Source --> Run : chunk text, merged warning
    Run -> Files : write chunk, save warning
  end
end
Run --> Jobs : RepairResult
Jobs --> UI : outcome, list checked again
@enduml
```

Editing a line in the list: as in spec §6. `CheckLine` also runs `EnsureSameLayout`, and the list is checked again after
the save.
