# Issue — PDF title

Source: backlog `.doc/plans-issues.md`, "PDF title is taken from the metadata even when it is a sentence (2026-12-18)".
Started on 2026-12-18 (Phase 1 requested together with the PDF endnotes).

**Actual:** the PDF of *Dream Yoga and the Practice of Natural Light* gets the book title "We would like to dedicate
this book to the memory of master teachers Khyentse Rinpoche, Dudjom Rinpoche and Lama Gompo Tseden". That string is
the PDF's metadata `Title` (the document information dictionary). It is the first sentence of the book's dedication.

**Expected:** a metadata title that is clearly not a title is not used; the book gets a usable title (the file name,
or a better candidate from the PDF).

## Evidence (sample books, measured 2026-12-18)

Copies in the session scratchpad (`pdfs\b1.pdf` ... `b9.pdf`), so the file name stem is `b<N>` in this table; the
real file names are not known. "Largest text" = the biggest font size on the first pages that holds real text.

| Book | Metadata `Title` | Chars | Largest text, first pages | Outline (bookmarks) first entry | Metadata right? |
|---|---|---|---|---|---|
| b6 Dream Yoga | "We would like to dedicate this book to the memory of master teachers ..." | 125 | p1 image only; p2 16 pt "Dream Yoga And The Practice Of Natural Light" | "Dream Yoga And The Practice Of Natural Light" (p2) | **No** |
| b1 Magid | "Ending the Pursuit of Happiness: A Zen Guide" | 44 | p1 27.8 pt "E N D I N G T H E P U R S U I T ..." (letter-spaced) | "Front Cover" | Yes |
| b2 Schlutter | "How Zen Became Zen: The Dispute over Enlightenment and ... (Studies in East Asian Buddhism)" | 140 | p1 35 pt "HOW ZEN BECAME ZEN" | "Contents" | Yes |
| b4 Milarepa | "Sixty Songs of Milarepa" | 23 | p1 104.5 pt "e" (one glyph), 52 pt the title; later pages garbled glyphs | "Sixty Songs of Milarepa" (no page) | Yes |
| b5 Wallace | "The Attention Revolution: Unlocking the Power of the Focused Mind" | 65 | p1 80 pt "A ttention R evolution" (split letters) | "Contents" | Yes |
| b8 De Silva | "Beyond Belief" | 13 | p1 104.5 pt "e", 60 pt "Beyond Belief"; p2 private-use glyphs | "BuddhaNet Title Page" | Yes |
| b9 Pilgrimage | "Buddhist Pilgrimage" | 19 | p1 104.5 pt "e", 45 pt "Buddhist Pilgrimage" | "Buddhist Pilgrimage" | Yes |
| b3 (scanned) | "Kegyelembe esni" | 15 | no text layer | none | Yes |
| b7 (scanned) | empty | 0 | no text layer | "Nissa Seeds COVER.jpg" | (file name today) |

Only b6 is wrong. Its metadata title is long, has no title separator (no colon, dash or bracket), and does **not** end
with a period (the PDF producer cut the sentence before its full stop). b2's correct title is longer (140 characters).

## Root cause

`src/BookTranslator.Core/Books/PdfBookReader.cs:32` passes `doc.Information.Title` to `SourceTitle.Resolve`.
`src/BookTranslator.Core/Books/SourceTitle.cs:12` replaces the metadata title only when it is empty or a placeholder
("Untitled", "Unknown", ...). Any other string is trusted, so a sentence written into the `Title` field by the tool
that made the file (here Microsoft Word 9.0 → Acrobat Distiller 4.05) becomes the book title.

## Decisions

(none yet) — options and recommendation in `roast.md` (recommended: A, shape rule with file name fallback).

## Open questions for the user

1. Option A, B or C? Recommended **A**: smallest, no measured regression; B's extra PDF candidate helps only for
   badly named files and can pick "Contents"; C was dropped (it can break right titles).
2. Treat "Microsoft Word - X" titles as not a title (file name instead)? Seen in 2 of 21 local PDFs. Recommended
   **yes**, in the same rule: the tool name is never part of a title, and the measured file names are as good or
   better.
3. Example Mapping? Recommended **yes, light**: the feature changes one existing rule. Draft:
   `Reading.SourceTitle` (changed), new rows:
   - "We would like to dedicate this book to the memory of master teachers Khyentse Rinpoche, Dudjom Rinpoche and
     Lama Gompo Tseden" + "Dream Yoga.pdf" → "Dream Yoga"
   - "How Zen Became Zen: The Dispute over Enlightenment and the Formation of Chan Buddhism in Song-Dynasty China
     (Studies in East Asian Buddhism)" → kept
   - "<80+ character sentence> -- Author" + "Dream Yoga.pdf" → "Dream Yoga"; a 79-character title without separator
     → kept; an 80+ character Chinese title with "：" → kept
   - (if question 2 is yes) "Microsoft Word - Joe Hill - A szív alakú doboz" + "A szív alakú doboz -- Joe Hill.pdf"
     → "A szív alakú doboz"
   `Translation.Title` stays as it is (the file-name title is translated, like the placeholder case at
   `Translation.feature:353`); possibly one example row.

Parked (not this feature): the original source title is not editable anywhere; a hash file name is a poor fallback.
