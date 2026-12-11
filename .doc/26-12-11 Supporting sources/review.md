# Review — User languages and supporting sources (Phase 4)

Compared: `git diff main` (branch `feature/supporting-sources`, Phase 3 work still uncommitted in the working tree)
against `spec.md` (with F1–F12 worked in) and `todo.md` (tasks 1–15 done, 16 open for the user).

## 1. Summary & verdict

Build green (0 warnings), **695 tests passed**, 0 failed (`dotnet test BookTranslator.slnx -c Release`). The
implementation follows the spec closely: the fallback chain (steps 2–4), the lazy pairing (F2), the tolerant profile
read (F5), the settings save that keeps the list (F1), the hash recording (F8), the `.incoming` temp file (F9), the
given-up listing (F3, F6) and the counting (F10) are all there and covered by scenarios. No logic error or leak found.

One spec example has no scenario (R1: a book project refusing a supporting source), and the Phase 3 work is not
committed yet (R2). The rest are low-severity remarks.

**Verdict: ready for the manual check (task 16) after R1 is closed; R2 before anything else.**

## 2. Spec compliance checklist

| Spec item | Status | Where |
|---|---|---|
| §3.1 `UserLanguages` (`Reads`, `Rank`, `Validate`, canonical names) | ✅ | `Core/Languages/UserLanguages.cs` |
| §3.1 `CefrLevels.Describe`, `LanguageOrder.For` | ✅ | `Core/Languages/CefrLevels.cs`, `LanguageOrder.cs` |
| §3.1 tolerant read, other settings kept (F5) | ✅ | `UserLanguagesJsonConverter`, `AppSettings.Languages` |
| §3.2 record, path `source/supporting/<12 hex>/<File>` | ✅ | `SupportingSource.cs`, `ProjectPaths.Supporting` |
| §3.2 upload steps 1–5 (book refused, sanitize, `; line `, `.incoming`, hash, format) | ✅ code / ⚠️ test (R1) | `FileProjectStore.AddSupportingAsync` |
| §3.2 remove, move (no-op at the edge) | ✅ | `RemoveSupporting`, `MoveSupporting` |
| §3.2 settings save keeps the stored list (F1) | ✅ | `FileProjectStore.SaveSettings`, `ProjectService.Save` |
| §3.2 changes refused while a job runs | ✅ | `ProjectService.EnsureIdle`, `SourceTab.SupportingLocked` |
| §3.3 pairing: first id, missing id, no letter, structural tokens | ✅ | `SupportingTexts.Build` |
| §3.3 pairing built lazily; unreadable file fails only a job that gives up (F2) | ✅ | `Lazy<SupportingTexts>`, `ReadSupporting` |
| §3.4 step 2: list order, `From` = source language, primary's tokens, not suspect vs supporting text | ✅ | `GiveUpAsync`, `AskAloneAsync(…, primary, …)` |
| §3.4 step 3: best rank, list order on ties, primary does not compete (Q1), format note (F7) | ✅ | `GiveUpAsync` (stable `OrderBy`) |
| §3.4 step 4 unchanged without supporting sources | ✅ | existing `StringTable.Fallback` scenarios untouched |
| §3.4 notes: `asking 1 string via …`, failed sources to the log (Q3) | ✅ | `job.OnNote` in `GiveUpAsync` |
| §3.5 `IsGivenUp`, `GivenUp` reason, listed once, open until accepted (F3, F6) | ✅ | `LineWarnings`, `StringTableSource.Suspects` |
| §3.5 Repair: given-up lines go to steps 2–4 only, old `<primary failure>` reused | ✅ | `RepairAsync`, `LineWarnings.GivenUpReason` |
| §3.4/§3.5 `Failed` counts steps 3 and 4 only; a no-request line still counts in `Asked` (F10) | ✅ | `RepairAsync` |
| §3.5 not in `RunFingerprint` | ✅ | `StringTable.SupportingNoDrift` |
| §3.6 `RunPlan.Reader` → `ChunkJob.Reader`, every job kind | ✅ | `JobService` (one `RunPlan` for run, trial, Translate again, Repair) |
| §3.6 Setup "Your languages", Source tab "Supporting sources", `LanguageOptions` everywhere | ✅ (checked by hand, tasks 12–13) | Razor files |
| §3.6 Review tab: `given up` count, button count | ✅ (checked by hand, task 14) | `ReviewTab.razor` |
| §2 docs: README, backlog (Favorite languages → Done, two new ideas) | ✅ | `README.md`, `.doc/plans-issues.md` |
| §5 every example row has a scenario | ⚠️ one row missing (R1) | `StringTable.feature` |
| `.doc/rules-overview.md` regenerated | ✅ | 101 ✅, 1 ◐; the six new `StringTable.Supporting*` and four `Languages.*` rules listed |

