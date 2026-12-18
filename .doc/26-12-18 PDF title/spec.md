# Spec — a metadata title that is not a title

Status: Phase 1, option A chosen by the user on 2026-12-18 (`roast.md`), including "Microsoft Word - X" titles;
Example Mapping: yes (rule wording below is a draft until the user approves it). Issue and evidence: `001 issue.md`,
measurements: `facts.md`.

## 1. Context & Goal

`SourceTitle.Resolve(declared, path)` trusts any metadata title that is not empty or a placeholder. The PDF of *Dream
Yoga and the Practice of Natural Light* has the first sentence of its dedication in the metadata `Title` (125
characters, no separator), so the book is called "We would like to dedicate this book to the memory of master teachers
...". Every reader calls `Resolve`, so the rule is the same for every format.

Goal: a declared title that is clearly not a title is replaced by the file name, like a placeholder is today:

1. **A long title without a separator:** after the existing ` -- ` cut, the first part has 80 or more characters (text
   elements) and no title separator (`:` or the full-width `：`, a dash with spaces around it, an opening bracket).
2. **A tool title:** the whole title starts with "Microsoft Word - " (any case). The tool name is never part of a
   title; the text after it is thrown away, the file name stands in (it is as good or better in the measured
   books).

Measured on 91 real titles: nothing else is flagged; the longest legitimate title without a separator is 56 characters;
a legitimate 140-character title has a colon and a bracket, so it stays. A wrong call costs what a placeholder costs
today (the model translates the file name).

Out of scope: an editable source title (parked), a better fallback than a hash-like file name, the PDF outline or the
page text as a candidate (options B and C), repairing existing projects.

## 2. Affected Files

Production:
- `src/BookTranslator.Core/Books/SourceTitle.cs` — `Resolve` also falls back to the file name for the two cases above;
  `IsPlaceholder` stays as it is (it is also called at `TranslationRun.cs:189` with the already resolved title and must
  keep its meaning).

Tests (`tests/BookTranslator.Specs`):
- `Features/Reading.feature` — rule `Reading.SourceTitle`: new rows in the PDF outline (one row for an EPUB, to show
  the rule is shared), description updated.
- `Features/Translation.feature` — only if the file-name title needs its own row under `Translation.Title` (see §5).
- `.doc/rules-overview.md` — regenerated.

Docs: `.doc/plans-issues.md` (remove the entry "PDF title is taken from the metadata even when it is a sentence";
keep "the source title is not editable" as a new entry).

No change in `PdfBookReader.cs`, the other readers or the app.

## 3. Architecture & Data Flow

`Resolve` today: normalise whitespace → empty or placeholder → file name → ` -- ` cut → placeholder check again.
New: after the normalisation, a title that starts with "Microsoft Word - " counts as a stand-in (case 2). After the
` -- ` cut, a first part that is a long title without a separator counts as a stand-in (case 1); then the file name
(also cut at ` -- `) is the title, as in the existing "Untitled -- Author" case. The check is applied once to the
file-name fallback the same way as today (a file name is never replaced by itself).

- **Length** is counted in text elements (`StringInfo`), so a title in Chinese or with combining accents is measured
  fairly. The limit is a named constant (`MaxPlainTitleLength` = 80, "a title this long has a separator or is not a
  title").
- **Separators** (any one saves the title): `:`, `：`, an en dash, em dash or hyphen with a space on both sides, `(`,
  `[`, `（`. Commas and full stops are not separators (real titles use them). ` -- ` is cut first, so it is not a
  separator for this check ("<long sentence> -- Author" is caught).
- Pure function, no I/O, no state; one new private regex and one length check.

## 4. Edge Cases & Risks

- A sentence of under 80 characters, or one with a colon, still gets through. Accepted; a miss costs what it costs
  today.
- A short real title never has 80 characters; the longest real title without a separator in 91 samples has 56.
- A very long real title without a separator (80+ characters) is replaced by the file name. Accepted; no sample, and
  the file name of a catalogue is usually the same title.
- Hash-like file names are a poor fallback (the model translates the hash); the same happens today for an empty
  title. Not made worse, not fixed here.
- "Microsoft Word - X" throws X away although X can hold the real title. Accepted by the user; in the one measured case
  the file name is better.
- Other tool names ("Microsoft Excel - ", "Microsoft PowerPoint - ") are not covered: none seen in 21 local PDFs.
- Null or whitespace titles and a null file name behave as today (rows stay green).
- The file name in `ProjectStore`, the slug and the duplicate-book check already come from the file name, not the
  title: unchanged. A project made earlier keeps its title.
- Culture: `StringInfo` and an invariant-culture, ordinal regex; no culture-dependent compare.

## 5. Verification Strategy — Rules & Examples

Example Mapping (wording a draft; the user owns it):

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Reading.SourceTitle` | Changed | PDF rows (metadata, file → title): (1) "We would like to dedicate this book to the memory of master teachers Khyentse Rinpoche, Dudjom Rinpoche and Lama Gompo Tseden", "Dream Yoga.pdf" → "Dream Yoga". (2) the 140-character title with a colon and a bracket (How Zen Became Zen), "x.pdf" → kept. (3) the same 125-character sentence + " -- Author", "Dream Yoga.pdf" → "Dream Yoga". (4) a 79-character title without a separator → kept; the same title with one more word (80 characters) → file name. (5) a long Chinese title with "：" (80+ text elements) → kept. (6) "Microsoft Word - Joe Hill - A szív alakú doboz", "A szív alakú doboz -- Joe Hill.pdf" → "A szív alakú doboz". (7) "microsoft word - Memo", "Memo.pdf" → "Memo" (any case). (8) "Microsoft Word is a program", "x.pdf" → kept (no " - " after the name). (9) one EPUB row with the long sentence → the file name (shared rule). | `Translation.Title`: does the file-name title need its own row? Recommend no, `Translation.feature:353` already covers a stand-in title. | `Reading.feature` |

Automated tests: the rows above in the PDF outline (and one EPUB row) with the existing steps (`Given the source file is
named`, `a source PDF titled`, `Then the book title is`); no new step. The existing rows must stay green unchanged.
Filter: `dotnet test tests/BookTranslator.Specs --filter "Name~TheTitleOfAPdfSource"`; check that the count is not 0.
Regenerate `.doc/rules-overview.md`; the `Meta` scenarios stay green.

Manual check: none. Reason: the rule is a pure string function, the rows cover it, and the one real book is the same
string as example 1. (Optional, offered at the end: import the Dream Yoga PDF into the app and read the title on the
project card.)

## 6. Diagrams

```plantuml
@startuml
start
:declared title (metadata), file name;
:normalise whitespace;
if (empty, placeholder or "Microsoft Word - ..."?) then (yes)
  :title = file name;
endif
:cut at " -- ", first part;
if (placeholder, or 80+ text elements\nwithout ":" / spaced dash / bracket?) then (yes)
  :first part = file name, cut at " -- ";
endif
:title = first part;
stop
@enduml
```
