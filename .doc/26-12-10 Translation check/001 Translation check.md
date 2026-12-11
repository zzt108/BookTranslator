# Translation check

## Request (user, 2026-12-10)

> hogyan lehetne ezeket ujraforditani egyszerre? automatikusan vagy batch?
> (How could these be translated again in one go? Automatically or as a batch?)

> biztos nem fogok ps scripteket maganyosan futtatni. irhatunk a forditas ellenorzesre program funkciot?
> (I will certainly not run PowerShell scripts one by one. Can we write a program feature that checks the translation?)

## Evidence

RDR2 `german-translation` run, 1407 stored chunks, measured on 2026-12-10. All of these pass the numbering check and
the token check, so they are stored without a warning:

| Defect | Measured |
|---|---|
| A line is the German source, unchanged (4+ words) | 770 lines; 682 of them end like a sentence (559 dialogue, 123 other) |
| ... the other 88 | mostly place names and labels (`Shady Belle, Bayou Nwa, LE`), 13 dialogue song lines or fragments |
| The source is repeated in front of the translation (`<German> -> <Hungarian>`) | 58 lines with a source of 3+ words, 10 chunks (20 in chunk 135) |
| One sentence stands for many sources (`Ich hab' dich nicht gefragt.`) | 22 lines, chunk 1093 |

Translating a bad chunk again works: chunks 186 and 433, sent to the engine again, came back with no German line.

## Decisions (user, 2026-12-10)

- **D1.** Only the suspect lines are asked again, one by one. Good lines, hand edits included, are not touched.
- **D2.** Both ways: automatically during a run, and for stored chunks with a check button and a fix button on the
  Review tab.
- **D3.** Untranslated means: the same as the source, 4 or more words, and the source ends like a sentence.
- **D4.** Example Mapping: yes.

## Decisions after the spec review (user, 2026-12-11)

- **D5.** All findings of `spec-review.md` are taken over. S4 option (b): a line that equals its source and already
  kept its source text after a failed fix is listed as `kept before`, and `Fix flagged lines` skips it.
- **D6.** The reason for a line left as its source is called `unchanged`, not `untranslated` (S12).

## Decisions after the second spec review (user, 2026-12-11)

- **D7.** All round 2 findings of `spec-review.md` (T1–T9) are taken over. T1 option (a): a line that is repeated again
  after a fix stays on the list and is not marked. T2: `kept before` covers source text kept with a warning in a run
  or a fix, and the rule `StringTable.StoredCheck` says so.

## Decisions during the manual check (user, 2026-12-11)

> how may I unflag lines?

- **D8.** A suspect line can be accepted on the Review tab and taken back (`Accept` / `Undo`). Acceptances are stored in
  `accepted.json` of the project as source text → accepted translation, so a changed translation is suspect again.
  An accepted line stays on the list, marked `accepted`, and `Fix flagged lines` skips it. Example Mapping: yes.
- **D9.** The label `kept before` is unclear. What the user reads is `translation failed`: on the list, in the summary
  and in the rule wording. The code name `KeptBefore` stays.
- **D10.** The check compares source and translation with every run of whitespace as one plain space. Evidence: 4516
  of the 49365 stored source lines hold a no-break space (U+00A0, often before `...`); the model answers with a plain
  space, so a line left in German was not equal to its source. With spaces made equal, the stored chunks hold 86
  `unchanged` lines instead of 44, and 8 `source echoed` lines instead of 0. Lines whose quotation marks were swapped
  do not translate reliably either (`»…«` 2 of 3, `"…"`, `'…'` and `\"…\"` 0 of 3), so no such swap is made.

## Decision on names (user, 2026-12-11)

> flagged lines is a bad, inconsistent name

- **D11.** The button `Fix flagged lines` is called `Translate open lines again`. A suspect line is open when it is
  neither marked `translation failed` nor `accepted`, and the summary starts its counts with the open ones:
  `(0 open, 40 translation failed, 4 accepted)`. Older text in this file and in `spec-review.md` keeps the old name.

## Decisions on the manual check, second round (user, 2026-12-11)

> The check and fix buttons do not give enough feedback after a click. I keep pressing them like a deaf person a bell.
> (translated) I fixed line 38 of 0001_0115 by hand and saved it, but the check lists it again; the chunk button shows
> some other text.

Found: `0001_0115.txt` was not written; the chunk opened below the window, from line 1.

- **D12.** A listed line is edited in its row (`Edit`, then `Save` or `Cancel`). Only that line changes; the warnings of
  the other lines stay. The list is checked again after a save.
- **D13.** Every action of the check says what it is doing next to its buttons: checking, saving, the progress and the
  outcome of the translation, and when the list was checked. An error stays visible wherever the tab is scrolled.
- **D14.** A chunk button of the list brings the opened chunk into view.
