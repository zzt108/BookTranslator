# Manual check — PDF page numbers by numbering sequence

Date: 2026-12-18. Method: the diagnostic runner (`diag`, scratchpad) on copies of five books, built once against `main`
(a62a3f1, "before") and once against this branch ("after"); the paragraph lists of both runs were dumped and compared
word by word. Nothing in the app was needed: the runner reads the PDFs with `PdfBookReader`. The original files were
never touched (copies in the scratchpad).

| Book | Role | Paragraphs before → after | Numbers removed | Other text changed |
|---|---|---|---|---|
| Wallace, The Attention Revolution | has the problem | 729 → 653 | 153 (expected ~153) | 1 glyph ("�") |
| Magid, Ending the Pursuit of Happiness | has the problem | 697 → 697 | 16 (expected 13+) | none |
| Schlutter, How Zen Became Zen | no leak | 871 → 871 | 0 | none |
| Chan Khoon San, Buddhist Pilgrimage | held-out, has the problem | 329 → 329 | 0 | none |
| De Silva, Beyond Belief | control | 406 → 406 | 0 | none |

## Result

- Wallace ~153 → 0 leaked numbers: as expected. The 7 bare numbers 1–7 left are a list of notes, not page numbers.
- Magid 13 → 0: as expected (15, 43, 53, 69, 87, 103, 121, 133, 147, 163, 173, 175, 179, ... removed, e.g. "countries of
  origin 15 and" is whole again).
- Schlutter and the control: unchanged, no loss.
- Every removed item (apart from one glyph) is a pure number; no word or sentence was lost.

## Finding (not a defect of this feature)

- Buddhist Pilgrimage keeps its 13 number paragraphs. Eleven are list numbers 1–10 and are real; "145" and "152" are
  page numbers on pages next to pages whose text is garbled glyphs (`�`): no neighbour continues the sequence, so the
  number stays (the rule's "isolated number" case, spec §4). Front-matter false sequences (pages 6–8) did not appear.

## Not covered

- The removed numbers were not each compared with the printed page (153 + 16 of them); the check shows that only
  numbers went, not that every one of them was a page number. A verse or list number removed by mistake would look the
  same in this comparison. Reading ten random pages of the two new books was replaced by the word-level comparison
  (no non-number change at all).
