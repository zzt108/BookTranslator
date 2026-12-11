# Todo — Repair follow-ups

Spec: `spec.md` (reviewed in `spec-review.md`, findings accepted into the spec). Branch: `feature/repair-follow-ups`.
Rules: `StringTable.LostColon`, `StringTable.TranslatedViaList`, guard row in `StringTable.SupportingPairing`; all in
`tests/BookTranslator.Specs/Features/StringTable.feature`. Each task ends with a green `dotnet build BookTranslator.slnx`
and `dotnet test BookTranslator.slnx` before it is ticked.

## Setup

- [x] **T1. Version marker.** Create the empty file `.version/pr-<N>` with the number of the draft PR (opened at the end of
  Phase 2; expected 24).
  **Verification:** the file exists, `git status` shows only it as new; build still green.

## Part A — lost colon

- [x] **T2. Token repair in the format (unit level).** Add `RepairTokens` as a default interface method to
  `IStringTableFormat` (returns `(translation, 0)`); override it in `Rdr2StringTableFormat` per spec §3 A (structural
  `~X:~` only, source has no `~X~`, `min(missing, surplus)`, left to right, no restore inside a code, `~foo:~` and `~:~`
  never). First write the `Rule: StringTable.LostColon` block with its 13 unit rows and the new steps `When the tokens of
  {} are repaired against {}` / `Then the repaired answer is {} with {int} repaired` (`LinesArg`, `([\s\S]*)`, modelled on
  the bent-prefix steps), see them red, then implement.
  **Verification:** Rule `StringTable.LostColon`, the 13 unit rows, in `StringTable.feature`: all green; the rest of the
  suite unchanged. Done note: reason for the two new step phrases.

- [x] **T3. Apply the repair in `BatchTranslator.Request`.** After `CloseBentPrefixes` and `Parse`/`Salvage`, run
  `RepairTokens(texts[i], line)` on every non-null line; sum the counts; when above zero add one note per attempt,
  `restored 1 broken token` / `restored n broken tokens`. The rejected-answer hook still gets the answer as it came;
  `CheckLine` and `CheckEdit` stay untouched.
  **Verification:** Rule `StringTable.LostColon`, scenarios 1 (place in batch + note), 2 (two tokens, plural note),
  3 (a string asked alone), 5 (an edit is not repaired: `line 1: structural tokens differ`), in `StringTable.feature`.

- [x] **T4. Supporting-source path and pairing guard.** Add scenario 4 to `StringTable.LostColon` (one-text project, the
  supporting source `"English Translation.xml"` in English, `the model then answers 3 times … "no idea"`, then 1 time
  `"[1] ~sl:1.0~x"`; stored `"[1] ~sl:1.0:~x"` with the `translated via English …` warning) and the guard row
  `"0x1=~sl:1.0:~Hallo"` paired with `"0x1=~sl:1.0~Hello"` → `(null)` in `StringTable.SupportingPairing`.
  **Verification:** Rules `StringTable.LostColon` (scenario 4) and `StringTable.SupportingPairing` (guard row) green; no
  production code change expected (if one is needed, stop and report).

## Part B — translated via list

- [x] **T5. Parse the warning.** Add `LineWarnings.ParseTranslatedVia(string)` (mirror of `TranslatedVia`: language and
  file from the front, no quotes inside; `null` for any other entry, including `English text kept from …` and `source
  text kept (…)`).
  **Verification:** covered by T6's examples 1, 4, 5 (no separate rule); `dotnet build` green. If T6 cannot reach a case,
  add a row there rather than a new test class.

