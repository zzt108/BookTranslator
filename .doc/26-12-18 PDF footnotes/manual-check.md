# Manual check — T11 (mid-way, footnote fix only)

**What and why.** We check that the new PDF reader keeps a sentence whole across a page end, moves the footnotes to the
end of the chapter and turns the marks into `[^n]`, on two real books. Generated test PDFs cannot show how the layout
analysis behaves on real (scanned/OCR) pages, nor whether the thresholds are right.

## Setup

- App build: `src\BookTranslator.App\bin\Debug\net10.0-windows\BookTranslator.exe` (built from `6df85f7`, 0 warnings).
- Test books (copies, never the originals), both in `Documents\BookTranslator\`:
  - `antwort-auf-hiob-pdf-reading` (title "TEST antwort auf hiob PDF reading", German)
  - `turning-point-pdf-reading` (title "TEST turning point PDF reading", English)
- Queue is empty and not paused (`%LOCALAPPDATA%\BookTranslator\queue.json`); nothing translates in this check.
- Do NOT reuse: the existing `source.md` of both books is from the OLD reader (Hiob 2026-12-18 06:27, Turning Point
  2026-12-17 15:20). Only a `source.md` newer than the Save press counts.

## Steps (user)

1. Start the app (`BookTranslator.exe`). Expect the tray icon and the browser page. Something else → stop, tell me.
2. Open the book **TEST antwort auf hiob PDF reading**, tab **Source**. Press **Save** (reads the book again). Wait until
   the text/statistics below the button show. Error or empty → stop, tell me.
3. Open the book **TEST turning point PDF reading**, tab **Source**, press **Save**, wait the same way. This one is
   slow (43 MB); note roughly how long it takes (M5).
4. Tell me "ran". Do not press anything else, do not start a translation.

## What I check afterwards (me, from `source.md` and `logs\app-YYYYMMDD.log`)

| Id | Book | Expected |
|---|---|---|
| M1 | Hiob | PDF p20 (book p18) and p22: sentence over the page end whole; notes 1–3 at the chapter end; 2 and 3 linked, 1 unlinked (OCR mark) |
| M2 | Turning Point p40 | `holistic,[^n] and`; YIN/YANG table stays text; header `CRISIS AND TRANSFORMATION` and `38` gone |
| M3 | both | chapter split and TOC — NOT in this check (headings come with T12–T13) |
| M4 | both | count of page ends still cut by a footnote: 0 |
| M5 | both | reading time from the log timestamps |

The log line `PDF footnotes: …` does not exist yet (T15), so M4 is counted from `source.md`.

## Clean up

Nothing to restore. Test books stay (they are the standing PDF test copies). Close the app when done.

## Outcome

Run 2026-12-18, build `6df85f7`. `source.md` written 10:16:15 (Hiob) and 10:17:05 (Turning Point). **T11 stays open.**

| Id | Result | Evidence |
|---|---|---|
| M1 | **FAIL** | Hiob: 143 note definitions, only 33 body marks (176 `[^n]` tokens - 143). `[^1]` and `[^2]` (`Hiob 39, 34 f.`) are defined at chapter 1's end, but neither appears in the body; expected note 2 and 3 linked. Page-end sentences of p20/p22 not yet compared by hand. |
| M2 | **FAIL** | Turning Point p40: the yin/yang table and its footnote are interleaved into one line (`SYNTHESIZING ANALYTIC of * reality The term in terms "holistic," of integrated ...`); the `*` mark stays unlinked and the footnote text is not detached. Header `CRISIS AND TRANSFORMATION` and `38` are gone (OK). TP overall: 32 notes, 31 body marks. |
| M3 | not in this check | headings/chapters come with T12-T13 |
| M4 | not countable | the log has no `PDF footnotes` line (T15); a count of paragraphs not ending in sentence punctuation (Hiob 92, TP 164) includes headings and quotes, so it proves nothing |
| M5 | not measurable | the log has no PDF reading lines; only the `source.md` times above |

Findings:
1. Docstrum merges a text block and a side/table block into one line on TP p40, so the footnote line is not recognised.
2. Hiob links 33 of 143 notes; OCR marks are probably not raised digits at the thresholds (`MarkRise`, `MarkSizeRatio`).

## Run 2 — 2026-12-18, build `646e40f`

`source.md` written 10:40:29 (Hiob) and 10:40:49 (Turning Point), both after the Save.

| Id | Result | Evidence |
|---|---|---|
| M1 | **PASS** | Hiob: 143 notes, 57 linked (was 33). `novit[^1]` (p10), `wieder[^2].»` and `Zweifelsgedanken[^10],` (p22, the flat OCR mark) are linked; the p20 and p22 sentences over the page end are whole. The numbers run through the book, so printed note 3 is `[^10]`. |
| M2 | **PASS** | Turning Point p40: `synthesizing, holistic,[^1] and nonlinear`; 41 notes, 40 linked (was 31 of 32). `CRISIS AND TRANSFORMATION` header and `38` gone. |
| M3 | not in this check | headings and chapters: T12-T13 |
| M4 | not countable | no `PDF footnotes` log line until T15; to be counted in T18 |
| M5 | cheap | reading adds about 0.3 s per book (diagnostic: Hiob 2.2 to 2.5 s, TP 5.4 to 5.6 s); full measure in T18 |

Open observation for T12: a chapter title printed over 3 lines (`CRISIS` / `AND` / `TRANSFORMATION`) is now 3 one-word paragraphs.

## Run 3 — T18, guided final check (build `43d7eca`)

Proves, on the two real books, the whole feature: footnotes (M1, M2 again), chapters and TOC from headings (M3), no
page end cut by a footnote (M4), reading time (M5), and the new label on the Source tab.

Setup: same test books as before (`antwort-auf-hiob-pdf-reading`, `turning-point-pdf-reading`), queue empty and not
paused, app not running. Old `source.md` (from run 2): Hiob 10:40:29, Turning Point 10:40:49; only a newer one counts.

Steps (user): 1. start the app; 2. Hiob, tab **Source**: read the label "PDF pages per chapter (no headings)", hover
for the tooltip, press **Save**, wait for the text; 3. same for Turning Point (note the time); 4. say "ran". No
translation is started (the `PDF footnotes: ...` log line appears only at the end of a translation run, so it is
checked by a log search only if a run exists; otherwise it stays unchecked by design).

What I check afterwards: chapters and headings vs the printed contents, notes linked per book, page ends cut by a
footnote, reading time from the diagnostic and the log.

### Outcome

Hiob saved in the app (`source.md` 12:42:26); Turning Point was NOT saved in the app (still 10:40:49, the app was
closed). Both books were read with the same code through the diagnostic tool (scratchpad `diag`, mode `chapters`), so
the results below are the reader's, not the app's UI.

| Id | Result | Evidence |
|---|---|---|
| Label | not seen | the Source tab label was not reported; check when the app is open again |
| M1/M2 | **PASS** (unchanged) | Hiob 143 notes / 57 linked (`source.md`); TP 41 / 40 (`readNote 'PDF footnotes: 41 notes, 40 linked'`) |
| M3 Hiob | **PASS** | 2 chapters (title block 2 paragraphs, body 557); TOC from the PDF bookmarks: Cover, Titelblatt, Lectori benevolo, Antwort auf Hiob with I..XX, Nachwort, Bibliographie, Bibelstellen, Index: matches the printed contents |
| M3 TP | **FAIL (TOC)** | 5 chapters (front matter + parts I-IV, first chapter starts `CRISIS AND TRANSFORMATION`) but the TOC has 89 entries, most junk at level 4: `YIN`, `EARTH`, `MOON`, `Q175.C246`, `ISBN 0-553-01480-3`, `■J`, `0 .T` (table words and front-matter lines read as headings). Part III title garbled: `Ill Thought The Influence of Cartesian-Newtonian`. |
| M4 | not countable | log line is written only at the end of a translation run; read note via diagnostic: `PDF footnotes: 41 notes, 40 linked` |
| M5 | **OK** | TP read 5.0 s, Hiob about 2.5 s (earlier diagnostic) |

Finding: heading detection by size accepts too many short body-size or table lines in TP (level-4 "body-size heading"
lines, spec 3.5), so the TOC is noisy. T18 stays open.

### Run 3b — Turning Point re-run (build with `96bde56`)

User pressed **Save** in the app: `source.md` 13:47:19 (newer than the old 10:40:49), 5 chapters. TOC read with the
diagnostic (same code): 34 entries (was 89). Note `PDF footnotes: 41 notes, 40 linked`, read time 6.2 s.

| Id | Result | Evidence |
|---|---|---|
| Label | not reported | the user did not say what the Source tab label showed |
| M3 TP | **PASS with known leftovers** | all 12 chapters and the 4 parts are in the TOC at levels 1-2 (`12 -The Passage…` is level 3); table words, ISBN and `■J` junk are gone. Left: 7 cover/title/back-cover lines, `cl^ tL> i`, `P-`, `— Lewis Thomas, President,`, `II` (OCR glyph junk) - logged in `plans-issues.md` |
| M5 | OK | 6.2 s |
