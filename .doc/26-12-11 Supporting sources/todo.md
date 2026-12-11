# User languages and supporting sources — tasks

Spec: `spec.md` (approved 2026-12-11, spec review F1–F12 worked in; rule texts and examples in §5).
Branch: `feature/supporting-sources`.

Every task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` (add
`-c Release` while the app is running: it holds the Debug DLLs). A task that changes a rule or its scenarios also
regenerates the overview:
`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.

`.version/pr-<N>` is created right after the draft PR is opened and goes in with the commit of task 1.

The test project references only Core, so every rule is checked in Core. The App parts (tasks 12–14) have no
automated test and are checked by hand (task 16).

One planning detail beyond the spec's file list: the F1 example ("settings saved from a page opened before the add")
needs a testable place, so the merge lives in Core (task 5) and `ProjectService.Save` calls it.

## User languages

- [x] **1. Profile model.** `Core/Languages/UserLanguages.cs`: `CefrLevel`, `KnownLanguage`, `UserLanguages` (`Empty`,
  `Reads`, `Rank`, `Validate` with canonical names), §3.1. New `Features/Languages.feature` and `Steps/LanguageSteps.cs`:
  rules `Languages.Reads` (table "Reads") and `Languages.Profile` (table "Profile", the rows without `settings.json`).
  **Verification:** every row passes; the three refusals carry the exact messages of §5; overview regenerated.

  Done: `Languages.Reads` and `Languages.Profile` green. All step phrases in `LanguageSteps.cs` are new: no existing step is about the user's languages.
- [x] **2. Tolerant reading and storing.** `UserLanguagesJsonConverter` (§3.1, F5); `AppSettings.Languages` with the
  converter; `SettingsStore.SetLanguages` (validate, write). `Languages.Profile`: the three `settings.json` rows, read
  through `Json.Read` with a test record that carries the same converter and a projects root.
  **Verification:** the `"B3"` and the double-English rows give an empty profile and keep the projects root; a file
  without `languages` reads as empty; the converter also writes (round-trip row or check); overview regenerated.

  Done: the `settings.json` rows, a null and a wrong-shape value, and a round trip are green. `SettingsStore.SetLanguages` itself is in App and has no test.
- [x] **3. Selector order and level texts.** `Core/Languages/LanguageOrder.cs`; `CefrLevels.Describe`. Rules
  `Languages.SelectorOrder` and `Languages.LevelText`.
  **Verification:** the three order rows and the six level texts (en dash included) pass; overview regenerated.

  Done: order and level text scenarios green; 651 tests, overview regenerated.

## Supporting sources of a project

- [x] **4. Upload.** `Projects/SupportingSource.cs`, `TranslationProject.SupportingSources`,
  `ProjectPaths.Supporting`, `IProjectStore.AddSupportingAsync` (§3.2, steps 1–5; F8, F9, the `; line ` refusal).
  Rule `StringTable.SupportingUpload` (table "Upload").
  **Verification:** every row passes; each refusal leaves the list unchanged, no file under `source/supporting/` and
  nothing under `.incoming`; an old `project.json` without `supportingSources` reads as an empty list; overview
  regenerated.

  Done: rule `StringTable.SupportingUpload` green. The steps are in a new `Steps/SupportingSteps.cs` rather than `StringTableSteps.cs`, which was long already; all phrases are new (no existing step reaches the store). The string table fixture now lays its project out under `projects/book`, so the store can load it.
- [x] **5. Remove, move, keep on save.** `RemoveSupporting`, `MoveSupporting`; a Core method that saves a project's
  settings and keeps the stored `SupportingSources` (F1). Rule `StringTable.SupportingList` (table "List").
  **Verification:** every row passes, the F1 row included; the removed file's folder is gone; overview regenerated.

  Done: rule `StringTable.SupportingList` green; the F1 merge is `FileProjectStore.SaveSettings`. 663 tests, overview regenerated.

## Fallback chain

