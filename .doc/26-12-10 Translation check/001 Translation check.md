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
