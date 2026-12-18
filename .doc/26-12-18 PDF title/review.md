# Review — a metadata title that is not a title (Phase 4)

Branch `feature/pdf-title` against `main` (PR 34). Reviewed: `src/BookTranslator.Core/Books/SourceTitle.cs`,
`tests/BookTranslator.Specs/Features/Reading.feature` (rule `Reading.SourceTitle`), `.doc/rules-overview.md`,
`.doc/plans-issues.md`.

## 1. Summary & verdict

**Verdict: ready to merge.** The change does what `spec.md` §1/§3 asks, in 21 lines of production code, with no
change outside `SourceTitle`. All spec §5 examples 1-9 are rows in `Reading.feature`. No finding above Low.

- Build: `dotnet build BookTranslator.slnx` — 0 warnings, 0 errors.
- Tests: `dotnet test BookTranslator.slnx` — 1197 passed, 0 failed, 0 skipped.
- Guided manual check: none, as spec §5 says (pure string function; example 1 is the real book's string). Not run.
  The optional check (import the Dream Yoga PDF, read the title on the project card) was not run either.

## 2. Spec compliance checklist

| Spec point | As built | OK |
|---|---|---|
| §1.1 long title: 80 or more text elements after the ` -- ` cut, no separator → file name | `IsLongWithoutSeparator(first)` with `>= MaxPlainTitleLength`, applied to the first part after `FirstPart` | yes |
| §3 length counted in text elements (`StringInfo`) | `new StringInfo(title).LengthInTextElements` | yes |
| §3 named constant `MaxPlainTitleLength` = 80 | `private const int MaxPlainTitleLength = 80` with a summary | yes |
| §3 separators `:` `：` spaced `-` `–` `—`, `(` `[` `（` | `[:：(\[（]\|\s[-–—]\s` (whitespace is already normalised to single spaces) | yes |
| §3 commas and full stops are not separators | not in the regex | yes |
| §3 ` -- ` cut first, so "<long sentence> -- Author" is caught | check runs on `first`; row 3 | yes |
| §1.2 "Microsoft Word - " at the start, any case → file name | `ToolTitle()` `^Microsoft Word - `, `IgnoreCase \| CultureInvariant`, checked with the placeholder test | yes |
| §3 fallback: file name, cut at ` -- `; a file name is never replaced by itself | `first = FirstPart(fileName)`, no further check | yes |
| §2 `IsPlaceholder` unchanged, `TranslationRun.cs:189` keeps its meaning | `IsPlaceholder` and its regex untouched; line 189 still tests the resolved title | yes |
| §4 culture: `StringInfo`, invariant regex, no culture compare | both new regexes `CultureInvariant`; no `StartsWith`/`Compare` | yes |
| §4 null/whitespace title, null file name as today | unchanged paths; existing rows green | yes (see F2) |
| §2 no change in readers or the app | diff touches only `SourceTitle.cs` in `src/` | yes |
| §5 examples 1-8 (PDF outline) | 9 new PDF rows (example 4 is two rows: 79 kept, 80 → file name; lengths measured: 79 and 125) | yes |
| §5 example 9 (EPUB row) | one EPUB row, "Dream Yoga.epub" → "Dream Yoga" | yes |
| §5 `Translation.Title` open question | no new row, as recommended | yes |
| §5 rule description updated, `rules-overview.md` regenerated | description names both stand-ins; overview line matches | yes |
| §2 backlog | old entry removed, "The source title cannot be edited anywhere" added | yes |

All other callers of `SourceTitle.Resolve` (`DocxReader.cs:41`, `EpubReader.cs:29`, `MarkdownReader.cs:35`,
`PdfBookReader.cs:32`, `PlainTextReader.cs:10`) are unchanged; they get the new rule by design (shared rule). The plain
text reader passes `null`, so only the file-name path applies there; behaviour unchanged.

## 3. Findings

| # | Severity | Finding |
|---|---|---|
| F1 | Low | **"Microsoft Word - " with nothing after it is not caught.** The title is trimmed before the check, so it becomes `"Microsoft Word -"` and `^Microsoft Word - ` (trailing space) does not match; the book is titled "Microsoft Word -". Rare (no sample), and spec §1.2 does not name this case. Fix if wanted: `^Microsoft Word -(\s\|\z)`, plus one row. |
| F2 | Low (pre-existing) | **Null file name.** `Path.GetFileNameWithoutExtension(null)` is `null`; `FirstPart(null)` would throw. Before the change this needed an empty or placeholder title; now a long title or a tool title reaches the same line. No caller passes a null path (all readers get a real path), so not reachable today. No action needed; a guard would be scope creep. |
| F3 | Low (test gap) | **No row proves `StringInfo` over `string.Length`.** The Chinese row uses BMP characters (one UTF-16 unit each) and has a separator, so it would also pass with `string.Length`. A row of 79 text elements that is 80+ UTF-16 units (combining accents, or a surrogate pair) without a separator → kept would pin spec §3's "measured fairly". |
| F4 | Info | No DOCX row for the new stand-ins. Not required by the spec (one EPUB row shows the rule is shared, and DOCX goes through the same `Resolve`). |

No logic errors, no resource or memory concerns (pure static function, source-generated regexes, no state).

Edge cases checked by reading the code:

- A title of exactly 80 text elements without a separator → file name (`>=`), as spec §1 says; the 79/80 rows pin it.
- A tool title whose file name is a placeholder ("Microsoft Word - X", "Untitled.pdf") → "Untitled", the same as an
  empty title with that file name today; `TranslationRun` then treats it as a placeholder. Consistent.
- A file name that is itself 80+ characters without a separator → kept (the fallback is not re-checked); no loop.
- A separator anywhere in the first part saves the title (also a leading bracket); spec does not restrict the position.
- "Microsoft Word is a program" → kept (row 8).

## 4. Recommended follow-ups

1. (Optional, F1) Match a bare trailing "Microsoft Word -" and add one PDF row: `"Microsoft Word - "`, `"Memo.pdf"` → `"Memo"`.
2. (Optional, F3) Add one PDF row with combining characters: 79 text elements, more UTF-16 units, no separator → kept.
3. (Optional) Run the offered manual check: import the Dream Yoga PDF and read the title on the project card.

None blocks the merge.

## 5. As-built diagram

Matches the spec §6 diagram. The only refinement: the post-cut check is also applied when the title already is the
file name (placeholder or tool-title path); it then replaces the file name's first part with itself, so the result is
the same as the spec's.

```plantuml
@startuml
start
:declared title (metadata), path;
:title = collapse whitespace, trim;
:fileName = file name without extension;
if (title empty, IsPlaceholder(title)\nor ToolTitle "^Microsoft Word - " (any case)?) then (yes)
  :title = fileName;
endif
:first = first non-empty part of title split at " -- ";
if (first is not null and (IsPlaceholder(first)\nor 80+ text elements without separator\n[ : ： ( [ （ or spaced - – — ])?) then (yes)
  :first = first part of fileName split at " -- ";
  note right: not re-checked:\na file name is never\nreplaced by itself
endif
if (first is null?) then (yes)
  :return fileName;
else (no)
  :return first;
endif
stop
@enduml
```