- [x] **6. Pairing.** `StringTables/SupportingTexts.cs` (§3.3, D4). Rule `StringTable.SupportingPairing` (table
  "Pairing").
  **Verification:** all six rows pass; overview regenerated.

  Done: rule `StringTable.SupportingPairing` green (6 rows); 669 tests, overview regenerated.
- [x] **7. Step 2.** `LineWarnings.TranslatedVia`; `StringTableSource.Load` records the list and builds the pairing
  lazily (F2); `ChunkJob.Reader`, `RunPlan.Reader`, `JobService` passes the profile; `GiveUpAsync` with step 2 and step
  4 (§3.4). Test fixture (`Steps/RunContext.cs`, `Steps/StringTableSteps.cs`): supporting sources and the profile.
  Rules `StringTable.SupportingTranslation` (table "Step 2") and `StringTable.Fallback` (new wording).
  **Verification:** all eight rows pass; the existing `StringTable.Fallback` scenarios pass unchanged; the rows with a
  deleted supporting file fail the run with the file name only when a string is given up; overview regenerated.

  Done: rules `StringTable.SupportingTranslation` (8 scenarios) green and `StringTable.Fallback` reworded, its scenarios untouched. New steps: `the model is lost when asked for`, `the supporting file is deleted`, `the model was never asked for`; `cannot translate` now adds up over several steps. Each supporting source that fails is noted in the run log (Q3). 677 tests.
- [x] **8. Step 3.** `LineWarnings.SupportingKept`; keep the best-read supporting text, with
  `, format tokens differ` where it applies (F7). Rule `StringTable.SupportingKept` (table "Steps 3 and 4").
  **Verification:** all seven rows pass; overview regenerated.

  Done: rule `StringTable.SupportingKept` green (7 scenarios, one per table row); 684 tests.
- [x] **9. No drift.** Rule `StringTable.SupportingNoDrift` (table "No drift"); no production change expected.
  **Verification:** the three rows pass (green at once is expected: neither the list nor the profile is in
  `RunFingerprint`); overview regenerated.

  Done: rule `StringTable.SupportingNoDrift` green (3 scenarios) without a production change, as expected; 687 tests.

## Stored chunks

- [x] **10. Given-up lines.** `LineWarnings.IsGivenUp`, `SuspectLines.GivenUp`, `FindSuspects` (§3.5, F3, F6); the
  doc comments in `ILineRepairer.cs`. Rule `StringTable.StoredCheck` (changed wording, table "Stored check").
  **Verification:** all six rows pass; the existing `StringTable.StoredCheck` and `StringTable.Accepted` scenarios pass
  unchanged; overview regenerated.

  Done: rule `StringTable.StoredCheck` reworded, 4 new scenarios green (the "no supporting source, unchanged" and accepted rows are covered too); the older scenarios and `StringTable.Accepted` untouched. 691 tests.
- [x] **11. Repair.** `RepairAsync`: a given-up line runs steps 2–4 only, keeping the old `<primary failure>`; other
  suspects go to `GiveUpAsync` when they still fail; `Failed` counts steps 3 and 4 (F10). Rule `StringTable.Repair`
  (changed wording, table "Repair").
  **Verification:** all seven rows pass; the existing Repair scenarios pass unchanged; overview regenerated.

  Done: rule `StringTable.Repair` reworded, 4 new scenarios green; "line 2 kept, no supporting source" stays covered by the older "A line marked translation failed is not asked". New steps: `the last note is`, `the repair counts n lines as not translated`, `the model was asked for X n times`. 695 tests.

## App

