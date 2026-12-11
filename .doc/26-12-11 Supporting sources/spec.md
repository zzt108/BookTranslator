# Spec — User languages and supporting sources

Request, measurements and decisions D1–D12: `001 Supporting sources.md`. Spec review findings F1–F12
(`spec-review.md`) are worked in; F3 = option A, F5 = option (b).

## 1. Context & Goal

A string table string that fails every attempt keeps its primary source text today (`source text kept`, rule
`StringTable.Fallback`). In the German RDR2 run that is 42 lines in 1,725 batches, roughly 100–150 for the whole
table. The same game ships the same ids in other languages (English), so the text exists, just in another file.

Goal, in two parts:

- **User languages (app-level, D3, D10, D11).** The user records a native language and other languages with a CEFR
  level (A1–C2). "Reads a language" means: native, or B2 or higher. The profile is edited on the Setup page, every
  level with a short description, and the profile's languages head every language selector.
- **Supporting sources (string tables only, D1, D7).** A string table project gets an ordered list of supporting
  source files of the same format, in any language. When a string cannot be translated from the primary source, a
  fallback chain runs (D2, D6):
  1. translate from the primary source (today);
  2. translate the supporting text of the same id, trying the supporting sources in list order;
  3. keep the supporting text of the language the user reads best (B2 or higher; equal levels: list order);
  4. keep the primary text (today).

The chain runs during the run, a trial, Translate again and Repair (D5); the chunk stores the result and a warning
(D9). Repair also runs steps 2–4 on lines that were given up before (D8).

Not changed: books (D1), the prompt text, the run fingerprint (D8), the chunk file format, the batch plan (no drift
for a started run), the output writer.

