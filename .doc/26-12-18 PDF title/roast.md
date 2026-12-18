# Roast — PDF title

Design options for a metadata title that is not a title (`bs-shortlist`, 2026-12-18). Facts: `facts.md`.
Nobody could pick sketches for the critics, so the 3 recommended ones (A, B, C) went to one `sonnet` critic each.

## Sketches

| # | Axis | Gist | Fate |
|---|---|---|---|
| A | Simplest: shape of the string, shared rule | A long title (80+ characters) with no title separator is "not a title"; it is handled like a placeholder (file name) | **Survives, with two small fixes** |
| B | PDF-only extra source | A's check, but before the file name try the first bookmark when it matches a large line on pages 1-3 | Survives with an open flaw |
| C | Boldest: check the metadata against the page | Metadata is used only when its start appears in large type on pages 1-5; else the largest line | **Dropped** (fatal) |
| D | Outline first | Always use the first bookmark when there is one | Dropped without critic: wrong in 5 of 8 samples ("Front Cover", "Contents", "BuddhaNet Title Page", a `.jpg` name) |
| E | Hand fix | Make the source title editable on the Source tab, no detection | Not a fix of the bug; parked as a backlog idea (the user cannot fix the original title today) |

## What "a title separator" means

A real long title almost always has a subtitle, a series or a catalogue part, joined by a separator: `:` or `：`, a
spaced dash (`-`, `–`, `—`), or a bracket (`(`, `（`, `[`, `【`, `《`). In the 8 samples and 83 local files no
title of 57+ characters lacks one; b6's dedication (125 characters) has none. Commas and periods are **not**
separators and **not** a signal: real titles use them ("Zhuangzi. Das Buch der daoistischen Weisheit. Gesamttext",
"The turning point. Science, society, and ..."), and b6 does not even end with a period. Length is counted in
characters (text elements), so a Chinese title with no spaces is measured fairly.

## A — survives

How it works: in `SourceTitle.Resolve` (`SourceTitle.cs:8-17`), after the existing ` -- ` cut, the first part is
checked. If it is 80 or more characters and has no title separator, it is treated exactly like a placeholder: the
file name stem (with its own ` -- ` cut) becomes the title. One rule for every format, because every reader calls
`Resolve`. Nothing else changes: the project name, slug and duplicate check come from the file name already; the
model is asked to translate the file-name title, as today for a placeholder.

Critic findings, checked:
- Serious, accepted: fitted to one bad sample. A shorter sentence (under 80 characters) or one with a colon still
  gets through. True; a miss costs what it costs today. The threshold has margin on the measured data (longest
  legitimate title without separator: 56).
- Serious, accepted (applies to every option): the source title is not editable, so a wrong guess cannot be fixed by
  hand except through the translated title. Parked as sketch E.
- Serious, accepted (existing behaviour): a hash file name is a poor fallback, and the model then translates the
  hash. The same happens today for an empty or placeholder title. Not made worse; not fixed here.
- Minor, **fixed**: the check ran on the whole string before the ` -- ` cut, so "<long sentence> -- Author" escaped
  it. Fix: ` -- ` is not a separator for this check; the check runs on the first part after the cut. Checked inline
  against all `Reading.SourceTitle` rows: no row changes (all are short or placeholders).
- Minor, **fixed** (spec detail): en and em dashes count only with spaces around them, like the hyphen, so
  "Song-Dynasty" is not a separator but "Capra Fritjof – The turning point" is.
- Minor, open: variant A+ ("Microsoft Word - X" titles, 2 of 21 local PDFs) throws away X, which can hold the real
  title. Measured: "Microsoft Word - Joe Hill - A szív alakú doboz" → file name "A szív alakú doboz -- Joe Hill
  -- ..." → "A szív alakú doboz" (better); the other gives a file name about as good as X. Left to the user
  (open question).
- Minor: test cost — new rows in `Reading.SourceTitle` and perhaps one in `Translation.Title`; text-element counting
  is new code (one `StringInfo` call).

## B — survives with an open flaw

How it works: A's check, plus a PDF-only candidate tried before the file name: the first bookmark whose target page
is 1-3 and whose text equals a line on that page set larger than the book's body size. `Resolve` gets an optional
`candidate` argument; other formats pass nothing. b6 would get "Dream Yoga And The Practice Of Natural Light" (the
bookmark and the 16 pt line on page 2).

Critic findings, checked:
- Serious, **open**: nothing stops a generic bookmark ("Contents", "Preface", "Dedication") on pages 1-3 that is also
  a large line from becoming the book title, which is worse than the file name. In the samples the page filter
  happens to exclude them (b2 "Contents" is on page 6, b5 on page 8), but a short book can have them on page 2-3.
- Serious, accepted: low hit rate. Letter-spaced (b1), split-letter (b5) and two-line titles never match; only b6
  benefits among the samples.
- Correction to the sketch: the shape rule in `Resolve` does change EPUB, DOCX and Markdown too (as in A).
- Minor: the body size is book-wide (`PdfBookMetrics.cs:68`) and built inside `Paragraphs` (`PdfBookReader.cs:110`);
  the title would have to be resolved after the layout is read; bookmarks walked twice.
- Minor: no repair of existing projects (true for every option).

Value over A: only when the file name is poor (a hash or a scan name). For b6 the file name is probably already
the title (the backlog names the book by it).

## C — dropped

Critic findings, checked:
- **Fatal:** it can replace a right metadata title with garbage. Any right title that is not "confirmed" on pages
  1-5 is thrown away for the largest line: b5's page 1 is "A ttention R evolution" (80 pt), b4/b8/b9 have a
  104.5 pt one-glyph "e" on page 1, b8/b9 use private-use glyphs. Today 7 of 8 sample titles are right; C puts
  several of them at risk to fix one.
- Serious: "the page's body size" does not exist (`PdfBookMetrics.cs:41,68` is book-wide); per-page sizes on a
  title page make the title the "body".
- Serious: the largest line has no sanity check ("CONTENTS", an author name, a running head).
- Serious: fragile string matching (ligatures, accents, CJK "first 3 words", letter spacing).
- Serious: all 10 PDF rows of `Reading.SourceTitle` use a one-page 12 pt PDF and would change meaning.

Why dropped: the fatal flaw is the design itself (trusting page text over metadata); measured page text is less
reliable than metadata.

## Recommendation

**A**, without the B candidate. It fixes the measured case with a few lines in one shared function, flags nothing
in 91 measured titles, keeps one rule for all formats (DOCX `Title` comes from the same Word property that broke b6),
and a miss or false hit costs no more than today's placeholder handling.

```plantuml
@startuml
start
:metadata title (whitespace collapsed);
if (empty or placeholder?) then (yes)
  :use file name stem;
else (no)
  :cut at " -- ", keep first part;
  if (80+ characters and no title separator?) then (yes)
    :use file name stem (" -- " cut);
  else (no)
    :use it;
  endif
endif
stop
@enduml
```