- [x] **12. Your languages.** `Components/Shared/LanguageOptions.razor`; `Setup.razor` "Your languages" part (§3.6);
  every language selector renders `LanguageOptions` (Setup test language, Source tab From / To, the profile's own).
  **Verification:** build green; in the running app the profile saves, survives a restart, a refused profile shows its
  message, and every selector starts with the profile's languages.

  Done: build green; checked in the running app with a throwaway data folder: the profile saves and survives a reload, "English is listed twice." is shown, and the selectors start with the profile's languages.
- [x] **13. Supporting sources on the Source tab.** `ProjectService`: add / remove / move, refused while a job of the
  project runs; `Save` uses the method of task 5. `SourceTab.razor`: the "Supporting sources" part, string tables only,
  with `LanguageOptions`.
  **Verification:** build green; in the running app add, Up, Down, Remove are saved at once, a Save of the settings
  form keeps the list, a book project has no such part.

  Done: checked in the running app: add, Up, Remove are saved at once and a Save of the settings form keeps the list. The file was handed to the input by script. A book project was not opened; the part is behind `IsStringTable`.
- [x] **14. Review tab.** `ReviewTab.razor`: `given up` lines, the Repair button counts them, the summary adds
  "n given up" (F10).
  **Verification:** build green; in the running app the counts match the list.

  Done: checked in the running app (fake model, a hand-written given-up warning): the list, the button count and "1 given up" match, and Repair translated the line via English. The Repair outcome message now says "n still not translated" (a kept supporting text is not a source text).

## Close

- [x] **15. Docs.** `README.md` (Setup languages, supporting sources in the string table section);
  `.doc/plans-issues.md` ("Favorite languages" to Done; two new ideas: supporting sources for books, a supporting
  source in the target language).
  **Verification:** the entries are there; full suite green, `Meta` scenarios included.

  Done: README (Setup languages, a new `Supporting sources` section, the limitation line) and the backlog updated; 695 tests green, `Meta` scenarios included.
- [x] **16. Manual check (the user).** `dotnet build BookTranslator.slnx`, then on the German RDR2 project: set the
  profile, add `English Translation.xml`, check the Review tab lists the given-up lines (42 at the time of the spec),
  run Repair with the engine, look at a few `translated via` lines.
  **Verification:** the user confirms.
  Done: the user confirmed on 2026-12-11 that the manual tests passed.

## Review follow-ups (`review.md`)

Do these in order, before task 16 (it keeps its number; the manual check runs after them). R6 needs nothing.

- [x] **17. Commit the Phase 3 work (R2).** All of tasks 1–15 with `.version/pr-21` and `review.md`; the full message
  and the file list are shown first and the user approves. No push unless the user asks.
  **Verification:** `git status` shows a clean working tree; `git log -1` shows the approved message.
- [x] **18. A book project accepts no supporting source (R1).** One scenario under `StringTable.SupportingUpload` in
  `Features/StringTable.feature`, with the existing steps (`Given a book project` is unused today). Expected refusal:
  `Only a string table can have supporting sources.`
  **Verification:** the new scenario passes, and fails when the string table check in `AddSupportingAsync` is removed
  (try once, then restore); `.doc/rules-overview.md` regenerated; `Meta` scenarios green.
- [x] **19. Repair outcome wording (R3).** `Services/JobService.cs`: `n lines asked again` → `n lines handled again`
  (a given-up line without a usable supporting text is handled with no request). No rule change.
  **Verification:** build green, 0 warnings; the message has the new wording (App code, no automated test).
- [x] **20. Canonical supporting language (R4).** `ProjectStore.AddSupportingAsync` refuses a language that is not in
  `LanguageCodes` (a null one included, no `NullReferenceException`) before anything is written, and stores the
  canonical name (`english` → `English`), the message as in the profile: `<name> is not a language the app offers.`
  Rule `StringTable.SupportingUpload`: two scenarios (unknown language refused with nothing stored; lower case stored
  canonically). The rule text stays as approved.
  **Verification:** both scenarios pass, the existing ones unchanged; overview regenerated.
- [x] **21. Language selector locked during a job (R5).** `SourceTab.razor`: the "Supporting sources" language
  selector gets `disabled="@SupportingLocked"`, like the file input.
  **Verification:** build green; checked by hand with task 16.
