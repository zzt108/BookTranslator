# Small fixes — tasks

Spec: `spec.md` (approved 2026-12-11, with its rule texts and the run log note of Q2). Branch: `bug/small-fixes`.

Every task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` (add
`-c Release` while the app is running: it holds the Debug DLLs). A task that changes a rule or its scenarios also
regenerates the overview:
`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.

`.version/pr-<N>` is created right after the draft PR is opened and goes in with the commit of task 1.

## Line numbers (F2)

- [x] **1. ASCII digits only.** `NumberedLines.Line()` reads `[0-9]{1,9}` instead of `\d{1,9}`. Rule
  `StringTable.NumberedLines` (`Features/StringTable.feature`): the added sentence of the wording (§5) and the rows
  `[１] A` and `[١] A` → refused "unnumbered line". Rule `StringTable.Salvage`: a not salvaged row with `[２]` at
  line 2.
  **Verification:** the new rows fail before the change and pass after it; the full-width and Arabic digits are in the
  file as characters, not as `\u` text; full suite green; overview regenerated.

  Done: 597 tests green. The salvage row with `[２]` passed already before the change (`Salvage` reads the number with `TryParse`).

## Book check at upload (F1)

- [x] **2. Real test books.** `Steps/ProjectSteps.cs`: the upload steps build a minimal EPUB (fixed entry dates) or PDF
  (`PdfDocumentBuilder`) by extension, holding the content word; other extensions get bytes as today. No production
  code and no feature file changes.
  **Verification:** full suite green; `Projects.Duplicate` still passes (same content, same hash); a short throwaway
  check shows `BookReader.Read` gives one chapter for both the built EPUB and the built PDF.

  Done: 597 tests green. A temporary probe in the step showed `BookReader.Read` gives one chapter for both the built EPUB and PDF; removed. The builders are in `ProjectSteps.cs`, no new file.
- [x] **3. Refuse empty, unreadable and textless books.** `FileProjectStore.ReceiveAsync`: the length check and
  `EnsureBook` (§3). Rule `Projects.Storage` (`Features/Projects.feature`): the added sentence of the wording and the
  examples of §5; one new step, `the book <file> without text is uploaded` (reason: no existing step can build a valid
  zip).
  **Verification:** the new scenarios fail before the change and pass after it; every refusal leaves no project and
  nothing in the temporary place; full suite green; overview regenerated.

  Done: 604 tests green; the 7 new rows failed before the change. New step `the book <file> without text is uploaded`: no existing step can build a valid zip.

## Bent prefixes (F4)

- [x] **4. `NumberedLines.CloseBentPrefixes`.** The pure function of §3 with its token guard. New rule
  `StringTable.BentPrefix` (`Features/StringTable.feature`) with the table of §5 and the two new steps in
  `Steps/StringTableSteps.cs` (reason: no existing step reaches the function).
  **Verification:** all nine rows pass; `Parse` and `Salvage` and their rows are unchanged; full suite green; overview
  regenerated.

  Done: 613 tests green, the nine rows included. `Parse` and `Salvage` unchanged.
- [x] **5. Use it on model answers.** `BatchTranslator.Request` closes the prefixes before `Parse` and `Salvage`; the
  rejected answer keeps the answer as it came; a used answer writes the note `closed n broken prefix(es)`.
  `Features/StringTable.feature`: the translation scenarios of §5 under `StringTable.BentPrefix`; the eleven step lines
  with `[2~y`, `[1~y`, `[1~x` become `[2 y`, `[1 y`, `[1 x`.
  **Verification:** the new scenarios fail before the change and pass after it; the changed scenarios keep their
  expectations; the edit scenario "An edit that loses the bracket of a prefix is refused" is untouched and passes; full
  suite green; overview regenerated.

  Done: 618 tests green; the 5 new scenarios failed before the change, the 11 changed step lines passed before and after. Replaying the 71 saved rejected answers through `CloseBentPrefixes` closes 100 prefixes, as in spec §1; 59 of the answers now parse whole.

## Setup test language (F3)

