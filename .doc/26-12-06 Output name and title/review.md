# Review — Output file name with the language and the translated title

Phase 4, 2026-12-06. Branch `feature/output-name` (`999f53f`) against `main`. Inputs: `spec.md`, `todo.md`,
`git diff main...HEAD`.

## 1. Summary & Verdict

The feature is implemented as specified: `OutputName.Stem` names the files, `OutputBuilder` writes the translated
title and the source authors and removes old `*.epub` / `*.md`, `TranslationRun` proposes the title before the first
translated chunk (trial or full run), `WithLanguages` clears it on a language change (by hand and through
`RunRestore`), and the Source tab shows and saves the field. All deviations from the spec are documented in the
`todo.md` done notes and are improvements or clarifications.

- `dotnet build BookTranslator.slnx`: succeeded, 0 warnings, 0 errors.
- `dotnet test BookTranslator.slnx`: 172 passed, 0 failed, 0 skipped (`Meta` scenarios included).

**Verdict: approve with follow-ups.** One medium finding (F1: an EPUB with an empty `<dc:title/>` sends an empty
title to the model), two test gaps (F2, F3) and one spec text fix (F4). Task 10 (manual check with Qwen, Calibre and
FBReader) is still open and has to be done before merging.

## 2. Spec Compliance Checklist

| Item (spec) | Status | Note |
|---|---|---|
| §2 `OutputName.cs` created | ✅ | Extra optional `fallbackTitle` parameter (done note, task 1). |
| §2 `TranslationProject.TranslatedTitle`, `WithLanguages` | ✅ | |
| §2 `Book.Authors`, `BookReader` (EPUB `dc:creator`, PDF `Information.Author`) | ✅ | |
| §2 `EpubWriter` one escaped `dc:creator` per author | ✅ | |
| §2 `OutputBuilder`: name, title, authors, cleanup | ✅ | |
| §2 `ProjectPaths.OutputFile` replaced | ⚠️ deviation | Kept as `OutputFile(stem, extension)`; documented, acceptable. |
| §2 `TranslationRun` title before the first translated chunk | ✅ | Extra file `TitleAnswer.cs` (documented). |
| §2 `RunRestore` through `WithLanguages` | ✅ | |
| §2 `SourceTab.razor` field, cleared on language change | ✅ | Extra: follows a title proposed by a job (documented). |
| §3 Names: trim, invalid chars, whitespace, trailing dots, 150 limit | ✅ | |
| §3 Names: equal title → no brackets | ⚠️ spec text | Code keeps the translated spelling (`hu - dune`), per the approved example; §3 text says `<original>` (F4). |
| §3 Names: blank original → source file stem | ⚠️ | `Stem` does it, but `BookReader` gives `""` for an empty `<dc:title/>`, so the title request gets an empty source (F1). |
| §3 Cleanup, `OutputFiles.NotDeleted`, App warnings | ✅ | `JobService` and `ProjectService.RebuildOutputAsync` log them. |
| §3 `RunResult.TitleNote` for a dropped or failed title | ✅ | |
| §3 Answer check (single line, ≤ max(3 × length, 30), quotes stripped) | ✅ | |
| §3 Title saved in `project.json` at once, used by the full run's output | ✅ | Plus `WithSavedTitle` for an engine restart inside the same job (documented). |
| §3 `TranslatedTitle` not in `RunFingerprint`, `NeedsModel` unchanged | ✅ | |
| §3 Not in `RetranslateAsync` | ✅ code / ❌ test | No scenario (F2). |
| §5 Rules `Output.FileName`, `Output.Metadata`, `Output.Cleanup`, `Translation.Title`, `Translation.TitleLanguage` | ✅ | All examples present, plus boundary scenarios. |
| §5 `.doc/rules-overview.md` regenerated, `plans-issues.md` updated | ✅ | |
| §5 Manual check (fake model end to end, Qwen, Calibre, FBReader) | ❌ open | Task 10. The fake-model part was done in task 8. |

## 3. Findings

### F1 — Medium: an empty EPUB title is sent to the model as the title