Out of scope (backlog): supporting sources for books; a supporting source in the target language ("take over an
existing translation"); a configurable B2 threshold; a fallback per id (D4).

## 2. Affected Files

Core:
- `src/BookTranslator.Core/Languages/UserLanguages.cs` — **new**: `CefrLevel`, `KnownLanguage`, `UserLanguages`
  (reads, rank, validation), `CefrLevels.Describe`, `UserLanguagesJsonConverter` (tolerant read, F5).
- `src/BookTranslator.Core/Languages/LanguageOrder.cs` — **new**: the selector order (D11).
- `src/BookTranslator.Core/Projects/TranslationProject.cs` — **modify**: `SupportingSources` list.
- `src/BookTranslator.Core/Projects/SupportingSource.cs` — **new**: the record (file, language, SHA-256).
- `src/BookTranslator.Core/Projects/ProjectPaths.cs` — **modify**: `Supporting(SupportingSource)` path.
- `src/BookTranslator.Core/Projects/ProjectStore.cs` — **modify**: `AddSupportingAsync`, `RemoveSupporting`,
  `MoveSupporting` (and the interface `IProjectStore`); they reuse `SanitizeFileName`, the `.incoming` folder and
  `WithRecordedHash` (F8, F9).
- `src/BookTranslator.Core/StringTables/SupportingTexts.cs` — **new**: pairs every primary text with the text of
  each supporting source (D4, token edge case).
- `src/BookTranslator.Core/StringTables/StringTableSource.cs` — **modify**: `Load` records the supporting sources
  (the pairing is built lazily, F2); `BatchTranslator` runs steps 2–4 where it keeps the source text today;
  `FindSuspects` lists given-up lines; `RepairAsync` runs steps 2–4 for them.
- `src/BookTranslator.Core/StringTables/LineWarnings.cs` — **modify**: `TranslatedVia`, `SupportingKept`,
  `IsGivenUp`.
- `src/BookTranslator.Core/StringTables/SuspectLines.cs` — **modify**: the reason `GivenUp`.
- `src/BookTranslator.Core/Translation/ILineRepairer.cs` — **modify**: the doc comments of `SuspectLine.KeptBefore` /
  `Open` and `ChunkRepair.Failed` (F3, F10).
- `src/BookTranslator.Core/Translation/TranslationSource.cs` — **modify**: `ChunkJob` gets `Reader`
  (`UserLanguages`, default empty).
- `src/BookTranslator.Core/Translation/TranslationRun.cs` — **modify**: `RunPlan` gets `Reader`; `Job(...)` passes
  it on.

App:
- `src/BookTranslator.App/Hosting/AppSettings.cs` — **modify**: `Languages` (`UserLanguages`, read with
  `UserLanguagesJsonConverter`), `SettingsStore` `SetLanguages`.
- `src/BookTranslator.App/Services/JobService.cs` — **modify**: builds `RunPlan` with the user's languages.
- `src/BookTranslator.App/Services/ProjectService.cs` — **modify**: add, remove, move a supporting source; `Save`
  keeps the stored `SupportingSources` (F1).
- `src/BookTranslator.App/Components/Pages/Setup.razor` — **modify**: "Your languages" part (D10); the test language
  selector uses the order (D11).
- `src/BookTranslator.App/Components/ProjectTabs/SourceTab.razor` — **modify**: "Supporting sources" part (string
  table only); From / To selectors use the order (D11).
- `src/BookTranslator.App/Components/Shared/LanguageOptions.razor` — **new**: the ordered `<option>` list used by
  every language selector.
- `src/BookTranslator.App/Components/ProjectTabs/ReviewTab.razor` — **modify**: the list shows `given up` lines;
  the Repair button counts them; the summary adds "n given up" (F10).

Tests:
- `tests/BookTranslator.Specs/Features/Languages.feature` — **new**: `Languages.*` (§5).
- `tests/BookTranslator.Specs/Features/StringTable.feature` — **modify**: the `StringTable.Supporting*` rules, the
  changed wording of `StringTable.Fallback`, `StringTable.StoredCheck`, `StringTable.Repair`. The existing
  `StringTable.Accepted` scenarios stay as they are (accepting a given-up line is the same lookup).
- `tests/BookTranslator.Specs/Steps/LanguageSteps.cs` — **new**.
- `tests/BookTranslator.Specs/Steps/StringTableSteps.cs`, `tests/BookTranslator.Specs/Steps/RunContext.cs` —
  **modify**: supporting sources and the user's languages in the project fixture.
- `.doc/rules-overview.md` — regenerated.

Docs:
- `README.md` — the Setup languages part and supporting sources in the string table section.
- `.doc/plans-issues.md` — "Favorite languages" moves to Done (D11); new ideas: supporting sources for books, a
  supporting source in the target language.

## 3. Architecture & Data Flow

### 3.1 User languages (Core, pure)

```csharp
public enum CefrLevel { A1, A2, B1, B2, C1, C2 }
public sealed record KnownLanguage(string Language, CefrLevel Level);
public sealed record UserLanguages(string? Native, IReadOnlyList<KnownLanguage> Others)
{
    public static UserLanguages Empty { get; }
    public bool Reads(string language);      // native, or Others at B2 or higher
    public int? Rank(string language);       // null: not read; lower = reads better (native 0)
    public static UserLanguages Validate(string? native, IReadOnlyList<KnownLanguage> others); // throws
}
```

- Language names are the English names of `LanguageCodes.Names`, compared like `TranslationProject.SameLanguage`
  (case and edge whitespace ignored).
- `Validate` refuses (`InvalidOperationException`, message names the language): a name not in `LanguageCodes`, the
  native language again among the others, a language twice among the others. A blank native is none. An accepted
  name is stored in its canonical form (`english` → `English`), so the Setup page shows what the selectors list.
- `Rank`: native = 0, then C2 = 1 … B2 = 3; A1–B1 and absent = null.
- `CefrLevels.Describe(level)` gives the short description shown in the level selector (wording: §5,
  `Languages.LevelText`).
- `LanguageOrder.For(UserLanguages, IReadOnlyList<string> names)`: native first, then the others by level (highest
  first; equal levels alphabetically), then the rest alphabetically. Languages of every level count here (an A1
  language is still one of the user's languages); only `Reads` has the B2 threshold.

Stored in `settings.json` as `languages` (`AppSettings.Languages`); a file without it reads as `UserLanguages.Empty`.
`SettingsStore.SetLanguages` validates and writes.

Reading is tolerant (F5, option (b)): today any `JsonException` makes `Json.Read<AppSettings>` return null, and
`SettingsStore` then resets **every** setting (ports, projects root, engine builds) and keeps the file as `.invalid`.
A hand-edited profile must not do that. `UserLanguagesJsonConverter` (on `AppSettings.Languages`) reads the
`languages` value on its own: anything it cannot read (an unknown level such as `"B3"`, a wrong shape) or that
`Validate` refuses gives `UserLanguages.Empty`; the other settings are kept. The file is not rewritten on reading;
the next `SetLanguages` replaces the entry. The Setup page shows the empty profile, so no log line is needed. The profile is app-level, so it is not part of a project or of
`RunFingerprint` (D8).

### 3.2 Supporting sources of a project

```csharp
public sealed record SupportingSource(string File, string Language, string Sha256);
// TranslationProject
public IReadOnlyList<SupportingSource> SupportingSources { get; init; } = [];
```

- Stored file: `source/supporting/<first 12 hex of Sha256>/<File>` (`ProjectPaths.Supporting`). Content-unique by
  D7, so two files with the same name never collide, and the folder name never depends on the list order.
- `ProjectStore.AddSupportingAsync(slug, fileName, language, stream, ct)`:
  1. refused for a project whose primary is not a string table ("Only a string table can have supporting sources.");
     the file name goes through `SanitizeFileName` like the primary's (no folder part, no invalid characters, `.xml`
     only, stem at most 100 characters); a sanitized name containing `; line ` is refused (§4). Windows file names
     cannot hold `"`, so the quoted `"<File>"` of the warnings cannot be broken by a quote (F9);
  2. the stream goes to a temporary file under the projects root's `.incoming` folder (cleared at start, like a
     received book), hashed while written (F9);
  3. refused when the hash equals the primary's `SourceSha256` or any supporting source's ("This file is already the
     primary / a supporting source."). A project made before the hash was recorded gets it computed and saved first,
     as `FindBySource` does (`WithRecordedHash`, F8);
  4. refused when `StringTableFormats.Detect` gives another format than the primary's, or the file does not read
     (`InvalidStringTableException` message);
  5. moved into place; the entry is appended to the list; `project.json` saved. A failure after step 2 deletes the
     temporary file.
- `RemoveSupporting(slug, sha256)` deletes the stored folder and the entry. `MoveSupporting(slug, sha256, up)`
  swaps with the neighbour; at the edge it is a no-op.
- The language is chosen at upload; another language = remove and add again. Any language is allowed, the primary's
  included, and several sources may share one (D7).
- The App refuses the three changes while a job of the project runs (`Jobs.IsBusyWith`), like the other Source tab
  fields; a job uses the list it loaded at its start.
- The three changes load the stored project, change its list and save it. `ProjectService.Save` (the Source tab
  settings form) keeps the stored project's `SupportingSources`: the form never edits them, and its `Project` copy may
  be older than a supporting source change made on the same tab (F1).

### 3.3 Pairing (D4)

`SupportingTexts.Build(primary document, supporting documents in list order, TokenRules)` gives, for each distinct
primary text, one entry per supporting source: the supporting text of the **first id** that has this primary text in
the primary file's order, or null when

- that id is missing from the supporting file, or
- the supporting text's structural tokens differ from the primary text's (`TokenCheck.Check(...).Failure`), or
- the supporting text has no letter (`TokenCheck.HasLetter`).

`StringTableSource.Load` records the supporting sources but does not read them: it is called for the output, the drift
check, the Review tab, title saves and more, none of which needs a supporting text (F2). The pairing is built once, the
first time a string is given up (`GiveUpAsync`), so a run in which nothing fails reads no supporting file. A supporting
file that no longer reads (deleted or changed outside the app) fails that run, trial, Translate again or Repair with its
file name in the message; nothing else is affected. `FindSuspects` needs only "has at least one supporting source".

### 3.4 The fallback chain in `BatchTranslator` (D2, D5, D6)

Today `AskAloneAsync` returns `(null, failure)` and the caller stores `text.Trim()` with `SourceKept(failure)`. That
place becomes `GiveUpAsync(job, index, failure)`:

1. **Step 2.** For each supporting source in list order with a non-null text: ask that text alone, with
   `From` = the supporting source's language (same prompt, same glossary, same retry policy). The answer must keep
   the **primary** text's structural tokens and must not be suspect against the supporting text
   (`SuspectLines.Check`). The first good answer is stored with
   `line n: translated via <Language> "<File>" (<primary failure>)`; a format token difference adds
   `, format tokens differ` inside the parentheses. Note: `<chunk>: asking 1 string via <Language> "<File>"`.
2. **Step 3.** Among the sources with a non-null text, the one whose language has the best `job.Reader.Rank`
   (equal ranks: list order). Kept trimmed, with `line n: <Language> text kept from "<File>" (<primary failure>)`;
   when the kept text's format tokens differ from the primary text's, `, format tokens differ` is added inside the
   parentheses, as in step 2 (F7).
   The primary language does not compete here (Q1): a supporting source is added because the primary text is not
   good enough, so a readable supporting text wins even when the user reads the primary language better.
3. **Step 4.** As today: `text.Trim()` with `line n: source text kept (<primary failure>)`.

A project without supporting sources goes straight to step 4: exactly today's behaviour. A model that cannot be
reached during step 2 fails the run, as during step 1.

`RepairAsync` (suspect lines asked again) uses the same `GiveUpAsync` when a suspect line still fails.

Counting (F10): `ChunkRepair.Failed` / `RepairResult.Failed` count the lines that are still not translated, i.e. those
ending in step 3 or step 4; a line translated in step 2 is not failed.

### 3.5 Stored chunks: given-up lines and Repair (D8)

- `LineWarnings.IsGivenUp(text)`: true for `source text kept (` and `<Language> text kept from "` entries.
- `FindSuspects` lists a line with the reason `SuspectLines.GivenUp` (`given up`) and `KeptBefore = false`, so it is
  open unless accepted, when
  - its warning entry is `<Language> text kept from "` (always: such a line exists only because there was a
    supporting source, and it must stay visible after the last one is removed; its Repair then ends in step 4 and the
    primary text comes back, F6), or
  - its warning entry is `source text kept (` and the project has at least one supporting source.

  Such a line is listed once, even when it is also `unchanged`. The `unchanged` + kept before ("translation failed")
  case of today applies only to a `source text kept (` line of a project without supporting sources. Without
  supporting sources and without `text kept from` lines nothing changes.
- `RepairAsync`: a `given up` line runs steps 2–4 only (step 1 already failed); the other suspect lines as today, then
  `GiveUpAsync` if they fail again. For a `given up` line the `<primary failure>` of the new warning is the one in the
  parentheses of its old entry (`source text kept (<why>)` or `… text kept from "…" (<why>)`, without an added
  `, format tokens differ`). A line handled without any request (no supporting source left: straight to step 4) still
  counts in `ChunkRepair.Asked`, so its chunk is written. A line that ends in step 3 or 4 again keeps a given-up warning and stays open
  (F3, option A): every Repair asks it again, also when nothing changed since (no new supporting source, same
  profile). Accepting the line is how the user stops that. No state of "what was tried" is stored per line. Cost: the
  given-up lines × up to `RetryPolicy.Attempts` × supporting sources per Repair (the German RDR2 run: 42 lines today).
- Not in `RunFingerprint`: adding, removing or reordering a supporting source, or changing the user's languages,
  touches only given-up lines, never a translated one; a started run continues.

### 3.6 App

- `RunPlan(..., UserLanguages? Reader = null)`; `JobService` passes `SettingsStore.Current.Languages`. `ChunkJob`
  carries it to the translator.
- Setup page, "Your languages" before "App": native selector (with an empty "(none)" option); rows of
  language + level + Remove; "Add language"; Save validates (`UserLanguages.Validate`) and shows the refusal in the
  error box.
- Source tab, string table only, "Supporting sources": a file input and a language selector, "Add"; the list in order
  with language, file name, Up, Down, Remove. Shown below the settings; changes are saved at once (no Save button).
- Every language selector renders `LanguageOptions` (ordered by `LanguageOrder.For`).
- Review tab: the existing list and Repair button; `given up` is one more reason. The summary line adds the count:
  "… (n open, n translation failed, n given up, n accepted)"; a given-up line counts as open too, until accepted (F10).

## 4. Edge Cases & Risks

- **No supporting source / empty profile:** byte-for-byte today's behaviour (warnings, stored text, requests).
- **One primary text, several supporting texts (8,588 RDR2 texts):** the first id's text for all (D4); the other ids
  get the same line. Deterministic, because the primary file's order is fixed.
- **Id missing from the supporting file; structural tokens differ (216 RDR2 ids); supporting text without a letter:**
  that source gives nothing for this string; the next source or step 4.
- **Same content as the primary or another supporting source:** refused at upload (SHA-256). Same name, other content:
  both kept (hash folder).
- **Supporting source in the primary's language:** allowed (D7); step 2 then "translates" from the same language, and
  step 3 may keep a text the user reads. No special case.
- **Supporting file deleted or edited outside the app:** the run, trial, Translate again or Repair that first needs a
  supporting text fails with the file name; the user removes or re-adds it, then resumes. Not silently skipped: a run
  would otherwise give different results without notice. The output, the Review tab, the drift check and title saves
  do not read supporting files, so they are not affected (F2).
- **Last supporting source removed:** lines that kept a supporting text stay listed as `given up`; Repair gives them
  the primary text back (F6).
- **Concurrency:** list changes are refused while a job of the project runs; a running job keeps the list it loaded.
  The profile may change during a run; the run uses the profile it started with (`RunPlan` is built once). A Source
  tab Save with an older `Project` copy keeps the stored list (F1).
- **Glossary:** sent unchanged for step 2 even though its source side is the primary language (Q2).
- **Cost:** step 2 adds at most `RetryPolicy.Attempts` requests per supporting source per given-up string
  (~100–150 RDR2 strings × 3 × sources). No extra cost for good strings. Every Repair asks the open given-up lines
  again (F3, option A), also when nothing changed; Accept stops it.
- **Memory and time:** a supporting RDR2 document is about 20 MB of text; `SupportingTexts` keeps one string
  reference per distinct primary text and source. It is built only by a job that gives up a string (F2), once per
  job; other loads of the source read no supporting file.
- **Warning text with a `; `:** a file name may contain `; `. `LineWarnings.Parse` splits only before `; line n: `,
  so a name like `a; line 2: b.xml` would break parsing; refused at upload (file names containing `; line ` are
  refused, message says why).
- **Old `project.json`:** without `supportingSources` it reads as an empty list.
- **Old `settings.json`:** without `languages` it reads as `UserLanguages.Empty`. An unreadable or invalid
  `languages` value (hand-edited) reads as empty too, and the other settings are kept (F5, §3.1).
- **Old projects without `SourceSha256`:** the hash is computed and saved before the duplicate check (F8).

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (D12). `Languages.*` go to the new `tests/BookTranslator.Specs/Features/Languages.feature`,
`StringTable.*` to `tests/BookTranslator.Specs/Features/StringTable.feature`. The fake model answers `hu <text>`;
"cannot translate X" answers `no idea` for every request whose text **contains** X (the existing step), so no example
text is a substring of another (F4): primary `Alpha`, `Bravo`; English (`English Translation.xml`) `Charlie`, `Delta`;
French (`French Translation.xml`) `Echo`, `Foxtrot` — same ids in this order. Default user in the examples: native
Hungarian, English C1, French B1.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Languages.Reads` | New | Table "Reads" | — | `Languages.feature` |
| `Languages.Profile` | New | Table "Profile" | — | `Languages.feature` |
| `Languages.SelectorOrder` | New | Table "Selector order" | — | `Languages.feature` |
| `Languages.LevelText` | New | Table "Level text" | Q4 (decided) | `Languages.feature` |
| `StringTable.SupportingUpload` | New | Table "Upload" | — | `StringTable.feature` |
| `StringTable.SupportingList` | New | Table "List" | — | `StringTable.feature` |
| `StringTable.SupportingPairing` | New | Table "Pairing" | — | `StringTable.feature` |
| `StringTable.SupportingTranslation` | New | Table "Step 2" | Q2, Q3 (decided) | `StringTable.feature` |
| `StringTable.SupportingKept` | New | Table "Steps 3 and 4" | Q1, Q3 (decided) | `StringTable.feature` |
| `StringTable.SupportingNoDrift` | New | Table "No drift" | — | `StringTable.feature` |
| `StringTable.Fallback` | Changed wording | existing scenarios stay (no supporting source) | — | `StringTable.feature` |
| `StringTable.StoredCheck` | Changed wording | Table "Stored check" | — | `StringTable.feature` |
| `StringTable.Repair` | Changed wording | Table "Repair" | — | `StringTable.feature` |

Rule wording (proposed; the user owns it):

- `Languages.Reads` — "The user reads a language when it is their native language or one of their other languages
  at level B2 or higher."
- `Languages.Profile` — "A profile names every language at most once, the native one included, and only languages
  the app offers; any other profile is refused. Settings without a readable profile have an empty one; the other
  settings stay." (F5)
- `Languages.SelectorOrder` — "Every language selector lists the native language first, then the user's other
  languages from the highest level down, equal levels alphabetically, then all other languages alphabetically."
- `Languages.LevelText` — "Every level is offered with its short description."
- `StringTable.SupportingUpload` — "A string table project accepts a supporting source of its own format in any
  language, unless the content is the same as the primary's or another supporting source's; the file name does not
  count. A book project accepts none."
- `StringTable.SupportingList` — "Supporting sources keep the order the user gives them; a new one goes to the end, and
  a removed one's file is deleted."
- `StringTable.SupportingPairing` — "A primary text gets, from each supporting source, the text of its first id in the
  primary file's order; nothing when that id is missing, when the text has no letter, or when its structural tokens
  differ from the primary text's."
- `StringTable.SupportingTranslation` — "A string the primary source cannot give is translated from the supporting
  sources in their order; the first good translation is stored with a warning naming the source."
- `StringTable.SupportingKept` — "When no supporting source gives a translation, the supporting text in the language
  the user reads best is kept, on equal levels the first in the list; when the user reads none of them, the primary
  text is kept. Both get a warning."
- `StringTable.SupportingNoDrift` — "Adding, removing or reordering a supporting source, or changing the user's
  languages, does not stop a started run."
- `StringTable.Fallback` (changed) — "The strings a batch could not give are asked one by one, each at most three
  times in all; a string that still fails goes to the supporting sources, and without one keeps its source text, gets
  a warning, and the run goes on. Only a failure to reach the model stops the run."
- `StringTable.StoredCheck` (changed; addition in italics) — "… *A line that kept a supporting text is listed as given
  up; so is a line that kept its source text when the project has a supporting source.* …" (F6)
- `StringTable.Repair` (changed) — "Fixing a stored translation asks only its open lines: a suspect line is asked
  again alone and goes to the supporting sources if it still fails; a given-up line goes to the supporting sources
  only. A given-up line stays open until it is accepted. The other lines and their warnings stay as they are. A batch
  that became missing or unreadable since the check is left out." (F3)

**Reads** (profile: native Hungarian, English C1, German B2, French B1)

| Language | Reads |
|---|---|
| `Hungarian` | yes (native) |
| `English` | yes |
| `German` | yes (B2 is enough) |
| `French` | no (B1) |
| `Spanish` | no (not in the profile) |
| `" english "` | yes (case and edge spaces ignored) |
| any, empty profile | no |

**Profile**

| Native, others | Expected |
|---|---|
| Hungarian; English C1, German B2 | saved |
| (null); English C1 | saved (no native) |
| `"  "`; English C1 | saved, native none |
| Hungarian; Hungarian C2 | refused: `Hungarian is already the native language.` |
| Hungarian; English C1, english B1 | refused: `English is listed twice.` |
| Hungarian; Klingon C1 | refused: `Klingon is not a language the app offers.` |
| `hungarian`; `english` C1 | saved as `Hungarian`; `English` C1 (canonical names) |
| `settings.json` without `languages` | empty profile |
| `settings.json` with a language at level `"B3"`, projects root `D:\Books` | empty profile; projects root still `D:\Books` (F5) |
| `settings.json` with English twice (valid JSON) | empty profile; the other settings kept |

**Selector order** (the app's 13 languages)

| Profile | First entries of the list |
|---|---|
| native Hungarian; English C1, German B2, French B1 | Hungarian, English, German, French, Czech, Danish, … (rest alphabetically, without these four) |
| native Hungarian; German B2, English B2 | Hungarian, English, German, Czech, … (equal levels alphabetically) |
| empty | Czech, Danish, Dutch, English, … (today's order) |

**Level text** (proposed wording, Q4)

| Level | Text |
|---|---|
| A1 | `A1 – beginner: single words and set phrases` |
| A2 | `A2 – elementary: simple everyday sentences` |
| B1 | `B1 – intermediate: the main points of clear text` |
| B2 | `B2 – upper intermediate: everyday text without effort` |
| C1 | `C1 – advanced: demanding text, nuances too` |
| C2 | `C2 – near-native: everything, effortlessly` |

**Upload** (primary `German Translation.xml`, RDR2)

| Project, file | Expected |
|---|---|
| `English Translation.xml` (RDR2, English) | added as English, stored under `source/supporting/<hash>/` |
| a copy of the primary under another name | refused: `This file is already the primary source.` |
| the same English file again, renamed | refused: `This file is already a supporting source.` |
| another file also named `English Translation.xml`, other content | added; both kept |
| an RDR2 file chosen as German (the primary's language) | added |
| an `.xml` with another root element | refused with the `InvalidStringTableException` message |
| a book (EPUB) project, any file | refused: `Only a string table can have supporting sources.` |
| a file named `a; line 2: b.xml` | refused: the name cannot hold `; line ` |
| a file named `..\x\English.XML` | added as `English.xml` (sanitized like the primary) |
| a copy of the primary, project made before its hash was recorded | refused: `This file is already the primary source.`; the primary's hash is now in `project.json` |

**List**

| Steps | Expected list |
|---|---|
| add English, add French | English, French |
| … move French up | French, English |
| … move French up again | French, English (no change at the top) |
| … remove English | French; the English file's folder is gone |
| add English; then the settings form is saved from a page opened before the add | English (F1) |

**Pairing** (structural tokens of RDR2)

| Primary entries | Supporting entries | Supporting text of the primary text |
|---|---|---|
| `0x1 "~z~Guten Morgen."`, `0x2 "~z~Guten Morgen."` | `0x1 "~z~Good morning there."`, `0x2 "~z~Good morning."` | `~z~Good morning there.` (first id) |
| `0x2 "~z~Guten Morgen."`, `0x1 "~z~Guten Morgen."` | as above | `~z~Good morning.` (first id in the primary's order) |
| `0x1 "Alpha"` | `0x9 "Alpha-en"` | (null): id missing |
| `0x1 "~z~~sl:0.0:1.7~Hallo"` | `0x1 "~z~~sl:0.0:1.4~Hello"` | (null): structural tokens differ |
| `0x1 "~z~Hallo ~s~Welt"` | `0x1 "~z~Hello world"` | `~z~Hello world` (format tokens may differ) |
| `0x1 "Hallo"` | `0x1 "~1~"` | (null): no letter |

**Step 2** (texts `Alpha`, `Bravo`; supporting English unless stated)

| Setup | Batch 1 stored | Warning |
|---|---|---|
| nothing fails | `[1] hu Alpha\n[2] hu Bravo` | (null); `Delta` never asked |
| cannot translate `Bravo` | `[1] hu Alpha\n[2] hu Delta` | `line 2: translated via English "English Translation.xml" (unnumbered line 1 of 1: "no idea")` |
| cannot translate `Bravo`; sources French then English | `[2] hu Foxtrot` | `line 2: translated via French "French Translation.xml" (…)`; `Delta` not asked |
| cannot translate `Bravo`, `Foxtrot`; sources French then English | `[2] hu Delta` | `line 2: translated via English …` |
| cannot translate `Bravo`; no supporting source | `[2] Bravo` | `line 2: source text kept (…)` (today) |
| cannot translate `Bravo`; the model is lost while asking `Delta` | run failed with the HTTP error | — |
| cannot translate `Bravo`; the English file deleted after the upload | run failed: the message names `English Translation.xml` (F2) | — |
| nothing fails; the English file deleted after the upload | `[2] hu Bravo`, run finished (no supporting file read, F2) | (null) |

**Steps 3 and 4** (texts `Alpha`, `Bravo`; cannot translate `Bravo` and every supporting text of it)

| Supporting sources, profile | Batch 1 line 2 | Warning |
|---|---|---|
| English; default profile (English C1) | `Delta` | `line 2: English text kept from "English Translation.xml" (…)` |
| French; default profile (French B1) | `Bravo` | `line 2: source text kept (…)` |
| French then English; default profile | `Delta` (reads English best) | `English text kept from "English Translation.xml"` |
| two English files `A.xml` (`Golf`), `B.xml` (`Hotel`) | `Golf` (first in the list) | `English text kept from "A.xml"` |
| English; empty profile | `Bravo` | `source text kept (…)` |
| English; profile German C2, English B2, primary German (Q1) | `Delta` (the primary does not compete) | `English text kept from "English Translation.xml"` |
| English; primary `~z~Bravo ~s~now`, English `~z~Delta now` (RDR2 tokens) | `~z~Delta now` | `English text kept from "English Translation.xml" (…, format tokens differ)` (F7) |

**No drift**

| After batch 1 of 2, change | Expected |
|---|---|
| add a supporting source | the run continues; no `SettingsDriftException` |
| remove or reorder a supporting source | the run continues |
| change the user's languages | the run continues |

**Stored check**

| Project state | Expected list |
|---|---|
| translated; line 2 kept the source; no supporting source | (none) (today) |
| translated; line 2 kept the source; English supporting source added later | `0001_0001 line 2: given up` |
| as above, line 2 accepted | `0001_0001 line 2: given up`, accepted, not open |
| line 1 `unchanged` and kept before (`source text kept (unchanged)`); a supporting source | `0001_0001 line 1: given up`, open (listed once; not "translation failed", F3) |
| line 1 `unchanged` and kept before; no supporting source | `0001_0001 line 1: unchanged`, translation failed (today) |
| line 2 `English text kept from "English Translation.xml"`; that source removed, none left | `0001_0001 line 2: given up`, open (F6) |

**Repair**

| Project state | Expected |
|---|---|
| line 2 `source text kept (…)`; English supporting source added later | asked 1 time (`Delta`), batch 1 `[2] hu Delta`, warning `translated via English …`; note `0001_0001: asking 1 string via English "English Translation.xml"` |
| as above, the model cannot translate `Delta`; profile English C1 | `[2] Delta`, `English text kept from …`; 1 failed (F10); checked again: still `given up`, open (F3) |
| … Repair again, nothing changed | `Delta` asked again; same result |
| … line 2 accepted, Repair again | not asked |
| line 2 `English text kept from "English Translation.xml" (<why>)`; English removed, none left | no request; `[2] Bravo`, `source text kept (<why>)` (F6) |
| line 1 edited to `Das ist ein Test.` (unchanged), its re-ask fails, English `This is a test.` | line 1 translated via English |
| no supporting source, line 2 kept | not asked (today) |

Questions raised by the examples, all decided (2026-12-11):

- **Q1 — Step 3 when the user reads the primary language at least as well.** Decided: the primary does **not**
  compete; a readable supporting text is kept even then (last row of "Steps 3 and 4"). The user: a supporting source
  is added because the primary text is not satisfying, otherwise there would be no reason to translate it again. The
  proposal to skip step 3 in that case was rejected.
- **Q2 — Glossary in step 2.** Decided: sent unchanged; names often stay the same across languages, and a second
  glossary per language is out of scope.
- **Q3 — Warning wording.** Decided: `translated via <Language> "<File>" (<why the primary failed>)` and
  `<Language> text kept from "<File>" (<why the primary failed>)`. Only the primary's failure is in the parentheses;
  why each supporting source failed goes to the run log as notes.
- **Q4 — Level text.** Decided: English only on the UI (table "Level text"); no Hungarian exam names.

Rule wording: approved by the user as proposed (2026-12-11); the spec review changes to `StringTable.StoredCheck`,
`StringTable.Repair` and `Languages.Profile` approved the same day.

## 6. Diagrams

The fallback chain for one string (§3.4):

```plantuml
@startuml
start
:Ask the primary text alone (step 1);
if (good answer?) then (yes)
  :Store the translation;
  stop
endif
while (next supporting source with a paired text?) is (yes)
  :Ask its text alone, From = its language (step 2);
  if (good answer?\nprimary's structural tokens, not suspect) then (yes)
    :Store it, warning "translated via";
    stop
  endif
endwhile (no)
if (a paired source in a language the user reads?) then (yes)
  :Keep the best-read source's text (step 3)\nwarning "<Language> text kept from";
else (no)
  :Keep the primary text (step 4)\nwarning "source text kept";
endif
stop
@enduml
```

Where the data comes from:

```plantuml
@startuml
package "App" {
  [Setup page] as Setup
  [Source tab] as SourceTab
  [Review tab] as Review
  [JobService] as Jobs
}
package "Core" {
  [UserLanguages] as Langs
  [ProjectStore] as Store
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
SourceTab --> Store : add / move / remove
Store --> ProjectJson : SupportingSources
Store --> SupportingFiles
Jobs --> Settings : read profile
Jobs --> Source : RunPlan + Reader
Source --> Pairing : primary + supporting documents
Pairing --> Translator : paired texts
Translator --> Chunks : line + warning
Review --> Jobs : Repair (given-up lines)
@enduml
```