- [x] **T6. Find the lines in Core.** Add record `TranslatedViaLine` and `ILineRepairer.FindTranslatedVia`; implement it in
  `StringTableSource` (walk `StoredBatches` like `FindSuspects`, same layout check, a missing or unreadable batch left
  out, line within `1..texts.Count`, batch and line order). Write the `Rule: StringTable.TranslatedViaList` block and the
  steps `When the lines translated via a supporting source are listed` (captures a refusal like `_checkRefusal`) and
  `Then the lines translated via a supporting source are {}` (`ListArg`, item form `0001_0001 line 2: English, English
  Translation.xml`); the refusal reuses `Then the check is refused with`.
  **Verification:** Rule `StringTable.TranslatedViaList`, all 10 examples (given-up line retranslated, full-run line,
  none, `English text kept`, `source text kept`, hand-saved line, deleted batch, ordering over two batches, line 9 of a
  2-line batch, changed layout refusal). Done note: reason for the new step phrases.

- [x] **T7. `ProjectService`.** Replace `SuspectsAsync` with `CheckLinesAsync` returning `CheckedLines(Suspects,
  TranslatedVia)` from one source load; change `SaveLineAsync` to `(slug, ChunkId chunk, int line, string text)`.
  **Verification:** `dotnet build BookTranslator.slnx` green (the compiler finds every caller; `ReviewTab` is the only
  one and is fixed in T8, so T7 and T8 build together); `dotnet test` green. No rule: this is wiring, covered by T6.

- [x] **T8. Review tab.** In `ReviewTab.razor`: `CheckAsync` loads and, on refusal, clears both lists; the new table
  "Translated via a supporting source (N)" under the suspect table (Chunk button, Line, Language, Source, Translation,
  Edit / Save / Cancel; hidden when empty; no Accept); edit key `(bool Via, ChunkId Chunk, int Line)`; `Edit` and
  `SaveLineAsync` take `(ChunkId, int)`; the "It is still listed" outcome names the table.
  **Verification:** `dotnet build BookTranslator.slnx` green (build the App explicitly: `dotnet test` skips it). Manual
  check in the running app: a project with a stored `translated via` warning shows the table; Edit on a line that is in
  both tables opens only the row clicked; Save removes the line from the list; a changed-layout project shows no stale
  rows. If the manual check cannot be done, say so in the done note.

## Wrap-up

- [x] **T9. User guide.** `docs/user-guide.md`: the new list on the Review tab; replace the sentence "A line it then
  translates leaves the list, and its chunk gets the warning …" in "Why a line is listed"; a chunk Save drops the
  entries; the restored colon in the run notes.
  **Verification:** read the changed sections against `spec.md` §3–§4; no stale statement left (search for `translated
  via` in `docs/`).

- [x] **T10. Backlog.** `.doc/plans-issues.md`: both issues to Done; "Word, Markdown and plain text source files" from
  Ideas to Done (housekeeping, agreed in spec §2).
  **Verification:** the three entries are under Done, none left under Ideas or Open.