- [x] **6. Language selector.** `Setup.razor`: `_testLanguage` (default Hungarian), the selector over
  `LanguageCodes.Names` beside "Translate a test sentence to", the result cleared on a change, the selector disabled
  while a test runs. No rule, no scenario.
  **Verification:** build and suite green; in the running app the Setup page shows the selector with Hungarian
  selected, and the selected language reaches `TestTranslationAsync`.

  Done: 618 tests green. Checked on an isolated copy of the app (own mutex, port and data folder): the selector shows with Hungarian selected. The fake model cannot start the engine, so a German test sentence is left to task 8. The same copy refused an empty `.epub` and a broken `.pdf` on the Projects page, and a read-only `BookReader` run over the 8 existing EPUB/PDF sources would refuse none.

## Backlog

- [x] **7. `.doc/plans-issues.md`.** Move to Done, as one-liners: the issues behind F1, F2, F4, the Setup test button
  issue, the "untranslated or repeated lines" issue; remove the translation check entry from "Waiting for a manual
  check". Add the manual check of task 8 there if it is not done by then.
  **Verification:** the diff touches only these entries.

  Done: Five issues and the translation check entry moved; the manual check of task 8 added to "Waiting for a manual check"; the "Favorite languages" idea no longer points to the moved issue.

## Manual check (last)

- [x] **8. Manual check** with the app restarted from the new build (the user runs it):
  - dropping an empty `.epub` and a renamed text file as `.epub` is refused with the message, and no project appears;
  - an EPUB and a PDF that already are projects are reported as duplicates (so real books pass the check), then
    discarded;
  - Setup, "Translate a test sentence to" with German selected gives a German sentence;
  - optional, on the next long string table run: the log shows `closed … broken prefix` notes and no refused answer for
    a plain `[n>`.

  **Verification:** the user confirms each point; the result is noted here.

  Result (user): the Setup test with German (third point) passed; it needs a startable engine. The other points were
  not checked by hand. Related evidence: the notes of tasks 3 and 6.
  Closed on the user's decision with those points unchecked by hand.

## Follow-ups from the test review

From `test-quality.md` (T1–T3; T3 is also `review.md` L2). Scenarios only, under `StringTable.BentPrefix` in
`Features/StringTable.feature`: no production code, no new step, no change to the rule wording. They do not wait for
task 8. The code is already right, so each new scenario passes at once; it is proven by a short temporary mistake in the
code that makes it fail, reverted afterwards (`git diff -- src` is empty at the end).

Not tasked: `review.md` L1 (accepted as is), N1, N2, I1 and `test-quality.md` T4–T6 (optional or no change needed).

- [x] **9. Indented bent prefix (T1).** Rule `StringTable.BentPrefix`: one row in the outline "A bent bracket is closed
  only when it is proven": `"[1] a\n  [2> b"`, 2 lines → `"[1] a\n  [2] b"`, closed `1`.
  **Verification:** with the position computed as `1 + digits.Length` the new row fails and the nine old rows pass; the
  mistake is reverted; full suite green; overview regenerated.

  Done: 619 tests green. With the mistake only the new row failed (`]2> b`), the nine old rows passed.

- [x] **10. No note for a refused answer (T2).** Rule `StringTable.BentPrefix`, one scenario: texts "Alpha", the model
  answers 3 times `"[1> "` → asked 3 times, batch 1 stored as `"[1] Alpha"`, and the exact list of notes holds no
  `closed` note (the exact notes and warning are taken from the run).
  **Verification:** with the note written before `Parse` the scenario fails; the mistake is reverted; full suite green;
  overview regenerated.

  Done: 620 tests green. The notes are the two `retry n (empty text for 1)` lines. With the mistake the scenario failed on three extra `closed 1 broken prefix` notes.

- [x] **11. A stored batch is never repaired (T3).** Rule `StringTable.BentPrefix`, one scenario: a stored batch holding
  `[2~y` is not repaired, so it is skipped as edited outside the app and its strings keep their source text.
  **Verification:** with `CloseBentPrefixes` also applied to the stored text before `Parse` the scenario fails; the
  mistake is reverted; full suite green; overview regenerated.

  Done: 621 tests green. With the mistake the output held `x`, `y` instead of the source texts. `src` has no diff.
