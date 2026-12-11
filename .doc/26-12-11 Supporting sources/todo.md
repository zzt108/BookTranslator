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

- [ ] **1. Profile model.** `Core/Languages/UserLanguages.cs`: `CefrLevel`, `KnownLanguage`, `UserLanguages` (`Empty`,
  `Reads`, `Rank`, `Validate` with canonical names), §3.1. New `Features/Languages.feature` and `Steps/LanguageSteps.cs`:
  rules `Languages.Reads` (table "Reads") and `Languages.Profile` (table "Profile", the rows without `settings.json`).
  **Verification:** every row passes; the three refusals carry the exact messages of §5; overview regenerated.
- [ ] **2. Tolerant reading and storing.** `UserLanguagesJsonConverter` (§3.1, F5); `AppSettings.Languages` with the
  converter; `SettingsStore.SetLanguages` (validate, write). `Languages.Profile`: the three `settings.json` rows, read
  through `Json.Read` with a test record that carries the same converter and a projects root.
  **Verification:** the `"B3"` and the double-English rows give an empty profile and keep the projects root; a file
  without `languages` reads as empty; the converter also writes (round-trip row or check); overview regenerated.
- [ ] **3. Selector order and level texts.** `Core/Languages/LanguageOrder.cs`; `CefrLevels.Describe`. Rules
  `Languages.SelectorOrder` and `Languages.LevelText`.
  **Verification:** the three order rows and the six level texts (en dash included) pass; overview regenerated.

## Supporting sources of a project

- [ ] **4. Upload.** `Projects/SupportingSource.cs`, `TranslationProject.SupportingSources`,
  `ProjectPaths.Supporting`, `IProjectStore.AddSupportingAsync` (§3.2, steps 1–5; F8, F9, the `; line ` refusal).
  Rule `StringTable.SupportingUpload` (table "Upload").
  **Verification:** every row passes; each refusal leaves the list unchanged, no file under `source/supporting/` and
  nothing under `.incoming`; an old `project.json` without `supportingSources` reads as an empty list; overview
  regenerated.
- [ ] **5. Remove, move, keep on save.** `RemoveSupporting`, `MoveSupporting`; a Core method that saves a project's
  settings and keeps the stored `SupportingSources` (F1). Rule `StringTable.SupportingList` (table "List").
  **Verification:** every row passes, the F1 row included; the removed file's folder is gone; overview regenerated.

## Fallback chain

- [ ] **6. Pairing.** `StringTables/SupportingTexts.cs` (§3.3, D4). Rule `StringTable.SupportingPairing` (table
  "Pairing").
  **Verification:** all six rows pass; overview regenerated.
- [ ] **7. Step 2.** `LineWarnings.TranslatedVia`; `StringTableSource.Load` records the list and builds the pairing
  lazily (F2); `ChunkJob.Reader`, `RunPlan.Reader`, `JobService` passes the profile; `GiveUpAsync` with step 2 and step
  4 (§3.4). Test fixture (`Steps/RunContext.cs`, `Steps/StringTableSteps.cs`): supporting sources and the profile.
  Rules `StringTable.SupportingTranslation` (table "Step 2") and `StringTable.Fallback` (new wording).
  **Verification:** all eight rows pass; the existing `StringTable.Fallback` scenarios pass unchanged; the rows with a
  deleted supporting file fail the run with the file name only when a string is given up; overview regenerated.
- [ ] **8. Step 3.** `LineWarnings.SupportingKept`; keep the best-read supporting text, with
  `, format tokens differ` where it applies (F7). Rule `StringTable.SupportingKept` (table "Steps 3 and 4").
  **Verification:** all seven rows pass; overview regenerated.
- [ ] **9. No drift.** Rule `StringTable.SupportingNoDrift` (table "No drift"); no production change expected.
  **Verification:** the three rows pass (green at once is expected: neither the list nor the profile is in
  `RunFingerprint`); overview regenerated.

## Stored chunks

- [ ] **10. Given-up lines.** `LineWarnings.IsGivenUp`, `SuspectLines.GivenUp`, `FindSuspects` (§3.5, F3, F6); the
  doc comments in `ILineRepairer.cs`. Rule `StringTable.StoredCheck` (changed wording, table "Stored check").
  **Verification:** all six rows pass; the existing `StringTable.StoredCheck` and `StringTable.Accepted` scenarios pass
  unchanged; overview regenerated.
- [ ] **11. Repair.** `RepairAsync`: a given-up line runs steps 2–4 only, keeping the old `<primary failure>`; other
  suspects go to `GiveUpAsync` when they still fail; `Failed` counts steps 3 and 4 (F10). Rule `StringTable.Repair`
  (changed wording, table "Repair").
  **Verification:** all seven rows pass; the existing Repair scenarios pass unchanged; overview regenerated.

## App

- [ ] **12. Your languages.** `Components/Shared/LanguageOptions.razor`; `Setup.razor` "Your languages" part (§3.6);
  every language selector renders `LanguageOptions` (Setup test language, Source tab From / To, the profile's own).
  **Verification:** build green; in the running app the profile saves, survives a restart, a refused profile shows its
  message, and every selector starts with the profile's languages.
- [ ] **13. Supporting sources on the Source tab.** `ProjectService`: add / remove / move, refused while a job of the
  project runs; `Save` uses the method of task 5. `SourceTab.razor`: the "Supporting sources" part, string tables only,
  with `LanguageOptions`.
  **Verification:** build green; in the running app add, Up, Down, Remove are saved at once, a Save of the settings
  form keeps the list, a book project has no such part.
- [ ] **14. Review tab.** `ReviewTab.razor`: `given up` lines, the Repair button counts them, the summary adds
  "n given up" (F10).
  **Verification:** build green; in the running app the counts match the list.

## Close

- [ ] **15. Docs.** `README.md` (Setup languages, supporting sources in the string table section);
  `.doc/plans-issues.md` ("Favorite languages" to Done; two new ideas: supporting sources for books, a supporting
  source in the target language).
  **Verification:** the entries are there; full suite green, `Meta` scenarios included.
- [ ] **16. Manual check (the user).** `dotnet build BookTranslator.slnx`, then on the German RDR2 project: set the
  profile, add `English Translation.xml`, check the Review tab lists the given-up lines (42 at the time of the spec),
  run Repair with the engine, look at a few `translated via` lines.
  **Verification:** the user confirms.