`BookReader.ReadEpub` takes `FirstOrDefault(title)?.Value.Trim() ?? stem`: the file-stem fallback applies only when
there is no `<dc:title>` element at all. An empty `<dc:title/>` (seen in converted or hand-made EPUBs) gives
`Book.Title == ""`. Before this feature that only meant an empty EPUB title; now `ProposeTitleAsync` sends an empty
source to the model, and `TitleAnswer.Accept` allows up to 30 characters, so whatever the model makes up becomes the
translated title, the EPUB title and the file name. The PDF reader already falls back on a blank title.

Spec §3 assumes "as `BookReader` already falls back to", which is only half true. Recommended fix: in `ReadEpub`,
fall back to the file stem when the trimmed title is empty (same as the PDF reader); add an `Output.Metadata` or
`Translation.Title` scenario with a source EPUB whose title is empty.

### F2 — Low: no scenario for "re-translations leave the title alone"

The rule `Translation.Title` says re-translations leave the title alone. `RetranslateAsync` is not touched by the
diff, so the behaviour holds, but no scenario checks it: a later refactor that routes re-translation through
`ExecuteAsync` would stay green. Recommended: one scenario (project without a title, retranslate chunk 1 → model
asked once, saved title stays `(null)`), or mark the rule `@partial` with a `Gaps:` line.

### F3 — Low: `WithSavedTitle` (engine restart in the same job) is untested

`TranslationRun.WithSavedTitle` reads a title that an earlier attempt of the same job saved in `project.json`, so the
retry after an engine restart does not ask again. No scenario covers it. Recommended: a `Translation.Title` scenario
where the plan's project has no title but `project.json` already has one → the model is not asked for the title.

### F4 — Low (docs): spec §3 text contradicts the approved example

§3 says "No translated title, or one equal to the original (ordinal, ignoring case) → `<code> - <original>`". The
approved example `"  dune "` / `"Dune"` → `"hu - dune"` (and the code) keep the translated spelling. The rule text in
`Output.feature` is consistent with the code. Recommended: correct §3 to "→ `<code> - <translated>` (no brackets)".

### F5 — Nit: the title request is invisible in retries and timing

`ProposeTitleAsync` passes `onRetry: null`, so retries of the title request are not counted in `RunResult.Retries` or
the manifest. Its duration falls inside the first chunk's elapsed time, which slightly lowers the first throughput
and ETA estimate (only while no `TokensPerSecond` is reported). Recommended: count title retries with the chunk
retries; the timing effect can stay.

### F6 — Nit: `SourceTab` reads `project.json` on every job change

`OnChangedAsync` calls `ProjectsService.Get` (a disk read) on every `Jobs.Changes` notification while this project
is idle, including progress ticks of another project's job. With chunks taking tens of seconds this is negligible;
noted in case progress notifications become more frequent.

### F7 — Info: a language changed and changed back loses the title

