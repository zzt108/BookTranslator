# Todo — Output file name with the language and the translated title

Spec: `spec.md` (this folder). Branch: `feature/output-name`. Rules: `Output.FileName`, `Output.Metadata`,
`Output.Cleanup` in `tests/BookTranslator.Specs/Features/Output.feature`; `Translation.Title`,
`Translation.TitleLanguage` in `tests/BookTranslator.Specs/Features/Translation.feature`.

- [x] **1. `OutputName.Stem`.** Create `src/BookTranslator.Core/Books/OutputName.cs`: trim, "none" for a blank
  translated title, no brackets when equal to the original (ignoring case), invalid file-name characters removed,
  whitespace runs collapsed, trailing dots/spaces trimmed, 150-character limit (brackets dropped first, then cut on
  a whitespace boundary), blank original → caller's fallback. Add the `Rule: Output.FileName` block with its
  description and the 6 examples as a Scenario Outline.
  Rule: `Output.FileName` · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0; the
  6 examples pass.
  **Done:** `Stem` has a fourth optional parameter `fallbackTitle` (the caller's fallback for a blank original). Spec §3 says an equal translated title gives `<code> - <original>`, but the approved example `"  dune "` / `"Dune"` gives `hu - dune`: followed the example (the translated title stays the main part, only the brackets go). Two extra scenarios (140 characters; 40 words cut at a whole word). New step phrases: the output-name steps, there was no vocabulary for names.

- [x] **2. Source authors.** `Book` gets `Authors` (`IReadOnlyList<string>`, empty when unknown); `BookReader`
  reads every `dc:creator` of the EPUB OPF (trimmed, blanks skipped, document order) and the PDF's
  `Information.Author` (one author, not split). Update every `new Book(...)` caller.
  Rule: `Output.Metadata` (author examples 3–5; the assertions go through task 4's output) · Feature:
  `Output.feature`.
  **Verification:** `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` green; a step-level
  check reading a generated EPUB with two creators and a PDF with an author returns them (used by task 4's
  scenarios).
  **Done:** `Book(Title, Chapters, Authors)`, no default value. Checked with four throwaway scenarios (two EPUB creators
  in order, none, a PDF author, a PDF without one), then deleted: the rule `Output.Metadata` asserts through the output
  in task 4. `SourceBookSteps` writes the test source books (EPUB and PDF with title and authors) for those scenarios.

- [x] **3. `TranslatedTitle` and `WithLanguages`.** `TranslationProject` gets `TranslatedTitle` (`string?`) and
  `WithLanguages(from, to)` (clears the title when From or To changes, ignoring case and edge whitespace).
  `RunRestore.From` sets the languages through `WithLanguages`. `TranslatedTitle` stays out of `RunFingerprint`.
  Add the `Rule: Translation.TitleLanguage` block with its 3 examples.
  Rule: `Translation.TitleLanguage` · Feature: `Translation.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Translation"` green, count not 0;
  existing `RunRestore` scenarios still green.
  **Done:** `WithLanguages` returns the project unchanged when both languages are the same ignoring case and edge
  whitespace (so `" english "` does not rewrite `From`). Checked that the restore scenario is red when `RunRestore`
  goes back to `project with { From, To }`. New steps in `TitleSteps` (no title vocabulary existed). Because a new rule
  makes the generated overview stale, the overview is regenerated after every task that adds a rule, not only in
  task 9.

- [x] **4. Output name, title and authors.** `OutputBuilder.Write` names both files with `OutputName.Stem`
  (code from `LanguageCodes.For(project.To)`, translated title, `Book.Title`, fallback the source file stem); title =
  `TranslatedTitle` when set, else `Book.Title`, used for `dc:title`, the `nav` and the Markdown heading;
  `EpubWriter.Write` gets `authors` and writes one escaped `dc:creator` each. Remove `ProjectPaths.OutputFile`.
  Add the `Rule: Output.Metadata` block with its 5 examples; adjust existing `Output.*` scenarios that assert the old
  file name.
  Rule: `Output.Metadata` (and existing `Output.Epub`, `Output.LanguageCode`) · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0;
  `dotnet build BookTranslator.slnx` with no new warnings.
  **Done:** `ProjectPaths.OutputFile` is not removed but changed to `OutputFile(stem, extension)`: the folder layout
  stays in `ProjectPaths`, the name comes from `OutputName` (spec §2 says "replaced by a name from `OutputName`").
  No existing scenario asserted the old file name. The five `Output.Metadata` examples are scenarios, not an outline:
  each needs a different source book. New steps: "the output is rebuilt" and the EPUB/Markdown checks.

- [x] **5. Cleanup of old output files.** After writing, `OutputBuilder` deletes every other `*.epub` and `*.md` in
  the output folder; a file that cannot be deleted is skipped and listed in the new `OutputFiles.NotDeleted`; other
  file types are untouched. Add the `Rule: Output.Cleanup` block with its 3 examples (the "open in another program"
  example holds the file open with `FileShare.None` in the step).
  Rule: `Output.Cleanup` · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0.
  **Done:** `OutputFiles(Epub, Markdown, NotDeleted)`; extensions compared ignoring case, paths compared ignoring case
  (a title that only changes case must not delete the file just written). The open file is held with `FileShare.None`
  and closed in an `[AfterScenario]` hook, before the temporary folder is deleted.

- [x] **6. Title translation in the run.** In `TranslationRun.ExecuteAsync` (full run and trial, not
  `RetranslateAsync`): right before the first chunk actually translated, if `TranslatedTitle` is blank, translate
  `Book.Title` with the same strategy, glossary and languages, through `RetryPolicy`; strip surrounding quotes
  (`"…"`, `„…"`, `«…»`); accept one single-line paragraph of at most max(3 × original length, 30) characters; save
  `project.json` at once and use the title for a full run's output. A dropped answer or a failed request sets the new
  `RunResult.TitleNote` and the run goes on. `NeedsModel` unchanged. Add the `Rule: Translation.Title` block with its
  6 examples, using the existing `FakeLlmClient` (a new step phrase for "the model answers the title with ..." needs a
  reason in the done note).
  Rule: `Translation.Title` · Feature: `Translation.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Translation"` green, count not 0;
  existing `Run` scenarios still green (`--filter "Description=Run"`).
  **Done:** the answer check is its own class, `Core/Translation/TitleAnswer.cs` (not in the spec's file list; keeps
  `TranslationRun` readable and pure). `RunContext`'s default project now has `TranslatedTitle = "Könyv"`, otherwise
  every existing `Run` scenario would count the extra title request; the title scenarios start with the new step "the
  project has no translated title". No new phrase for the model's answer: the title is the first request, so "the
  first model response is ..." is reused. A title saved earlier by the same job (engine restart) is read back from
  `project.json` (`WithSavedTitle`) instead of asking again. Extra scenarios beyond the six examples: the 30/31/40
  character boundary, quotes around the answer, a failed request. New steps: saved title, output file name, title note,
  "the first N model requests fail with".

- [x] **7. Warnings in the App log.** `JobService` logs `RunResult.TitleNote` and `OutputFiles.NotDeleted` of a
  finished run as warnings; `ProjectService.RebuildOutputAsync` logs `NotDeleted` (needs a logger in its
  constructor).
  **Verification:** `dotnet build BookTranslator.slnx` green with no new warnings; `dotnet test BookTranslator.slnx`
  green.

- [x] **8. Source tab field.** `SourceTab.razor`: "Translated title" input next to "Title" with the hint from the
  spec, saved with the other settings; changing "From" or "To" applies `WithLanguages` at once so the field empties
  before saving.
  **Verification:** `dotnet build BookTranslator.slnx` green; by hand in the running app: the field saves, reloads,
  and empties when the target language is changed.
  **Done:** checked by hand in an isolated instance (`BOOKTRANSLATOR_DATA` and a projects root in the scratchpad,
  `fakeModel`, port 5199; the user's own data was not touched): a trial saved `translatedTitle` in `project.json`
  and the field showed it; changing "To" emptied the field at once; a typed title was saved; the full run wrote
  `de - Der Hobbit (The Hobbit).epub/.md` with `dc:title`, `dc:creator` and `dc:language`; after editing the title and
  "Rebuild" the old files were gone, `:` and `?` were dropped from the file name only, and the download links (spaces,
  brackets, accents) returned 200. Beyond the spec: the tab follows a title proposed by a job while it is open (only
  when the field was not edited), so a later Save cannot overwrite it with a stale blank.

- [x] **9. Rules overview and full suite.** Regenerate the overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`);
  `.doc/plans-issues.md`: mark "Translated title next to the original one" as done by this feature.
  **Verification:** `dotnet test BookTranslator.slnx` green including the `Meta` scenarios; the overview lists the
  five new rules as covered.
  **Done:** the overview was regenerated after each task that added a rule (the `Meta` scenario fails otherwise), and
  once more at the end.

- [ ] **10. Manual check (with the user).** In the running app: a short book end to end with the fake model
  (`"fakeModel": true`), then a trial with Qwen (title proposed); edit the title and rebuild (old files gone); add the
  EPUB to Calibre (title, author, language shown, sits next to the original under the same author) and open it in
  FBReader.
  **Verification:** the user confirms each point; findings go to `review.md` in Phase 4.
  **Progress (2026-12-06):** confirmed by the user: the Qwen trial proposes a title; the EPUB in Calibre (title,
  author, language) and FBReader. Still open: edit the title and rebuild (old files gone) in the user's own app
  (checked by Claude in an isolated instance in task 8, not yet by the user). Found: a
  long output path (264 > 260) makes Windows hand Calibre an 8.3 alias, which Calibre refuses; logged in
  `.doc/plans-issues.md` ("Output EPUB cannot be opened in Calibre ...") for a separate `bug/output-name-path-length`
  branch. Findings in `review.md`, "Task 10 manual check".

## Follow-ups from `review.md` and `test-quality.md` (Phase 2, 2026-12-06)

All findings accepted (F1–F5, T1–T14; F6–F8 are information only and get no task). Task 10, the manual check, runs
after task 21. Rule descriptions stay as approved, except where task 20 asks the user.

- [x] **11. One step for the written output's name (T14).** Replace `the output file name is {}` (`RunSteps`) with
  `the output EPUB is named {}`, reading the last written `OutputFiles` from `RunContext` (set by `the book is
  translated` and by `the output is rebuilt`), so the Output and the Translation scenarios share one phrase and it no
  longer looks like `the output name is {}` (the result of `OutputName.Stem`). Update the two `Translation.Title`
  scenarios that use the old phrase.
  Rule: `Translation.Title` (existing scenarios) · Feature: `Translation.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Translation"` and
  `--filter "Description=Output"` green, counts not 0; the old phrase is gone from the step code.
  **Done:** `RunContext.LastOutput` is set by `the book is translated` and `the output is rebuilt`; the step
  `the output EPUB is named {}` lives in `OutputSteps`. 33 Translation and 22 Output scenarios green.

- [x] **12. Blank EPUB title falls back to the file stem (F1).** `BookReader.ReadEpub`: a `dc:title` that is empty
  after trimming falls back to the source file stem, like a missing one (and like the PDF reader). Scenario under
  `Output.Metadata`: a source EPUB titled `""` → `dc:title` "Könyv" (the default translated title), the Markdown
  heading "Könyv", the output EPUB named `"hu - Könyv (book)"`.
  Rule: `Output.Metadata` · Feature: `Output.feature`.
  **Verification:** the new scenario is red before the `BookReader` change and green after;
  `--filter "Description=Output"` green, count not 0.
  **Done:** the scenario as written in this task passes before the change (the default translated title "Könyv"
  hides the blank original, and `OutputName` already falls back for the name), so it could not be red. Wrote it with
  `the project has no translated title` instead: `dc:title` "book", heading "book", EPUB named `"hu - book"`. Red
  before (`dc:title` was `""`), green after.

- [x] **13. Spec §3 sentence on equal titles (F4).** `spec.md` §3 "Names": an equal translated title gives
  `<code> - <translated>` without brackets (as the approved example `"  dune "` → `"hu - dune"` and the code do).
  **Verification:** §3 and the `Output.FileName` examples agree; no code change.
  **Done:** §3 "Names" now gives both cases; the `"  dune "` / `"Dune"` → `hu - dune` example is quoted in it.

- [x] **14. `Output.FileName` examples (T1, T2).** The whole-word cut asserts the exact name (`"hu - "` + 24 ×
  `alpha`, 148 characters) with the existing `the output name is {}`, and the step `ends with a whole word of the
  title` is deleted. New Outline rows: translated `"   "` → `"hu - The Hobbit"`; translated `"A   hobbit"` →
  `"hu - A hobbit (The Hobbit)"`. New scenario: a source EPUB titled `"???"` with the translated title "A hobbit",
  rebuilt → the output EPUB is named `"hu - A hobbit (book)"` (original empty after cleaning → file stem).
  Rule: `Output.FileName` · Feature: `Output.feature`.
  **Verification:** `--filter "Description=Output"` green, count not 0; the cut scenario goes red if `Cut` keeps one
  word less (checked once by hand, then reverted).
  **Done:** 26 Output scenarios green. Mutation check: `Cut` cutting at the space before the last word turned
  exactly the whole-word scenario red; reverted (`git diff` on `OutputName.cs` empty). The step `the output name has
  at most … ends with a whole word` is deleted. The new scenario for the `"???"` original sits under `Output.FileName`
  and uses `the output EPUB is named`.

- [x] **15. `Output.Metadata` examples (T3, T4, T5).** The PDF scenario uses the author `"Le Guin, Ursula K."` and
  expects exactly that one author. New scenario: translated title `"Kard & toll: miért?"`, source author
  `"Smith & Jones"` → `dc:title` `"Kard & toll: miért?"`, authors `"Smith & Jones"`, EPUB named
  `"hu - Kard & toll miért (The Hobbit)"`. The first scenario also checks the navigation title (new phrase
  `the EPUB navigation title is {}`: no step reads the `nav` yet). New scenario: source authors `"  Neil Gaiman  "`,
  `""` → authors `"Neil Gaiman"`.
  Rule: `Output.Metadata` · Feature: `Output.feature`.
  **Verification:** `--filter "Description=Output"` green, count not 0; the PDF scenario goes red if the reader
  splits on `,` (checked once by hand, then reverted).
  **Done:** 28 Output scenarios green. Mutation check: the PDF reader taking `Split(',')[0]` made the PDF scenario red
  (`"Le Guin"` instead of `"Le Guin, Ursula K."`); reverted, only the task 12 change is left in `BookReader.cs`. The
  `&` scenario sits under `Output.Metadata` and also asserts the file name; the ampersand survives in the name
  because only `Path.GetInvalidFileNameChars()` are removed (`:` and `?` go).

- [x] **16. `Output.Cleanup` examples (T6, T7).** New scenario: the output folder holds
  `"hu - A hobbit (The Hobbit).epub"`, `"hu - A hobbit (The Hobbit).md"`; the translated title becomes
  `"A Hobbit"`; rebuild → exactly `"hu - A Hobbit (The Hobbit).epub"`, `"hu - A Hobbit (The Hobbit).md"`, nothing
  reported as not deleted. New scenario: the folder holds `"old.EPUB"` → it is removed. The step
  `the file {} in the output folder is open in another program` gets a summary saying it relies on Windows file
  sharing.
  Rule: `Output.Cleanup` · Feature: `Output.feature`.
  **Verification:** `--filter "Description=Output"` green, count not 0; the case-only scenario goes red with an
  ordinal (case-sensitive) comparison in `DeleteOthers` (checked once by hand, then reverted).
  **Done:** 30 Output scenarios green; the open-file step has its summary. **The case-only mutation check could not
  be met:** with `StringComparer.Ordinal` in `DeleteOthers` the suite stays green, and it cannot go red, because the
  written files always carry the new casing on disk (`AtomicFile` moves over the old file, `EpubWriter` deletes
  before it creates), so the enumerated name equals the written one. The scenario stays as a behaviour check (exact
  new casing, nothing deleted, nothing reported). The `OrdinalIgnoreCase` in `DeleteOthers` is a safeguard for a
  writer that keeps the old casing; no scenario can reach it today. For the upper-case extension scenario the
  check worked: an ordinal `.epub` comparison turned it red; reverted (`ChunkedBook.cs` unchanged).

- [x] **17. `Translation.TitleLanguage` example (T8).** Outline row `| "German" | "Hungarian" | (null) |` (only the
  source language changes).
  Rule: `Translation.TitleLanguage` · Feature: `Translation.feature`.
  **Verification:** `--filter "Description=Translation"` green, count not 0; the row goes red if `WithLanguages`
  compares only `To` (checked once by hand, then reverted).
  **Done:** 34 Translation scenarios green. Mutation check: `same = SameLanguage(To, to)` turned exactly the new
  row red; reverted (`TranslationProject.cs` unchanged).

- [x] **18. `Translation.Title` answer examples (T9, T10, T11, T13).** Length Outline: two rows with a source title
  of 20 characters (limit 60): 60 characters accepted, 61 dropped; columns aligned. Quote Outline: rows for `“…”` and
  `»…«`. New phrase `the model translates the title as {}` (same step code as `the first model response is {}`;
  states the behaviour instead of the request order) used by the title scenarios. The failed-request scenario uses a
  new step `the title request fails with {}` that enqueues `RetryPolicy.Attempts` failures, so it does not depend on
  the attempt count.
  Rule: `Translation.Title` · Feature: `Translation.feature`.
  **Verification:** `--filter "Description=Translation"` green, count not 0; the 61-character row goes red with a
  fixed limit of 30 (checked once by hand, then reverted).
  **Done:** 38 Translation scenarios green. The length Outline got a `title` column (rows: "Dune" 30/31/40 and a
  20-character title with 60/61). Mutation check: `limit = MinimumLimit` turned the 60-character row red; reverted
  (`TitleAnswer.cs` unchanged). The step `the first {int} model requests fail with {}` is replaced by `the title
  request fails with {}` (no other scenario used it). `the model translates the title as {}` is a second attribute on
  the step method of `the first model response is {}`, which the retranslation scenarios keep using.

- [x] **19. `Translation.Title` behaviour gaps (T12, F2, F3).** New scenarios:
  - chunk 1 already translated, no title, a book of 2 chunks → the title is asked before chunk 2, saved, and the
    model was asked 2 times;
  - the project's translated title is `"   "` → the title is asked;
  - the title request carries the book title and the target language (new phrase
    `the title request asks for {} in {}`: no step reads the title request yet);
  - re-translating chunk 1 of a project without a title → the model was asked 1 time, the saved title stays `(null)`
    (F2);
  - the plan's project has no title but `project.json` already holds `"A hobbit"` (new phrase
    `the project file already holds the translated title {}`) → the title is not asked, the output EPUB is named
    `"hu - A hobbit (Book)"` (F3).
  Rule: `Translation.Title` · Feature: `Translation.feature`.
  **Verification:** `--filter "Description=Translation"` green, count not 0; `--filter "Description=Run"` green.
  **Done:** 43 Translation and 21 Run scenarios green. All five scenarios describe behaviour the code already has, so
  none was red first; checked that the F3 scenario has teeth: with `WithSavedTitle` disabled it went red (and only
  it); reverted (`TranslationRun.cs` unchanged). New steps: `the project file already holds the translated title {}`
  (`TitleSteps`) and `the title request asks for {} in {}` (`RunSteps`: the title is the text to translate of the
  first request, the language is somewhere in its prompt).

- [x] **20. Title retries are counted (F5).** `ProposeTitleAsync` passes the same retry counter as the chunks, so
  title retries appear in `RunResult.Retries` and the manifest. Scenario: the title request fails once, then
  answers → the run counts 1 retry (new phrase `the run counts {int} retries`: no step reads the run's retry count).
  **Open question for the user before the scenario is written:** the rule descriptions say nothing about counting
  retries. Proposal: add "Retries of the title request are counted with the chunks' retries." to
  `Translation.Title`, or put the scenario under `Translation.Retry`. Stop and ask at this task.
  Rule: `Translation.Title` or `Translation.Retry` (user's choice) · Feature: `Translation.feature`.
  **Verification:** `dotnet test BookTranslator.slnx` green; the scenario is red before the counter change.
  **Done:** the user chose the first option (2026-12-06): the sentence "Retries of the title request are counted
  with the chunks' retries." is appended to the `Translation.Title` description. The scenario "A retry of the title
  request is counted in the run" was red before the change (0 instead of 1 retry) and is green after it.
  `ProposeTitleAsync` takes the same `onRetry` as `TranslateAsync`. New steps: `the title request fails once with {}`
  (not in the task text: `the title request fails with {}` always enqueues all attempts, and `RetrySteps` has its
  own fake client) and `the run counts {int} retry/retries`. The overview was stale after this task, as expected; it
  is regenerated in task 21.

- [x] **21. Rules overview and full suite.** Regenerate the overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  **Verification:** `dotnet build BookTranslator.slnx` with no warnings; `dotnet test BookTranslator.slnx` green
  including the `Meta` scenarios.
  **Done:** overview regenerated; `dotnet build BookTranslator.slnx` 0 warnings, 0 errors; `dotnet test
  BookTranslator.slnx` 191 passed, 0 failed.

## Follow-ups from `review.md` round 2 (Phase 2, 2026-12-06)

Accepted: R1, R3. R2 is not taken (optional); R4, R5 are information only. Task 10, the manual check, runs after
task 23.

- [x] **22. Spec text for counted title retries (R1).** `spec.md` §5: the `Translation.Title` description gets the
  sentence approved in task 20, "Retries of the title request are counted with the chunks' retries.", word for word
  as in `Translation.feature`. §3 "Title translation": the bullet "send it through `RetryPolicy` like a chunk" adds
  that its retries are counted in `RunResult.Retries` and the manifest, like the chunks' retries.
  **Verification:** the §5 description equals the `Rule: Translation.Title` description in `Translation.feature`
  (text compare); no code change.
  **Done:** the sentence is in §5 and in the §3 bullet; a text search finds it once in `spec.md` and once in
  `Translation.feature`.

- [x] **23. Wrap the long line in `ProposeTitleAsync` (R3).** `src/BookTranslator.Core/Translation/TranslationRun.cs`:
  break the `retry.ExecuteAsync(...)` call before `(_, _) => onRetry()`, so no line is longer than the surrounding
  code. Formatting only.
  **Verification:** `dotnet build BookTranslator.slnx` 0 warnings, 0 errors; `dotnet test BookTranslator.slnx` green
  (same count as task 21, 191); `git diff` on the file shows whitespace and line-break changes only.
  **Done:** the call is broken before `(_, _) => onRetry()`; build 0 warnings, 0 errors; 191 tests passed. (The file's
  `git diff` against `main` also holds the feature's earlier changes; this task added one line break.)

## Follow-ups from `test-quality.md` round 2 (Phase 2, 2026-12-06)

Accepted: U1, U5. U2, U3, U4 are not taken (optional). Task 10, the manual check, runs after task 26.

- [x] **24. Blank EPUB title with whitespace (U1).** `Output.feature`, rule `Output.Metadata`: turn "A source EPUB
  with a blank title falls back to the file name" into a Scenario Outline with a `title` column and the rows `""` and
  `"   "`; the expected values stay (`dc:title` "book", heading "book", EPUB named `"hu - book"`). No new step phrase.
  Rule: `Output.Metadata` · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0; the
  `"   "` row goes red when `BookReader.ReadEpub` drops the `.Trim()` on the title (checked once by hand, with a
  non-empty `git diff` during the check, then reverted: `git diff` on `BookReader.cs` shows only the task 12 change).
  **Done:** 31 Output scenarios green (the scenario is now an Outline with the rows `""` and `"   "`). **The
  mutation check could not be met:** without the `.Trim()` on the `dc:title` the suite stays green, so the `"   "` row
  cannot go red. Probably the XML loader already drops a whitespace-only text node, so `Value` is `""` before the
  trim (not confirmed separately); the fallback line uses `IsNullOrEmpty`, which then holds. The row stays as a
  behaviour check. `BookReader.cs` restored (`git diff` shows only the task 12 change).

- [x] **25. Clear failure when no output was written (U5).** `OutputSteps`, step `the output EPUB is named {}`:
  assert `context.LastOutput` is not null (AwesomeAssertions, with a reason such as "no output was written") before
  reading the EPUB name. Step code only; no scenario changes.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` and
  `--filter "Description=Translation"` green, counts not 0; checked once by hand that a scenario using the phrase
  without any written output fails with the assertion message instead of a `NullReferenceException`, then reverted.
  **Done:** 31 Output and 44 Translation scenarios green. Checked with a temporary scenario that only says `the output
  EPUB is named "x"`: it failed with "Expected context.LastOutput not to be <null> because no output was written."
  (no `NullReferenceException`); the scenario is removed again (`Output.feature` has no `Tmp` text left).

- [x] **26. Rules overview and full suite.** Regenerate the overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  **Verification:** `dotnet build BookTranslator.slnx` 0 warnings, 0 errors; `dotnet test BookTranslator.slnx` green
  including the `Meta` scenarios (192 expected: task 24 adds one example); `Output.Metadata` in the overview shows
  8 scenarios / 9 examples.
  **Done:** overview regenerated (`Output.Metadata`: 8 scenarios / 9 examples); `dotnet build BookTranslator.slnx` 0
  warnings, 0 errors; `dotnet test BookTranslator.slnx` 192 passed, 0 failed. The first build attempts failed only
  because the running tray app locked `BookTranslator.Core.dll`.
