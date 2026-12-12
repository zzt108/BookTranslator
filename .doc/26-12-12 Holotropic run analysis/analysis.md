# "The Holotropic Mind" — book run analysis (2026-12-12)

Backlog entry: "Analyze a book translation run for defects". Read-only analysis; no code changed.

## Verdict

No lost text found. The main defect is in the PDF reading, not in the model: a paragraph that runs over a page end
becomes two paragraphs, and a chunk can be cut between the halves, so one sentence is translated in two requests.

## Data

- Run of 2026-12-11, 20:31:21–22:25:35 (`app-20261211.log`, deleted by log retention about 2026-12-25).
- Chunk comparison on `holotropic-task7-copy` (122/122). 120 chunks come from the 12-11 run; the last two were
  translated on 2026-12-12 with the `Run.BadAnswer` fix.
- Source chunks rebuilt with `BookSource.Load` on the current code.
- Model `qwen36-35b-a3b-q6k`, temperature 0.3, thinking off, no glossary, English → Hungarian.

## The run

| What | Value |
|---|---|
| Chunks saved | 120 of 122 (0001_0001 … 0015_0007) |
| Time per chunk (file times) | median 58 s, p90 65 s, max 77 s; no stalls |
| Retries | 2, both on 0016_0001 (answer cut off at the length limit), then the job failed |
| Fixed since | PR #28 (`Run.BadAnswer`) |

Log lines:

```
20:31:21 Sleep blocked: Translating The Holotropic Mind -- Stanislaw Grof -- 2011
22:24:01 the-holotropic-mind-…-f1 0016_0001: retry 1 (The model's answer was cut off at the length limit.)
22:24:48 the-holotropic-mind-…-f1 0016_0001: retry 2 (The model's answer was cut off at the length limit.)
22:25:35 The job of the-holotropic-mind-…-f1 failed. (ResponseCutOffException)
```

## Completeness checks (122 chunks)

- Translation/source length: 0.93 – 1.20 (median 1.00). No chunk stands out as shortened.
- Sentence count and lost sentence end: nothing flagged.
- Repeated sentences and copied English: only in the notes and bibliography (0015_0005 – 0016_0001), where the
  source repeats itself and book titles stay English.

These are coarse checks: they do not see a dropped word or a wrong meaning. The text was not proofread.

## Findings

### F1 — High: paragraphs and sentences broken at page ends

- `BookReader.ReadPdf` calls `PdfTextToParagraphs` per page and appends the results, so a page end always ends a
  paragraph.
- 167 of 779 source paragraphs end without closing punctuation, 146 start with a lower-case letter (these counts
  include headings and lists, so not all are page breaks).
- 34 of the 121 chunk boundaries cut inside a sentence (26 inside a chapter, 8 at a chapter boundary).
- In the output 88 of 721 paragraphs end mid-sentence.
- At least 8 boundaries read visibly wrong (duplicated words, a new capital mid-sentence, broken grammar):

| Boundary | Output around the cut |
|---|---|
| 0002_0002 / 0002_0003 | `voltak` / `volt olyan időszak` |
| 0004_0003 / 0004_0004 | `bármely célirányos` / `A törekvés` |
| 0005_0002 / 0005_0003 | `Ezt a` / `A fenti narratívát` |
| 0006_0007 / 0006_0008 | `a mi` / `Az elkülönültség` |
| 0007_0005 / 0007_0006 | `illusztrálására` / `Az alábbiakban` |
| 0008_0007 / 0008_0008 | `(A` / `A jelentéseiben` |
| 0009_0008 / 0010_0001 | `mechanikus mozgásait` / `gépeket` |
| 0013_0004 / 0013_0005 | `jó termés biztosítására` / `termés biztosítására` |

```
page n:      "... there were"          -> paragraph A  -> end of chunk k
page n+1:    "times that I felt ..."   -> paragraph B  -> start of chunk k+1
```

Proposal: join the last paragraph of a page with the first of the next when the first does not end a sentence.
It changes the chunk layout, so existing PDF projects would drift. Needs its own feature folder (Phase 1).

### F2 — Low: `Paragraph count` warnings are mostly a symptom of F1

The model often merges the fragments again (721 output paragraphs for 779 source paragraphs), and each merge is a
warning. Backlog entry "`Paragraph count` warns on most chunks of a PDF book": likely cause found; check again after F1.

### F3 — Medium: terms drift (no glossary)

- "non-ordinary states": `rendkívüli tudatállapot` 47×, `nem hétköznapi tudatállapot` 14×, `nem mindennapi
  tudatállapot` 8×, plus rarer forms.
- "spiritual emergency": `spirituális válság` 10×, `vészhelyzet` 5×, `krízis` 1× (some may translate "crisis").
- "Holotropic": `holotrop` / `holotropikus` mixed.

A project glossary covers this without code.

### F4 — Medium: single mistranslations (spot checks, not a full list)

- "The thanatologist Kenneth Ring" → `Kenneth thanatológus, a halálkutató`: the surname is lost.
- "Scatological" (0005_0003 heading) → `szarazsággal`, not a Hungarian word.
- Chapter 2 in the notes: "Wholeness and the Amniotic Universe" → `Egészség és az amniotikus univerzum`
  ("Egészség" = health).
- `Az kaland` (article).

### F5 — Low: PDF leftovers

Headings are merged into the running text (e.g. `Egy új szakasz kezdődik Bármilyen …`), the `OceanofPDF.com`
watermark is in the output, and the only table of contents entry is `Kezdés` (bookmark "Start"; already in the
backlog under "Table of contents for a PDF without useful bookmarks").
