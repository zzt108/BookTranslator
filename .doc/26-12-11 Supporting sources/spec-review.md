# Spec review — User languages and supporting sources

Reviewed: `001 Supporting sources.md`, `spec.md` (2026-12-11), against `main` at `77646d7`.
Code read: `StringTableSource.cs`, `LineWarnings.cs`, `SuspectLines.cs`, `TokenCheck.cs`, `ILineRepairer.cs`,
`TranslationSource.cs`, `TranslationRun.cs`, `RunFingerprint.cs`, `ProjectStore.cs`, `TranslationProject.cs`,
`ProjectPaths.cs`, `ProjectMetadata.cs`, `LanguageCodes.cs`, `AppSettings.cs`, `Json.cs`, `JobService.cs`,
`ProjectService.cs`, `SourceTab.razor`, `ReviewTab.razor`, `StringTableSteps.cs`.

## Summary & verdict

**Needs changes.** The design (D1–D12) holds together and matches the issue file; the fallback chain fits the one
place where `BatchTranslator` gives up today. Three findings would cause real bugs if implemented as written:

- **F1 (High)** a Source tab Save overwrites the supporting source list with a stale copy;
- **F2 (Medium)** `StringTableSource.Load` is called in about ten places, so eager pairing reads every supporting file
  on each of them, and a missing supporting file breaks output writing and the Review tab, not only translation;
- **F3 (Medium)** the spec does not say how a `given up` line gets past `KeptBefore`, the flag that today keeps a failed
  line out of Repair; with the spec's intent it is re-asked on every Repair, which needs to be stated.

Two more make the spec's own examples or settings handling wrong (F4 test fake, F5 settings file). The rest are Low.

| # | Severity | Area | Finding |
|---|---|---|---|
| F1 | High | Concurrency / App | Source tab Save loses the supporting source list |
| F2 | Medium | Performance / errors | Eager pairing in `Load` runs on every load, and fails unrelated actions |
| F3 | Medium | Repair | `KeptBefore` / `Open` of a `given up` line is unspecified; re-ask on every Repair |
| F4 | Medium | Testability | "cannot translate `Beta`" also fails `Beta-en`, `Beta-fr` (substring match) |
| F5 | Medium | Edge case | An invalid profile resets the whole `settings.json`, not only the profile |
| F6 | Low | Edge case | Removing the last supporting source hides lines that keep a supporting text |
| F7 | Low | Consistency | Step 3 does not mention format token differences; step 2 does |
| F8 | Low | Edge case | Primary `SourceSha256` may be null (old projects) |
| F9 | Low | Edge case | Upload file name sanitizing and temporary file location not stated |
| F10 | Low | Consistency | `ChunkRepair.Failed` / "translation failed" count not defined for steps 2–3 |
| F11 | Low | Completeness | §2 misses `ProjectService.Save`, `ILineRepairer.cs`, the Review summary |
| F12 | Nit | Diagram | Step 2 box omits the suspect check |

## Spec compliance checklist

| Check | Result |
|---|---|
| Every caller of a changed signature in §2 | **No** — `ProjectService.Save` (F1), `SuspectLine` / `ILineRepairer.cs` (F3) |
| Sections agree with each other and with D1–D12 | Yes, apart from F7 |
| Diagrams match §3 | Yes, apart from F12 |
| Null, empty, whitespace, culture | Mostly; F5, F8 |
| Concurrency | **No** — F1 |
| Error paths, data already on disk | Partly — F2, F5, F6 |
| Every rule has concrete examples | Yes |
| Examples runnable with the existing steps | **No** — F4 |
| Every open question has a decision | Yes (Q1–Q4) |
| Scope: nothing beyond the request | Yes (D11 was merged in by the user) |

## Findings

### F1 (High) — Source tab Save overwrites the supporting source list