Deviations from the spec, all small and intended:

- `IProjectStore.SaveSettings` is a new Core method (not in spec §2); `todo.md` records it as the testable place of F1.
- `Steps/SupportingSteps.cs` is a new step file (spec §2 named `StringTableSteps.cs`); recorded in task 4.
- `UserLanguages.Validate` also refuses an undefined level (`"<name> has no known level."`), e.g. a numeric `99` in a
  hand-edited `settings.json`. Beyond the spec, harmless; the converter turns it into an empty profile like any other
  refusal.
- Another format than the primary's is refused with `The file is a <X>, the primary source a <Y>.` (the spec named no
  message).
- The Repair outcome message changed to `n still not translated` (task 14 note).
- Repair writes no `asking n strings one by one` note when only given-up lines are handled (none is asked from the
  primary). Sensible; the spec did not say.
- Out of scope on this branch: commit `f5589c4` (user guide: another model). Not part of this feature; fine to ship in
  the same PR if the user wants, but the PR description should say so.

## 3. Findings

| ID | Severity | Finding |
|---|---|---|
| R1 | Medium | Test gap: spec §5 "Upload" row *a book (EPUB) project, any file → refused: `Only a string table can have supporting sources.`* has no scenario. The step `Given a book project` exists in `SupportingSteps.cs` but no feature file uses it (dead step). The rule text of `StringTable.SupportingUpload` says "A book project accepts none", so the rule is only partly checked although the overview shows ✅. The code path (`AddSupportingAsync`, first check) is there, and the Source tab hides the part for books (only by `IsStringTable`; task 13 did not open a book project). |
| R2 | Medium (process) | All Phase 3 work is uncommitted: 24 modified and 8 new files, `.version/pr-21` included (the plan put the marker into the commit of task 1). One bad `git checkout` or `stash` away from losing the feature. |
| R3 | Low | A given-up line whose primary text has no usable supporting text in any source (id missing, structural tokens differ, no letter) is listed open and handled by every Repair without any request: step 4 again, same text, same warning, the chunk rewritten. This is the agreed F3 option A, but the outcome message `Fixed n chunks: m lines asked again, k still not translated.` says "asked again" for lines that were not asked. Likely for many of the 28 RDR2 `structural tokens differ` lines, since the English text of such an id may differ in tokens too. Suggest wording such as `m lines handled again` (no rule change). |
| R4 | Low | `FileProjectStore.AddSupportingAsync` takes the language as given (`language.Trim()`): no check against `LanguageCodes`, and a null language throws `NullReferenceException`. The App only passes a selector value, so it cannot happen today; a `Validate`-like canonical-name check would match the profile's handling. |
| R5 | Nit | Source tab: the language selector of "Supporting sources" is not disabled while a job runs (the file input and the buttons are). Choosing a language then does nothing harmful, it only looks enabled. |
| R6 | Nit | `ProjectPaths.Supporting` uses `Sha256[..12]`: a hand-edited `project.json` with a shorter hash throws `ArgumentOutOfRangeException` on every load that touches the path. Same trust level as the rest of `project.json`; mention only. |

Checked and found fine (no finding):

- `TranslateAsync` dropped the `?? text.Trim()` fallback: every index is either translated by the batch or in the
  `alone` list (`AskBatchAsync` returns all others), so `translated[i]!` holds.