- [x] **T11. Rules overview and full run.** Regenerate `.doc/rules-overview.md`
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`),
  then `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx`.
  **Verification:** the overview lists `StringTable.LostColon` and `StringTable.TranslatedViaList` with their scenario
  counts; the `Meta` scenarios are green; the whole suite is green; `git diff --stat` shows only files named in spec §2.

## Review follow-ups (from `review.md`, Phase 4)

Accepted: F1–F4. F5 needs no task. T12–T14 are test or doc only; no production code changes expected (if one is needed,
stop and report).

- [x] **T12. Chunk Save example for the list (F2).** In `Rule: StringTable.TranslatedViaList` add one scenario with the
  existing vocabulary: the setup of example 1 ("translated again via a supporting source"), then `batch 1 is edited to
  "[1] Ez egy teszt.\n[2] my Beta"` (every line of the chunk, as the setup's texts dictate), then
  `the lines translated via a supporting source are (none)`. No new step phrase.
  **Verification:** Rule `StringTable.TranslatedViaList`, the new scenario, green; the rule now has 11 examples (it is
  10 today); regenerate the overview in T15.

- [x] **T13. Rejected answer keeps the lost colon (F3, first claim).** In `Rule: StringTable.LostColon` add one scenario
  built on the `StringTable.RejectedAnswer` steps: texts `"~sl:1.0:~Alpha"`, `"Beta"`; the model answers with a lost
  colon and a broken numbering (for instance `"[1] ~sl:1.0~x"`, missing line 2) on every attempt; then
  `the rejected answers are "0001_0001 attempt 1 of 3: missing 2", …` and `rejected answer 1 was asked … and answered
  "[1] ~sl:1.0~x"`. Pick the exact asked text from the existing scenarios at lines ~352–361. The second claim of F3
  (note on a line that is still refused) stays prose, as the review says.
  **Verification:** Rule `StringTable.LostColon`, the new scenario, green; the saved answer still holds `~sl:1.0~`.

- [x] **T14. Correct the done note (F4).** In the `Done notes` below, replace the last bullet ("`.doc/plans-issues.md`
  also holds an uncommitted "job ETA" entry … left untouched") with: the "job ETA" entry was not written by this
  feature; it went into the repository with `9477b14`.
  **Verification:** the bullet matches `git show 9477b14 --stat` (`.doc/plans-issues.md` is in it).

- [x] **T15. Rules overview and full run.** Regenerate `.doc/rules-overview.md` (command as in T11), then `dotnet build
  BookTranslator.slnx` and `dotnet test BookTranslator.slnx`.
  **Verification:** the overview shows the two new scenarios (`StringTable.TranslatedViaList` 11, `StringTable.LostColon`
  one more); `Meta` green; whole suite green (899 + 2); `git diff --stat` shows only `StringTable.feature`,
  `rules-overview.md` and this feature folder.

- [x] **T16. Manual check of the Review tab (F1) — by the user.** Phase 3 stops here and waits. In the running app:
  a project with a stored `translated via` warning shows the table "Translated via a supporting source (N)"; Edit on a
  line that is in both tables opens only the clicked row; Save removes the line from the list; a changed-layout project
  shows no stale rows. May be combined with the after-merge model check below (German RDR2 project, this branch).
  Build the App first (`dotnet build BookTranslator.slnx`; `dotnet test` skips it). Write the result (or "skipped") as
  a done note.
  **Verification:** the four checks above are noted as seen or skipped, each one.

## After merge (not a task for Phase 3)

Manual check with the real model, spec §5: "Translate open lines again" on the German RDR2 project; the 8 lines with
`~sl:…:~` are translated or fewer stay `English text kept`; the new table lists the translated lines.

## Done notes

- T2: new step phrases `the tokens of {} are repaired against {}` / `the repaired answer is {} with {int} repaired`:
  the unit table has no existing step that calls a format method; modelled on the bent-prefix steps.
- T6: new step phrases `the lines translated via a supporting source are listed` / `… are {}`: no existing step calls
  `FindTranslatedVia`; the refusal reuses `the check is refused with`.
- T4: no production change was needed.
- T8: built (App compiled into the scratchpad, because the running `BookTranslator.exe` locks the normal output) but
  **not checked by hand** in the running app; the Review tab wiring has no automated test.
- `.doc/plans-issues.md` holds a "job ETA" entry that was not written by this feature; it went into the repository with
  `9477b14` (it was uncommitted in the working tree at the time).
- T12: new scenario "A chunk saved as a whole leaves the list"; no new step phrase.
- T13: new scenario "A refused answer is handed over with its lost colon", on the `StringTable.RejectedAnswer` steps;
  no new step phrase.
- T15: overview regenerated, 901 tests green (899 + 2). `dotnet build BookTranslator.slnx` fails only on the App copy step: the user's running `BookTranslator.exe` (pid 56684) locks `BookTranslator.Core.dll`. This round changed no source file under `src/`; the App was compiled green in T8. Rebuild before T16 after closing the app.
- T16: manual check of the Review tab **skipped** by the user (2026-12-11); the table, the per-table edit state and the "still listed" outcome remain untested by hand.