`SourceTab.SaveAsync` builds `Project with { Title, From, To, ChunkWords, … }` from the `Project` parameter the page
loaded, and `ProjectService.Save` writes that record whole (`store.Save(project)`). §3.6 saves supporting source changes
"at once" through `ProjectService`. Sequence: open the Source tab → add an English supporting source (saved) → change
the chunk size → Save. The page's `Project` still has `SupportingSources = []`, so `project.json` loses the entry while
`source/supporting/<hash>/` stays on disk as an orphan.

The metadata path already guards against this (`ProjectMetadata.Save` reloads the stored project first). Recommended:
`ProjectService.Save` keeps the stored `SupportingSources` (the settings form never edits them), and the store's three
supporting operations always load, change and save the stored project.

```diff
 ### 3.6 App
+- `ProjectService.Save` (the Source tab settings form) keeps the stored project's `SupportingSources`: the form never
+  edits them, and its `Project` copy may be older than a supporting source change made on the same tab. The
+  supporting source operations load, change and save the stored project.
```

Add to §2: `src/BookTranslator.App/Services/ProjectService.cs` — **modify**: also `Save` keeps the stored list. Add an
example to `StringTable.SupportingList`: "add English, then save the settings form → English is still listed".

### F2 (Medium) — Eager pairing runs on every `Load`

§3.3: "`StringTableSource.Load` builds it once, after reading the documents; a supporting file that no longer reads …
fails the load". `TranslationSources.Load` is called from `TranslationRun.NeedsModel`, `ExecuteAsync`,
`RetranslateAsync`, `LoadRepairable`, `LayoutHashOf` (every drift check, `RestoreSettings`), `ProjectMetadata.Save`
(title or author change with an output), `ProjectService.AnalyzeAsync`, `ReviewAsync`, `SuspectsAsync`, `SaveLineAsync`,
`SaveTranslation`, the trial preview and output writing. With eager pairing:

- every one of them reads each supporting file (about 20 MB of RDR2 text each), most for nothing: only a given-up line
  needs a supporting text;
- a deleted or edited supporting file breaks writing the output, saving the title, the drift check and the Review tab,
  although none of them uses it.

Recommended: `Load` records the list only; the pairing is built lazily (`Lazy<SupportingTexts>`) the first time
`GiveUpAsync` needs it. A run whose given-up line needs a supporting file that no longer reads fails then, with the file
name (the run can be resumed after a fix). `FindSuspects` needs only "has at least one supporting source", not the
texts.

```diff
-`StringTableSource.Load` builds it once, after reading the documents; a supporting file that no longer reads (deleted
-or changed outside the app) fails the load with its file name in the message.
+`StringTableSource.Load` records the supporting sources but does not read them. The pairing is built once, the first
+time a string is given up (`GiveUpAsync`), so loading for the output, the drift check, the Review tab or a run in which
+nothing fails reads no supporting file. A supporting file that no longer reads (deleted or changed outside the app)
+fails that run, trial or Repair with its file name in the message; nothing else is affected.
```

§4 "Memory" and "Supporting file deleted or edited" then change accordingly (loading time grows only for a run that
gives up a string).

### F3 (Medium) — `KeptBefore` and re-asking of `given up` lines

Today `SuspectLine.Open => !KeptBefore && !Accepted`, and `KeptBefore` is true for an `unchanged` line whose warning is
`source text kept (`. That flag is what keeps a line that already failed out of Repair, and the Review tab counts it as
"translation failed". §3.5 says a `given up` line "is open unless accepted" and "listed once, even when it is also
`unchanged` (kept before)", but not what `KeptBefore` is for it. Implemented literally, an `unchanged` line with
`source text kept (unchanged)` gets `KeptBefore = true` and is never repaired.

Second consequence, by design (D8: "a later Repair with another supporting source tries again"): a line that ends in
step 3 or 4 again stays open. So every Repair click re-asks all given-up lines (RDR2: ~100–150 lines × up to 3 attempts
× each supporting source), `NeedsRepair` stays true (the engine is started every time), and the "open" count on the
Review tab never reaches 0 until the user accepts the lines.

