# Manual check — PDF reading

Status: **passed** (2026-12-13).

## Test data

Copies in `C:\Users\zzt\OneDrive\Documents\BookTranslator\` (originals untouched). `queue.json` was empty and not
paused.

| Project title | Folder | What it is |
|---|---|---|
| TEST holotropic PDF reading old | `holotropic-pdf-reading-old` | copy of the Holotropic project with its old `run.json` (no `pdfReader`), 120 chunks |
| TEST turning point PDF reading | `turning-point-pdf-reading` | copy of the Turning Point project, no run |
| TEST antwort auf hiob PDF reading | `antwort-auf-hiob-pdf-reading` | new project from the PDF (the existing Hiob project is an EPUB, unlike `spec.md` §5 says) |

## Steps in the app

Build first: `dotnet build BookTranslator.slnx`. App: `src\BookTranslator.App\bin\Debug\net10.0-windows\BookTranslator.exe`.

1. Open **TEST holotropic PDF reading old**, Run tab. Expected: "These settings changed since the run started:
   **PdfReader**". Do **not** press "Restore previous settings", "Add to queue" or "Start".
2. Open the Review tab. Expected: refused, "The PDF reader changed since the run started (new app version); reset the
   run."
3. Back on the Run tab press **Reset run (chunks move to the archive)**. Expected: the warning goes away.
4. Do not start a translation: the queue is not paused, so "Add to queue" would start at once.

## Outcome (2026-12-13)

- The user ran steps 1–3 and confirmed the expected result: `PdfReader` among the changed settings, Review refused,
  the reset removed the warning. The refusal is shown in the UI only, the app log has no line for it.
- On disk (checked by Claude): `holotropic-pdf-reading-old\archive\20261213-002247\` holds the 120 old chunks and
  `run.json`; the project has neither any more. The original Holotropic project still has its 120 chunks and `run.json`
  and no `archive`. `queue.json` is empty.
- Not run (optional): retranslating `0002_0002`, `0004_0003`, `0013_0004` to see the `Paragraph count` warning gone.

## Measurements from the source chunks (2026-12-13, no translation)

Chunks cut with each project's settings, through `BookSource.Load`.

| | Holotropic | Turning Point | Antwort auf Hiob |
|---|---|---|---|
| chunk boundaries without a sentence end | 7 of 128 (was 34 of 121) | 7 of 274 (25 before M1) | 8 of 70 |
| paragraphs starting in lower case (missed join or wrong split) | 1 | 40 (121 before M1) | 47 (all across pages) |
| longest paragraph, words | 892 | 2066 | 1053 |
| oversized chunks | 0 | 0 | 0 |
| `U+00AD` left / watermark left | 0 / 0 | 0 / 0 | 0 / 0 |

- Holotropic: all 7 boundaries are a section heading at the end of a chunk (the chunker's cut, no sentence is cut).
- Turning Point: no running header left in the text.
- Antwort auf Hiob: the sampled cut page ends have a footnote block at the page bottom (input for the footnote
  feature); the other boundaries are chapter numbers or index entries.

## Findings

**M1 (high) — the heading rule cuts sentences in Turning Point.** The text extractor merges two or three lines of this
PDF into one (up to 230 characters), so the full-line width of a page rises to about 160 and a normal line of 75–80
characters counts as short. A short line without a sentence end that starts a paragraph is a heading, so a line such as
"In psychiatry, some of the necessary extensions and modifications of" becomes a paragraph of its own.

Fixed (the user accepted the wording): a short line followed by a line that starts in lower case, on the same page or
the next, is not a heading. Turning Point boundaries 25 → **7** of 274, lower-case paragraphs 121 → 40; Holotropic and
Hiob unchanged (7 of 128, 8 of 70).

**Re-measured after `review.md` F1 (task 15, 2026-12-13)** — a line that starts in lower case is never a heading.
Same tool and settings as above:

| | Holotropic | Turning Point | Antwort auf Hiob |
|---|---|---|---|
| chunk boundaries without a sentence end | 7 of 128 (unchanged) | **6** of 274 (was 7) | 8 of 70 (unchanged) |
| paragraphs starting in lower case | 1 (unchanged) | **39** (was 40) | 47 (unchanged) |

No book is worse. All 39 lower-case paragraphs of Turning Point are across a page end; the sampled ones follow a page
whose last sentence ends in a footnote block (`*  The  biomedical  model …`), so the last paragraph ends a sentence and
the join is refused: input for the footnote feature, not for the heading rule.

**M2 (fixed)** — a heading kept the runs of spaces of the PDF (568 double spaces in Turning Point). Fixed, with a
scenario under `Reading.PdfHeadings`.

**M3 (low, not from this feature)** — a hyphen inside a merged line stays ("ap- plied"); the old reader did the same.
Backlog candidate.