In the Source tab, switching "To" from Hungarian to German and back to Hungarian before saving leaves the field
empty: `LanguagesChanged` clears it at the first change and has nothing to restore. This matches the spec ("visibly
empties"), and the next run proposes the title again. No change recommended; mention it if users trip over it.

### F8 — Info: path length

The stem is capped at 150 characters; together with the project folder and `output\` the full path can exceed 260
characters. .NET handles long paths, Explorer and some readers may not. Within the spec; watch it in task 10.

## 4. Recommended Follow-ups

1. Task 10 manual check (blocking the merge).
2. F1: `BookReader.ReadEpub` falls back to the file stem for a blank title, with a scenario.
3. F2, F3: two `Translation.Title` scenarios (re-translation; title already saved by the same job).
4. F4: fix the sentence in spec §3.
5. F5 (optional): count title retries.

## 5. As-built Diagrams

Deviations from the spec diagrams: `TitleAnswer` is a separate class; `OutputName.Stem` takes a `fallbackTitle`;
`ProjectPaths.OutputFile(stem, extension)` stays; `TranslationRun` reads a saved title first (`WithSavedTitle`);
`OutputFiles` carries `NotDeleted` and `RunResult` carries `TitleNote`, logged by the App.

```plantuml
@startuml
class OutputName <<static>> {
  +MaxLength : int = 150
  +Stem(languageCode, translatedTitle, originalTitle, fallbackTitle = "") : string
}
class OutputBuilder <<static>> {
  +Write(book, project, paths) : OutputFiles?
  -DeleteOthers(folder, keep) : IReadOnlyList<string>
}
class OutputFiles <<record>> {
  +Epub : string
  +Markdown : string
  +NotDeleted : IReadOnlyList<string>
}
class EpubWriter <<static>> {
  +Write(path, title, langCode, authors, chapters)
}
class ProjectPaths {
  +OutputFile(stem, extension) : string
}
class Book <<record>> {
  +Title : string
  +Authors : IReadOnlyList<string>
}
class TranslationProject <<record>> {
  +TranslatedTitle : string?
  +WithLanguages(from, to) : TranslationProject
}
class TitleAnswer <<static>> {
  +Accept(paragraphs, originalTitle, out rejection) : string?
}
class TranslationRun {
  +ExecuteAsync(plan, progress, ct) : Task<RunResult>
  -WithSavedTitle(plan) : TranslationProject
  -ProposeTitleAsync(...) : Task<(TranslationProject, string?)>
}
class RunResult <<record>> {
  +Output : OutputFiles?
  +TitleNote : string?
}
class RunRestore <<static>>
class JobService
class ProjectService
OutputBuilder ..> OutputName
OutputBuilder ..> EpubWriter
OutputBuilder ..> ProjectPaths
OutputBuilder ..> Book
OutputBuilder --> OutputFiles
TranslationRun ..> TitleAnswer
TranslationRun ..> OutputBuilder
TranslationRun --> RunResult
RunRestore ..> TranslationProject : WithLanguages
JobService ..> RunResult : logs TitleNote, NotDeleted
ProjectService ..> OutputBuilder : rebuild, logs NotDeleted
@enduml
```

```plantuml
@startuml
start
:read title saved in project.json (WithSavedTitle);
while (next chunk?) is (yes)
  if (chunk needs translating?) then (yes)
    if (no chunk translated yet in this run\nand no translated title?) then (yes)
      :translate Book.Title through RetryPolicy;
      if (TitleAnswer.Accept: single line,\nquotes stripped, not too long?) then (yes)
        :save TranslatedTitle in project.json;
      else (no, or request failed)
        :TitleNote = reason;
      endif
    endif
    :translate chunk;
  endif
endwhile (no)
if (full run?) then (yes)
  :write EPUB + Markdown named by OutputName.Stem;
  :delete other *.epub / *.md (NotDeleted on failure);
else (trial)
endif
:JobService logs TitleNote and NotDeleted as warnings;
stop
@enduml
```

---

# Review, round 2 — follow-up tasks 11–21

Phase 4, 2026-12-06. Branch `feature/output-name`: the follow-ups are **uncommitted** working-tree changes on top of
`999f53f`. Inputs: `spec.md`, `todo.md` (tasks 11–21), round 1 above, `test-quality.md`, `git diff` (working tree
against `HEAD`).

## R2.1 Summary & Verdict

Every accepted finding (F1–F5, T1–T14) is closed. F1 is fixed in `BookReader.ReadEpub` (a blank `dc:title` falls back
to the file stem), F5 in `TranslationRun.ProposeTitleAsync` (title retries go through the chunks' `onRetry`
counter). Everything else is new or changed scenarios and steps. The mutation checks described in the done notes
(tasks 14, 15, 17, 18, 19) give the new examples teeth. The one exception is T6, explained in R2.3.

- `dotnet build BookTranslator.slnx`: succeeded, 0 warnings, 0 errors.
- `dotnet test BookTranslator.slnx`: 191 passed, 0 failed, 0 skipped (`Meta` scenarios included).

**Verdict: approve.** No new defect. Two low documentation and test findings (R1, R2) and one nit (R3). Before
merging: commit the follow-ups and do task 10 (the manual check with Qwen, Calibre and FBReader).

## R2.2 Compliance with round 1 and the test review

| Finding | Status | Where |
|---|---|---|
| F1 blank EPUB title | ✅ fixed | `BookReader.cs`; scenario "A source EPUB with a blank title falls back to the file name" (red before, green after). |
| F2 re-translation leaves the title alone | ✅ | "Translating a chunk again does not ask for a title". |
| F3 title saved by the same job | ✅ | "A title the project file already holds is used and not asked for again" (red with `WithSavedTitle` disabled). |
| F4 spec §3 equal-title sentence | ✅ | `spec.md` §3 "Names". |
| F5 title retries counted | ✅ fixed | `TranslationRun.cs`; rule text extended (user's choice, task 20); scenario red before, green after. |
| F6–F8 | info | No task, as agreed. |
| T1 exact cut | ✅ | Exact 148-character name; step with assertion logic deleted. |
| T2 whitespace, collapse, empty original | ✅ | Two Outline rows plus the `"???"` scenario. |
| T3 PDF author not split | ✅ | `"Le Guin, Ursula K."`. |
| T4 escaping, `:` `?` only out of the file name | ✅ | `&` scenario. |
| T5 nav title, trimmed/blank authors | ✅ | |
| T6 case-only rename | ⚠️ behaviour only | See R2.3. |
| T7 open-file step depends on Windows | ✅ | Step summary. |
| T8 source language change | ✅ | Outline row `"German"` → `"Hungarian"`. |
| T9 `3 ×` factor | ✅ | Rows for a 20-character title, 60 / 61. |
| T10 declarative title phrase | ✅ | `the model translates the title as {}`. |
| T11 decoupled from `RetryPolicy.Attempts` | ✅ | `the title request fails with {}`. |
| T12 resumed run, blank title, request content | ✅ | Three scenarios. |
| T13 column alignment | ✅ | |
| T14 one phrase for the written name | ✅ | `the output EPUB is named {}` via `RunContext.LastOutput`. |
| Rules overview | ✅ | Regenerated; `Output.FileName` 4/10, `Output.Metadata` 8/8, `Output.Cleanup` 5/5, `Translation.TitleLanguage` 2/4, `Translation.Title` 14/22. |

## R2.3 Findings

### R1 — Low (docs): spec §5 and §3 do not have the new `Translation.Title` sentence

Task 20 appended "Retries of the title request are counted with the chunks' retries." to the `Translation.Title`
description in `Translation.feature`, with the user's approval. `spec.md` §5 still quotes the old description, and
§3 "Title translation" says only "send it through `RetryPolicy` like a chunk". The feature file is the source of
the rule wording, so nothing is wrong at runtime, but the spec is the document the next feature reads.
Recommended: add the sentence to §5 and one line to §3.

### R2 — Low (test): "The title request carries the book's title and the target language" checks loosely

`the title request asks for {} in {}` asserts that the last message *contains* `<TextHeader>\n<title>`, and that the
target language appears *somewhere* in the request. A request that sent the title together with chunk text
(`"The Hobbit\n\n<chunk>"`) would still pass. The language half is enough here, because `From` is `"English"` and the
check looks for `"German"`. Recommended (optional): assert that the text after `TextHeader` equals the title exactly.

### R3 — Nit: line length in `ProposeTitleAsync`

`TranslationRun.cs`, the `retry.ExecuteAsync(...)` call now runs to about 130 characters on one line, longer than
the surrounding code. Break it before `(_, _) => onRetry()`.

### R4 — Info: the T6 scenario cannot go red

As documented in task 16: the written file always has the new casing on disk, so `DeleteOthers` never sees the old
spelling, and an ordinal comparison stays green. The scenario is kept as a behaviour check (exact new name, nothing
deleted, nothing reported). `OrdinalIgnoreCase` is an unreachable safeguard today. Accepted.

### R5 — Info: a book without a real title gets its file stem translated

After F1, an EPUB with a blank title sends the file stem (e.g. `book_v2_final`) to the model as the title. The answer
check limits the damage (single line, at most 30 characters here), and the field can be edited. No change
recommended; keep an eye on it in task 10.

## R2.4 Recommended Follow-ups

1. Commit the follow-up changes (tasks 11–21) once the user approves the message.
2. Task 10, the manual check (blocks the merge).
3. R1: add the retry sentence to `spec.md` §5 and §3 (docs only).
4. R2, R3 (optional): an exact title assertion; wrap the long line.

## R2.5 As-built Diagram (changes since round 1)

The only design changes are F1 (`BookReader` fallback) and F5 (the title request uses the run's retry counter).
The round 1 class diagram still holds, except for the signature below.

```plantuml
@startuml
start
:BookReader.ReadEpub;
if (dc:title missing or blank after trim?) then (yes)
  :Book.Title = source file stem;
  note right: F1 fixed in round 2
else (no)
  :Book.Title = trimmed dc:title;
endif
:TranslationRun.ExecuteAsync;
:read title saved in project.json (WithSavedTitle);
if (first translated chunk and no translated title?) then (yes)
  :ProposeTitleAsync(..., onRetry, ct);
  note right: F5 fixed: retries++ like the chunks
endif
:translate chunks (same onRetry counter);
:RunResult.Retries and manifest include title retries;
stop
@enduml
```

---

# Review, round 3 — follow-up tasks 22–23

Phase 4, 2026-12-06. Branch `feature/output-name`: tasks 11–23 are still **uncommitted** working-tree changes on top
of `999f53f`. Inputs: `spec.md`, `todo.md` (tasks 22, 23), round 2 above, `git diff` (working tree against `HEAD`).

## R3.1 Summary & Verdict

Both accepted round 2 findings are closed. R1: `spec.md` §5 quotes the `Translation.Title` description with the
sentence "Retries of the title request are counted with the chunks' retries.", the same words as
`Translation.feature` (only the line wrapping differs), and §3 "Title translation" says the title's retries are
counted in `RunResult.Retries` and the manifest. R3: the `retry.ExecuteAsync(...)` call in `ProposeTitleAsync` is
broken before `(_, _) => onRetry()`; formatting only, no behaviour change.

- `dotnet build BookTranslator.slnx`: succeeded, 0 warnings, 0 errors.
- `dotnet test BookTranslator.slnx`: 191 passed, 0 failed, 0 skipped (`Meta` scenarios included), same as task 21.

**Verdict: approve.** No new finding beyond one nit (Q1). Before merging: commit tasks 11–23 and do task 10 (the
manual check with Qwen, Calibre and FBReader).

## R3.2 Compliance with round 2

| Finding | Status | Where |
|---|---|---|
| R1 spec text for counted title retries | ✅ | `spec.md` §5 (`Translation.Title` description) and §3 "Title translation". |
| R2 exact title assertion | not taken | Optional; the user did not accept it (todo, round 2 follow-ups). |
| R3 long line in `ProposeTitleAsync` | ✅ | `TranslationRun.cs`; the longest new line is now 105 characters (the `Action onRetry` parameter line). |
| R4, R5 | info | No task, as agreed. |

## R3.3 Findings

### Q1 — Nit (docs): the new §5 sentence is not wrapped

In `spec.md` §5 the sentence was appended to the existing line, which is now 159 characters long; the surrounding
prose wraps at about 117. Rendering is unaffected. Fix it whenever the spec is touched next; no task needed.

### Q2 — Info: two long lines in `TranslationRun.cs` predate this feature

Lines 71 (127 characters) and 216 (133 characters) are over 120 characters, but both are on `main` already and not
part of this diff. Out of scope.

## R3.4 Recommended Follow-ups

1. Commit tasks 11–23 once the user approves the message.
2. Task 10, the manual check (blocks the merge).
3. Q1 (optional): rewrap the §5 line.

## R3.5 As-built Diagrams

No design change since round 2: R1 is documentation and R3 is formatting. The round 1 class diagram and the
round 2 activity diagram still hold.

---

# Review, round 4 — follow-up tasks 24–26

Phase 4, 2026-12-06. Branch `feature/output-name`: tasks 11–26 are still **uncommitted** working-tree changes on top
of `999f53f`. Inputs: `spec.md`, `todo.md` (tasks 24–26), `test-quality.md` round 2 (U1, U5), round 3 above,
`git diff` (working tree against `HEAD`).

## R4.1 Summary & Verdict

Both accepted test findings are closed. U1: "A source EPUB with a blank title falls back to the file name" is a
Scenario Outline with the rows `""` and `"   "`, expected values unchanged. U5: `the output EPUB is named {}` asserts
`context.LastOutput` is not null ("no output was written") before reading the name. Task 26 regenerated the overview:
`Output.Metadata` shows 8 scenarios / 9 examples, as the task expected. No production code changed in this round
(`BookReader.cs` still holds only the task 12 change).

- `dotnet build BookTranslator.slnx`: succeeded, 0 warnings, 0 errors.
- `dotnet test BookTranslator.slnx`: 192 passed, 0 failed, 0 skipped (`Meta` scenarios included), one more than
  round 3 (the new `"   "` row).

**Verdict: approve.** No defect. One low test finding (V1) explains why the task 24 mutation check could not be met
and how a discriminating example would look. Before merging: commit tasks 11–26 and do task 10 (the manual check
with Qwen, Calibre and FBReader).

## R4.2 Compliance with test review round 2

| Finding | Status | Where |
|---|---|---|
| U1 whitespace-only EPUB title | ✅ row added / ⚠️ cannot fail | `Output.feature`, rule `Output.Metadata`; see V1. |
| U2 description additions | not taken | Optional; the user did not accept it. |
| U3 manifest retry step | not taken | Optional. |
| U4 fake model answering the title by content | not taken | Optional. |
| U5 clear failure without output | ✅ | `OutputSteps.ThenEpubNamed`; checked by hand with a temporary scenario (done note, task 25). |
| Rules overview | ✅ | `Output.Metadata` 8/9; the other new rules unchanged since round 3. |

## R4.3 Findings

### V1 — Low (test): the `"   "` row cannot go red; a padded title would

The task 24 done note guessed that the XML loader drops a whitespace-only text node. Confirmed:
`XDocument.Load` without `LoadOptions.PreserveWhitespace` gives `Value == ""` for `<dc:title>   </dc:title>`, but
keeps the padding of `<dc:title>  Dune  </dc:title>` (`"  Dune  "`). So the `"   "` row runs the same path as the
`""` row, and the `.Trim()` in `BookReader.ReadEpub` is reached only by a title with text and padding, which no
scenario has. Without the trim such a book would get `dc:title` `"  Dune  "` and a Markdown heading with spaces (the
file name would still be right, `OutputName` trims).

Recommended (optional): one more `Output.Metadata` scenario, a source EPUB titled `"  The Hobbit  "`, `the project
has no translated title` → the EPUB title is `"The Hobbit"`; it goes red without the `.Trim()`. The `"   "` row can
stay as a behaviour check, like the T6 scenario (R4 in round 2).

### V2 — Info: one pre-existing long line in `OutputSteps.cs`

Line 40 (`GivenFileOpen`, 128 characters) predates this round; task 16 only added the summary above it. Out of scope.

## R4.4 Recommended Follow-ups

1. Commit tasks 11–26 once the user approves the message.
2. Task 10, the manual check (blocks the merge).
3. V1 (optional): a padded-title scenario under `Output.Metadata`.
4. Q1 (optional, from round 3): rewrap the long §5 line in `spec.md`.

## R4.5 As-built Diagrams

No design change since round 2: tasks 24–26 change scenarios, step code and the generated overview only. The round 1
class diagram and the round 2 activity diagram still hold.

---

# Task 10 manual check (2026-12-06)

The user checked the output EPUB in Calibre (title, author, language) and in FBReader. One defect and one input
problem were found with the "Antwort auf Hiob" project; both are logged in `.doc/plans-issues.md` under "Output EPUB
cannot be opened in Calibre, and its title and author are garbage", to be fixed on `bug/output-name-path-length`.

- **M1 — High (defect, outside this branch): full path over `MAX_PATH`.** Output folder 114 characters (OneDrive),
  EPUB name 149, full path 264 > 260. Windows hands out the 8.3 alias `HU-JBV~1.EPU`, and Calibre refuses the `.EPU`
  extension. This is round 1 F8 turned real: the 150-character stem limit is within the spec, but the spec did not
  take the folder into account. Fix in the bug branch: limit the stem by the full path.
- **M2 — Medium (input, open design question): source metadata passed through.** An Anna's Archive `dc:title` with
  author, edition, publisher and hash, and the placeholder author `Unknown Author`, are copied as they are. The
  writer is correct; the input is junk. Open question in the backlog entry.

**Merge:** decided by the user (2026-12-06): PR #2 waits for the M1 fix.