Like explaining it to a child: today a line that failed gets a "tried, did not work" sticker and nobody asks it again.
The spec wants the sticker to come off whenever there is a supporting source, so the line can try the new helper. The
price: it also tries again when nothing new arrived.

Options:

- **A (recommended)** keep D8 and say it: with a supporting source, a `given up` line has `KeptBefore = false` and is
  open until accepted; every Repair asks it again; Accept is how the user stops that. Small numbers (the 42 lines of
  the German run), no new state.
- **B** open only when something changed since it was given up (a new supporting source or another profile): needs the
  state of that moment stored per line (for example in the warning), which changes the D9 wording. More code for a
  rare case.

```diff
-- `FindSuspects`: when the project has at least one supporting source, a line whose warning entry is given up is
-  listed with the reason `SuspectLines.GivenUp` (`given up`); it is open unless accepted. Such a line is listed once,
-  even when it is also `unchanged` (kept before). Without supporting sources nothing changes.
+- `FindSuspects`: when the project has at least one supporting source, a line whose warning entry is given up is
+  listed with the reason `SuspectLines.GivenUp` (`given up`) and `KeptBefore = false`, so it is open unless accepted.
+  Such a line is listed once, even when it is also `unchanged`; the `unchanged` + kept before ("translation failed")
+  case applies only without supporting sources. Every Repair asks the open `given up` lines again, also when nothing
+  changed since; accepting a line stops that. Without supporting sources nothing changes.
```

The changed rule wording of `StringTable.StoredCheck` already covers this ("listed as given up"); if A is chosen, an
example row "a given-up line that fails again in Repair → still listed, open" makes it visible. Rule wording is yours;
a possible addition to `StringTable.Repair`: "*A given-up line stays open until it is accepted.*"

### F4 (Medium) — The fake model's "cannot translate" matches substrings

`StringTableSteps`: `Given the model cannot translate {}` answers `no idea` when the last message **contains** the text.
In table "Step 2", "cannot translate `Beta`" therefore also fails `Beta-en` and `Beta-fr`; rows 2 and 3 cannot pass as
written (and row 4 cannot tell apart which text failed). Recommended: example texts that are not substrings of each
other, for example primary `Alpha`, `Bravo`; English `Alpha-en` → `Delta`, `Echo`; French `Foxtrot`, `Golf`. Not a new
step phrase, only other data. Same check for tables "Steps 3 and 4" and "Repair".

### F5 (Medium) — An invalid profile resets the whole `settings.json`

§4: "an invalid profile in the file (hand-edited) reads as empty and is logged, like an unreadable settings file today".
Today `Json.Read<AppSettings>` returns null on any `JsonException`, and `SettingsStore` then copies the file to
`.invalid` and writes **all** defaults (ports, projects root, engine builds). A hand-edited `"level": "B3"` is a
`JsonException` (`JsonStringEnumConverter`), so the whole settings would be reset, not only the profile. A valid JSON
profile that fails `Validate` (duplicate language) would read without error and is not caught at all. `SettingsStore`
also has no logger.

Recommended: state the mechanism. Either (a) accept the whole-file behaviour for a broken enum and say so, and run
`Validate` after reading (an invalid but well-formed profile → `Empty`); or (b) read `languages` tolerantly (a converter
that gives `Empty` for anything it cannot read) and keep the rest of the settings. Recommendation: (b) — a typo in one
language row should not move the projects folder back to the default. "Logged" can go: the Setup page shows the empty
profile.

### F6 (Low) — Removing the last supporting source hides supporting texts in the output

Without supporting sources `FindSuspects` "changes nothing", so a line stored as `English text kept from "…"` is no
longer listed anywhere but the chunk warning, while its English text stays in the output. Recommended: a
`<Language> text kept from "` line is always listed as `given up` (it can only exist because there was a source); only
the `source text kept (` lines need a supporting source to be listed. Repair then runs steps 2–4, which without sources
means step 4: the primary text comes back. An example row in "Stored check".

### F7 (Low) — Format tokens in step 3