- The pairing key is the batch text, which is the unit text itself (`StringBatcher.Plan` takes distinct `u.Text`), so
  `SupportingTexts.For` cannot miss.
- `GivenUpReason` finds the end of the file name at the first `" (`; Windows file names hold no `"`, so the reason may
  contain quotes and parentheses safely.
- The other project saves (`ProjectMetadata.Save`, `RestoreSettings`, `WithRecordedHash`) load the project right
  before saving, so they cannot drop a supporting source added meanwhile.
- `UserLanguagesJsonConverter`: a `null` entry or a null language in `others` ends in `Canonical("")` →
  `InvalidOperationException` → empty profile, not a crash. No recursion: the converter sits on the property, not on
  the type.
- A failed upload leaves nothing: the temp folder is deleted in `finally`; a failure after the move leaves an orphan
  folder that the next add of the same content overwrites (`overwrite: true`).

## 4. Recommended follow-ups

1. **R2** — commit the Phase 3 work (with `.version/pr-21`) now, before the manual check; the user approves the
   message first.
2. **R1** — add the scenario `A book project accepts no supporting source` under `StringTable.SupportingUpload`, using
   the existing `Given a book project` step; regenerate the overview.
3. **R3** — reword the Repair outcome message (`handled again`), or keep it and accept the wording.
4. **R4, R5** — optional small fixes; R6 needs nothing.
5. Task 16 (manual check on the German RDR2 project) stays with the user. Worth watching there: how many of the 42
   given-up lines get a paired English text at all (R3).

## 5. As-built diagrams

The fallback chain as built, with the Repair entry. Matches spec §6; the only addition is the Repair path that skips
step 1 for a given-up line.

```plantuml
@startuml
start
if (Repair of a given-up line?) then (yes)
  :Take <primary failure> from the old warning;
  note right: as built: no request to the primary
else (no)
  :Ask the primary text alone (step 1);
  if (good answer?) then (yes)
    :Store the translation;
    stop
  endif
endif
if (project has supporting sources?) then (yes)
  :Build the pairing once per job (lazy, F2);
  while (next source with a paired text?) is (yes)
    :Ask its text alone, From = its language (step 2);
    if (primary's structural tokens, not suspect?) then (yes)
      :Store it, warning "translated via";
      stop
    endif
    :Note "no translation via ...";
  endwhile (no)
  if (a paired source the user reads?) then (yes)
    :Keep the best-ranked text (step 3);
    note right: equal ranks keep the list order
    stop
  endif
endif
:Keep the primary text (step 4);
note right: R3: repeated on every Repair\nwhen no source has a paired text
stop
@enduml
```

Where the data comes from, as built. Matches spec §6, plus `SaveSettings` (F1) and the Review tab's check.

```plantuml
@startuml
package "App" {
  [Setup page] as Setup
  [Source tab] as SourceTab
  [Review tab] as Review
  [JobService] as Jobs
  [ProjectService] as Projects
}
package "Core" {
  [UserLanguages] as Langs
  [FileProjectStore] as Store
  [StringTableSource] as Source
  [SupportingTexts] as Pairing
  [BatchTranslator] as Translator
}
database "Files" {
  [settings.json] as Settings
  [project.json] as ProjectJson
  [source/supporting/<hash>/] as SupportingFiles
  [chunks + run.json] as Chunks
}
Setup --> Langs : validate
Setup --> Settings : languages
SourceTab --> Projects : add / move / remove / save
Projects --> Store : refused while a job runs
Store --> ProjectJson : SupportingSources
Store --> SupportingFiles
Jobs --> Settings : read profile
Jobs --> Source : RunPlan + Reader
Source --> Pairing : only when a string is given up
Pairing --> Translator : paired texts
Translator --> Chunks : line + warning
Review --> Source : check (given up)
Review --> Jobs : Repair
note right of Store : SaveSettings keeps the stored list (F1)\nnew in IProjectStore, not in spec §2
@enduml
```
