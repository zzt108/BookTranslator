# Manual check — PR A (T12), run 2026-12-19

Copies of the books in the scratchpad (`books/`), never the originals. Runner: scratchpad `diag/` (console, reads a
PDF through `PdfBookReader.Read`) plus the `Explicit` test `Units/TmpEndnoteDiag.cs` (internal runs and groups;
temporary, not committed). Build under test: commit `c02a80a`.

## Results (build `c02a80a`)

| Book | Expected | Found | Verdict |
|---|---|---|---|
| Wallace, The Attention Revolution (`b5`) | 1 group of 122 marks, 1 run of 122 notes, 122 linked | group of 122 marks found (pages 18-188); the notes run stops at note 37; 4 pairs rejected (e.g. 100%/24%) → 0 linked | **finding F1** |
| Dream Yoga | 6 groups (16, 7, 23, 23, 14, 9), 92 notes linked | 6 groups with exactly these sizes; 8 runs; 39 notes linked (7, 23, 9); the 16-mark group meets a run of 6; groups of 23 (2nd) and 14 find no fitting run; 3 pairs rejected | **finding F2** |
| Magid, Ending the Pursuit of Happiness | unchanged (no endnotes) | 0 linked, 2 pairs rejected (0%/0%, 17%/100%): nothing written, only the read note grows | ok (control) |
| Schlütter | unchanged (marks are superior figures: PR B) | no endnote text in the read note, 0 notes | ok (control) |
| Beyond Belief | unchanged | no endnote text in the read note, 0 notes | ok (control) |

## F1 — Wallace: a line on the baseline of a label line ends the run (note 37, page 196)

Layout lines of page 196: `37 Satipatthana¯..` (x=63, baseline 254.9) and `Sutta.` (x=133.6, same baseline 254.9, 6
characters). The second piece is the rest of the same printed line (an accent glyph split it). The note extent rule sees
a line that is not at the continuation edge before note 38, so the run ends at note 37 (37 notes of 122); the group of
122 marks then fits no run (100%/24%). Proposal: a line on the same baseline as the previous line of a note (within the
column rejoin tolerance, 0.3 pitch) and to its right belongs to that line's row: it joins the note's text, and is no
run end. The stray one-glyph rule (T5) is the special case of this.

**Fixed (T13):** the row piece rule; Wallace after the fix: 122 notes, 122 linked, 2 pairs rejected (the numbered lists,
11%/11% and 100%/11%). Ten notes read against their marks (1, 13, 25, 37, 49, 61, 73, 85, 97, 109): right text, right mark.
The controls are unchanged.

## F2 — Dream Yoga: 39 of 92 notes linked (fixed, T14)

Cause: the notes of this book have several paragraphs; a new paragraph starts with a 15 pt first-line indent. The run ended
at the first such line (it is not at the continuation edge), so the runs of chapters 1, 2 and 4 were cut after 6, 1 and 3
notes. Second cause: a full-width line with an indent has equal margins and looked centred. After the fix: 6 groups
(16, 7, 23, 23, 14, 9) paired with 6 runs of the same sizes: **92 notes, 92 linked, 0 pairs rejected**. Ten notes read
against their marks (1, 10, 19, 28, 37, 46, 55, 64, 73, 82): right text, right mark.

### Weakness seen on the way (not fixed)

While the first run was still cut (6 notes instead of 16), the group of 16 marks skipped it and took the run of 14 notes
two chapters later (fit 88%/100%): a **wrong pairing**, because the pairing looks at the numbers only. It is the price of
"a run that does not fit is skipped, not used up". Only a run damaged by another bug exposes it; logged in the backlog.

## Status

Wallace (The Attention Revolution): 122/122. Dream Yoga: 92/92. Controls (Magid, Schlütter, Beyond Belief): unchanged.
Another Wallace PDF (Dreaming Yourself Awake): 0 notes, 13 pairs rejected (two at 100%/100%, i.e. the size-5 rule or
numbered lists), not yet looked at: the "one more book with endnotes" is still to be chosen. T12 stays open until the
user has compared ten notes per book with the page images.