Pairing allows format token differences (`~z~Hallo ~s~Welt` → `~z~Hello world`), and step 2 adds `, format tokens
differ`, but step 3 keeps such a text without saying so. Recommended: step 3 adds the same `, format tokens differ`
inside the parentheses, so a kept text with a missing colour code is as visible as a translated one.

### F8 (Low) — Primary hash may be null

`TranslationProject.SourceSha256` is null for projects made before it was recorded. `AddSupportingAsync` step 3
compares against it. Recommended: compute and record it first, as `FindBySource` already does (`WithRecordedHash`).

### F9 (Low) — Upload name and temporary file

The spec does not say that the browser's file name goes through the same `SanitizeFileName` as the primary (no folder
part, no invalid characters, `.xml` only, 100-character stem). It matters for the warning text too: Windows file names
cannot hold `"`, so the quoted `"<File>"` in D9 cannot be broken by a quote. "A temporary file in the project folder"
can be left behind by a crash; the existing `.incoming` folder is cleared at start (`ClearReceived`). Recommended: name
both in §3.2 (sanitize; temporary file under `.incoming`).

### F10 (Low) — What "failed" means after the chain

`ChunkRepair.Failed` and `RepairResult.Failed` count "those that kept their source text", and the Repair outcome message
uses it. With the chain: step 2 success = not failed; step 4 = failed; step 3 is undecided. Recommended: step 3 counts
as failed (the line is still not translated). The Review summary's "translation failed" count (`KeptBefore`) is 0 for
given-up lines under F3 A; the summary could add "n given up".

### F11 (Low) — §2 completeness

Missing from §2:

- `src/BookTranslator.App/Services/ProjectService.cs` — `Save` keeps the stored list (F1) (the file is listed, the
  change is not);
- `src/BookTranslator.Core/Translation/ILineRepairer.cs` — the `KeptBefore` / `Open` doc comment (F3);
- `ReviewTab.razor` — the `Summary` text and the "translation failed" column for `given up` (F3, F10);
- `tests/BookTranslator.Specs/Features/StringTable.feature` — the `StringTable.Accepted` scenarios only if F3 A adds an
  example there.

### F12 (Nit) — Diagram

The step 2 decision in the first PlantUML diagram reads "good answer, primary's structural tokens?"; §3.4 also requires
"not suspect against the supporting text". Suggested label: `good answer? (primary's structural tokens, not suspect)`.

## Checked and fine

- D4 pairing keyed by the distinct primary text fits `StringBatcher` (distinct texts with a letter, first-occurrence
  order) and the output writer (`Translations` maps primary text → stored line); no change to the batch plan or
  `LayoutHash`.
- `GiveUpAsync` sits exactly where `AskAloneAsync`'s `(null, failure)` is turned into `text.Trim()` +
  `SourceKept(failure)`, in both `TranslateAsync` and `RepairAsync`.
- Not in `RunFingerprint` (D8): consistent; supporting changes are refused while a job runs, and every job builds its
  `RunPlan` from a fresh `project.json`.
- `LineWarnings.Parse` splits only before `; line <digits>: `; refusing names with `; line ` is enough (slightly
  broader than needed, harmless).
- `LanguageCodes` is case-insensitive, so `Validate` and `Reads` can use it directly. Suggestion only: `Validate` stores
  the canonical name (`english` → `English`), so the Setup page shows what the selectors list.
- The RDR2 prompt notes name no source language, so the same prompt works with `From` = the supporting language.
  (Side effect, no change proposed: English has no formal/informal address, so a line translated via English loses that
  cue of the German text.)
- A supporting text identical to the primary text (names, or English text left in the German file) is still asked in
  step 2. That is useful: with the right `From`, an `unchanged` line may now translate. No change proposed.

## Proposed next step

Accepted findings go into `spec.md` (Phase 1, you approve the wording), then Phase 2. Decisions needed from you:
F3 (A or B) and F5 ((a) or (b)). The others are wording or completeness and can be applied as proposed.
