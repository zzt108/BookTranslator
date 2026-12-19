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

## Notes to check against the page images (PDF viewer page numbers; copies in the scratchpad `books/`)

Wallace, The Attention Revolution (`wallace-attention.pdf`): mark on page → note on page, note text starts with
1: p19 → p194 "William James, The Principles of Psychology"; 13: p51 → p195 "Sutra of the Ten Wheels"; 25: p70 → p195
"This theme is discussed at length"; 37: p79 → p196 "Satipatthana Sutta" (the split line); 49: p97 → p197
"Padmasambhava, Natural Liberation"; 61: p128 → p197 "Stephen LaBerge and Howard Rheingold"; 73: p142 → p198 "Ibid.,
p. 19."; 85: p163 → p199 "Deshung Rinpoche"; 97: p175 → p199 "Buddhaghosa, The Path of Purification, IV, 31"; 109: p181 →
p200 "Samyutta Nikaya IV, 194–95".

Dream Yoga (`dreamyoga.pdf`), chapter = group in order 1..6: chapter 1 note 1: p6 → p14 "Psychotropic drugs"; ch1 note 16:
p12 → p18 "Included later within this book"; ch2 note 4: p19 → p21 "Chakras"; ch3 note 5: p22 → p33 "Lhundrup"; ch3
note 15 (the `14 16 15` order flip): p29 → p34 "Guru yoga"; ch4 note 5 (the label that was missing in the first
measurement): p36 → p42 "Terton"; ch4 note 23: p39 → p44 "Cedrub Gondus"; ch5 note 8: p54 → p58 "Jabo"; ch6 note 1:
p59 → p60 "Manjushri"; ch6 note 9: p60 → p61 "The two accumulations".

## Result of the page image comparison (user, 2026-12-19)

Many of the 20 notes were compared and matched; the user could not check all of them. No mismatch was reported.

**Closed (user, 2026-12-19): two books (Wallace *Attention Revolution*, Dream Yoga) are enough for T12. A third book (Bodhi) was not checked; the library scan (13 books with linked endnotes) and the Suzuki/Bodhi comparison are in `handoff.md`.**

## Wallace, Dreaming Yourself Awake (`wallace-dreaming.pdf`) — an OCR scan WITH endnotes (user correction 2026-12-19)

The first reading of this entry ("no endnote section") was wrong: the book has a `NOTES` section at the end, one list per
chapter under a heading line (`CHAPTER 3· THE PRACTICE OF LUCID DREAMING`, small caps, size 8), labels `1.` `2.` ... at x=30
with the text hanging at x=40. It is an OCR scan (page width 308 pt, glyph noise: `Attentio~`, `2ooo`, `4·` for `4.`).
Today: 13 runs of 1-2 notes, 14 mark groups (OCR-misread digits, e.g. `2008`), all 13 pairs rejected, **0 linked, nothing
written**: safe, but the endnotes are not linked.

Causes found (not fixed):
- **OCR middle dot:** a label `4· In Buddhism` does not match `Label` (digits followed by `.` or a space), so the run of
  chapter 5 ends at note 3. With `[.·]` in `PdfFootnotes.Label` the runs grow (6, 6, 8, 9 notes) and 4 pairs are accepted.
- **That experiment exposed a wrong pairing:** the group of 6 marks of a middle chapter (pages 68-81) took the run of 6
  notes of chapter 1 (83%/83%), because chapter 1's own group (8 marks found, 12% fit) did not fit and was skipped. This is
  the backlog entry "Endnote pairing can take a far run when the group's own run is damaged", now with a second example.
  The experiment was reverted; the order is: bound the skip first, then accept the OCR dot.
- **Mark quality:** OCR-misread digits make groups of 8 marks for 12 notes (67%), under the 80% test.

# Manual check — PR B (B5), prepared 2026-12-19

Schlütter, *How Zen Became Zen*. Copy of the PDF: scratchpad `books/schlutter.pdf` (never the original in
`J:\My Drive\Dharma`). Runner: scratchpad `diag/` (console, `PdfBookReader.Read`); build under test: commit `dbe0d63`.

## Measured (Claude, before the user's part)

| Build | Reader | Read note | `[^n]` in the text |
|---|---|---|---|
| `main` (PR A) | 5 | `0 notes, 0 linked` | 0 |
| branch (PR B) | 6 | `endnotes: 918 notes, 918 linked, 0 pairs rejected` | 1836 (918 marks + 918 note labels) |

Expected from the spec: 9 groups, 918 notes. The paragraph count goes from 871 to 1878 (the notes are paragraphs now).
Other books, read on `main` (v5) and on the branch (v6), whole text hashed (SHA-256 of all paragraphs): identical.

| Book | Paragraphs | Hash | Read note (both builds) |
|---|---|---|---|
| Wallace, Attention Revolution | 803 | `DC62201F5EBF` | endnotes: 122 notes, 122 linked, 2 pairs rejected |
| Dream Yoga | 510 | `5F0FE5EAD712` | endnotes: 92 notes, 92 linked, 0 pairs rejected |
| Magid, Ending the Pursuit of Happiness | 697 | `14DB7133B7F0` | endnotes: 0 notes, 2 pairs rejected |
| De Silva, Beyond Belief | 406 | `0C7B1BA1589A` | no notes |

Seen, not caused by PR B: a paragraph after a mark starts in lower case (`...the climate.[^3] the elite Chan clergy`).
The same lower case is in the text of `main` (`climate.3 the elite`): the book sets the first word of a paragraph in
small caps. Candidate for the backlog, not a finding of this PR.

## Ten notes for the user to compare with the page images

Open `schlutter.pdf` in a PDF viewer. For each row: search for the words of the MARK sentence, check that the little
number after it is the one in the first column, then search for the NOTE words (they are in the notes at the end of
the chapter) and check that the note starts with them.

| n | MARK sentence ends with | NOTE starts with |
|---|---|---|
| 1 | "...that we now associate with it." | "I use here the well-known Japanese term “Zen”" |
| 60 | "...originated with Faru or his followers." | "This is suggested in Foulk and Sharf" |
| 150 | "...ultimately, control." | "Name plaque granting in the Song dynasty" |
| 260 | "...Zhiyi’s tonsure disciples." | "They are Zhixi (d.u.), who took over the Xiuchan si" |
| 380 | "...Yiqing’s primary heir was the Chan master Daokai.”" | "Sengbao zhuan, XZJ 137.256c." |
| 500 | "...propagate Daokai’s way." | "“Suizhou dahongshan diliudai zhuchi huizhao chanshi taming,”" |
| 620 | "...the Chan student Zunpu (d.u)." | "This was Yuwang dayuan Zunpu." |
| 740 | "...his Linjian lu," | "Linjian lu, XZJ 148.296c." |
| 850 | "...dies the great death yet returns to life?”" | "The most famous occurrence of this gongan" |
| 918 | "...sweep out their minds.”" | "See the recorded sayings of Tiantong Rujing" |

n is the book-wide mark number of the translated text; the printed number restarts in each chapter, so look for the
sentence, not for the number.

## Outcome (user)

Ten notes compared with the page images: ok (user, 2026-12-19). B5 closed.
