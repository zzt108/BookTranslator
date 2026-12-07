# Spec — Placeholder and catalogue titles in the source metadata

Input: `001 Untitled title.md`. Agreed in Phase 1 on 2026-12-07 (decisions: option A, the placeholder is recognised
in `BookReader`; the ` -- ` catalogue string is cut to its first part, for the metadata title and the file name
alike; no migration of saved titles; `Untitled` with any number is a placeholder; `Microsoft Word - …` is not on the
list, as no book in the library has it; when neither the metadata nor the file name gives a usable title, the run
asks for no translated title and says so on the job panel, pointing at the trial's first chunk; Example Mapping:
yes). Spec and rule descriptions approved by the user on 2026-12-07.

## 1. Context & Goal

`BookReader` takes the title from the source metadata (EPUB `dc:title`, PDF document information `Title`) and falls
back on the source file name only when that title is empty. Two kinds of junk get through:

- **Placeholders** written by the tool that made the file: the "Holotropic Mind" PDF says `Untitled`. The trial's
  title request translated it faithfully to `Névtelen`, the run saved it, and the output became
  `hu - Névtelen (Untitled).epub`.
- **Catalogue strings**: title, author, edition, year, publisher and a file hash joined by
  ` -- `, in `dc:title` ("Antwort auf Hiob") or in the file name the fallback uses ("Holotropic Mind"). The model
  translates all of it into the translated title.

Goal: `Book.Title` is a usable title. A placeholder counts as no title (file name fallback), and a catalogue string
keeps only its first part. Everything that reads `Book.Title` improves with it: the Source tab's info line, the
title request of a run, the original title in brackets in the output name, and the EPUB title when there is no
translated title.

When the file name is a placeholder too (`Untitled.pdf` with the metadata title `Untitled`), there is no usable
title at all, and translating `Untitled` would give `Névtelen` again. Then the run does not ask the model for a
translated title: the field stays empty and the run says so where the user sees it (the "Last job" card), with the
hint that the trial's first chunk usually holds the title page, so the title can be copied from there. Today the
title note only goes to the log; it is shown on the card from now on, for the existing "dropped" and "failed"
notes as well.

A translated title already saved is not touched (no migration). The one known case, the "Holotropic Mind" project,
is fixed by hand: type the title on the Source tab, Save, then "Rebuild from the chunks" on the Output tab.

Out of scope: the project's own `Title` (the app-side name, taken from the file name in `ProjectStore`), the
`Unknown Author`-like author placeholders (needs an author field, backlog), `_` in file names that stand for `:`,
and the unsaved Source tab field that a trial does not see (backlog).

## 2. Affected Files

Create:
- `src/BookTranslator.Core/Books/SourceTitle.cs` — the title rule as a pure function.

Modify:
- `src/BookTranslator.Core/Books/BookReader.cs` — `ReadEpub` and `ReadPdf` call `SourceTitle.Resolve` instead of
  their own empty-title fallback.
- `src/BookTranslator.Core/Translation/TranslationRun.cs` — no title request when the book title is a placeholder;
  a title note instead.
- `src/BookTranslator.App/Components/Shared/JobPanel.razor` — the "Last job" card shows `RunResult.TitleNote`.
- `tests/BookTranslator.Specs/Features/Reading.feature` — new rule `Reading.SourceTitle`.
- `tests/BookTranslator.Specs/Features/Translation.feature` — `Translation.Title`: description extended, two new
  scenarios.
- `tests/BookTranslator.Specs/Steps/SourceBookSteps.cs` — the source file name can be set; the PDF step keeps a
  `.pdf` name set before it.
- `tests/BookTranslator.Specs/Steps/ReadingSteps.cs` — reading the project's source book and checking its title.
- `.doc/rules-overview.md` — regenerated.
- `.doc/plans-issues.md` — the "Junk title…" entry: the title part is done by this bug, the author part stays open.

## 3. Architecture & Data Flow

```csharp
namespace BookTranslator.Core.Books;

/// The title of a source book, from its metadata and its file name.
public static class SourceTitle
{
    public static string Resolve(string? declared, string path);
    public static bool IsPlaceholder(string title);
}
```

`Resolve` works in this order:
1. `declared` with edge whitespace trimmed and runs of whitespace made one space.
2. When that is empty or `IsPlaceholder` is true: the file name without extension (`Path.GetFileNameWithoutExtension`).
3. The catalogue cut: split on ` -- ` (space, two hyphens, space), keep the first part that is not empty after
   trimming. A string without ` -- ` is unchanged; `Dune--Messiah` (no spaces) is unchanged.
4. When the cut leaves a placeholder (`Untitled -- Stanislaw Grof`): the file name without extension, with the same
   cut applied.
5. When the result is still empty (a file name like ` -- .pdf`): the file name without extension as it is.

`IsPlaceholder` compares the whole title, case-insensitively, after trimming:
`untitled`, `untitled document`, `untitled-<digits>` / `untitled <digits>`, `unknown`, `no title`, `title` and
`document`. A title that only contains such a word (`Untitled Love Story`) is a title. The list lives in one place, a `Regex` built once
(`RegexOptions.IgnoreCase | CultureInvariant`).

`BookReader` keeps its job of reading the file; the decision of what counts as a title moves into `SourceTitle`
(single responsibility, and both formats share one rule instead of two copies of the fallback). `Book`, the run, the
output builder and `OutputName` do not change: `OutputName`'s own fallback for a title that is empty after cleaning
(`???`) stays, because cleaning for a file name is a different concern.

`TranslationRun.ExecuteAsync`: where it now calls `ProposeTitleAsync` (the first chunk actually translated, the
project has no translated title), it first checks `SourceTitle.IsPlaceholder(book.Book.Title)`. When true, no
request goes to the model, the translated title stays null, and `titleNote` is set to:

> The book has no usable title (the source says "Untitled"), so no translated title was proposed. Type it on the
> Source tab; the trial's first chunk usually holds the title page.

(the quoted word is the book title as read). Only a file name that is itself a placeholder (after the catalogue
cut) can produce such a title, so `Book.Title` is enough and the check needs no extra state. The note is set once per run, like the other title notes; a trial and a full run behave the same.

`JobPanel.razor`: under the counters of the "Last job" card, when `result.TitleNote` is not null, one line with the
note (class `warning`). `JobService` keeps logging it.

Effect on existing projects: their `Book.Title` changes at the next read. No settings fingerprint holds the book
title (`RunFingerprint` has none), so no run reports drift. The next output rebuild writes the new bracketed
original title (`hu - Jób válasza (Antwort auf Hiob (4_ Auflage))`), and the existing output cleanup deletes the
files of the old name.

## 4. Edge Cases & Risks

- **A real title that is a placeholder word.** A book called "Unknown" or "Title" loses its title to the file name.
  Accepted: rare, and the file name is usually the same title; the user can type the translated title.
- **A real title containing ` -- `.** Cut at the first ` -- `. Accepted for the same reason; an em dash `—` or a
  single `-` is not touched.
- **The file name is junk too** (placeholder or empty after the cut): rule 5 above returns the bare file name; never
  an empty title. `OutputName` still has its own fallback. A placeholder title is never sent for translation; the
  output is then named after it (`hu - Untitled`) until the user types the translated title and rebuilds.
- **The note is missed.** The "Last job" card shows only the latest job; the note is also in the log. The empty
  field on the Source tab, with its placeholder text, is the lasting sign.
- **Null safety:** `declared` may be null (PDF information without a title, EPUB without `dc:title`). `path` is never
  null (it is the file being read).
- **Title request length limit:** `TitleAnswer` allows three times the original title's length, at least 30
  characters. A shorter original makes the limit stricter; the 30-character floor keeps short titles workable.
- **Culture:** case-insensitive matching uses the invariant culture (`untitled` vs. Turkish `İ` is not an issue).
- No concurrency, I/O or memory concerns: a pure function called once per read.

## 5. Verification Strategy — Rules & Examples

Example Mapping (descriptions approved by the user):

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Reading.SourceTitle` | New | see the table below | Is the placeholder list right? | `Reading.feature` |
| `Translation.Title` | Changed (description extended, two scenarios) | PDF titled `Untitled`, file `Grof.pdf` → the title request asks for `Grof` in `Hungarian`; PDF titled `Untitled`, file `Untitled.pdf` → the model is asked only for the chunks, the saved translated title is `(null)`, the title note contains `no usable title` | — | `Translation.feature` |

`Reading.SourceTitle` — description: *The book's title is the title in the source metadata (EPUB `dc:title`, PDF
document title). An empty or placeholder title (Untitled with or without a number, Unknown, No title, Title, Document)
gives the source file name instead, and a catalogue string joined by ` -- ` keeps only its first part; a placeholder left after the cut also gives the file name.*

`Translation.Title` — description, the added sentence in bold: *A run that translates at least one chunk, a trial or
the full run, first translates the book's title when the project has none yet; an answer that is not a single line,
or is much longer than the original, is dropped. **A book whose title is still a placeholder (see
`Reading.SourceTitle`) gets no title request; the run's title note says to type the title by hand.** Re-translations
and runs that translate nothing leave the title alone. Retries of the title request are counted with the chunks'
retries.*

| Format | Metadata title | File name | Book title |
|---|---|---|---|
| EPUB | `"The Hobbit"` | `"book.epub"` | `"The Hobbit"` |
| PDF | `"Untitled"` | `"Grof.pdf"` | `"Grof"` |
| PDF | `" untitled "` | `"Grof.pdf"` | `"Grof"` |
| PDF | `"Untitled-1"` | `"Grof.pdf"` | `"Grof"` |
| PDF | `"Untitled 23"` | `"Grof.pdf"` | `"Grof"` |
| EPUB | `"Unknown"` | `"book.epub"` | `"book"` |
| EPUB | `""` | `"book.epub"` | `"book"` |
| PDF | `(null)` | `"Grof.pdf"` | `"Grof"` |
| EPUB | `"Untitled Love Story"` | `"book.epub"` | `"Untitled Love Story"` |
| EPUB | `"Antwort auf Hiob -- Carl Gustav Jung -- 1967"` | `"book.epub"` | `"Antwort auf Hiob"` |
| PDF | `"Untitled"` | `"The Holotropic Mind -- Stanislaw Grof -- 2011.pdf"` | `"The Holotropic Mind"` |
| EPUB | `"Dune--Messiah"` | `"book.epub"` | `"Dune--Messiah"` |
| PDF | `"Untitled"` | `"Untitled.pdf"` | `"Untitled"` |
| PDF | `"Untitled -- Stanislaw Grof"` | `"Grof.pdf"` | `"Grof"` |
| PDF | `"Untitled -- Stanislaw Grof"` | `"The Holotropic Mind -- Stanislaw Grof.pdf"` | `"The Holotropic Mind"` |
| EPUB | `"Untitled Document"` | `"book.epub"` | `"book"` |
| EPUB | `"No title"` | `"book.epub"` | `"book"` |
| EPUB | `"Title"` | `"book.epub"` | `"book"` |
| EPUB | `"Document"` | `"book.epub"` | `"book"` |
| EPUB | `"The   Hobbit"` | `"book.epub"` | `"The Hobbit"` |
| PDF | `(null)` | `" -- .pdf"` | `" -- "` |
| EPUB | `"Unknown"` | `"Hiob.epub"` | `"Hiob"` |

Scenarios (Reqnroll, `Reading.feature`, under `Rule: Reading.SourceTitle`): one Scenario Outline per format, or one
outline with a format column, built from the table above.

Steps:
- Existing: `a source EPUB titled {} by the authors {}`, `a source PDF titled {} by the author {}`,
  `the title request asks for {} in {}`, `the project translates from {} to {}`, `the project has no translated title`,
  `the book is translated`, `a trial of {int} chunks is run`, `the model was asked {int} time(s)`,
  `the saved translated title is {}`, `the title note contains {}`.
- New: `Given the source file is named {}` — the file name is part of the rule's input and no step sets it today.
  `When the source book is read` and `Then the book title is {}` — the rule is about reading; checking it through a
  run's title request or the output name would test it only indirectly.

Regression: the whole suite stays green, in particular `Translation.Title` and `Output.FileName` (its `???` scenario
goes through `OutputName`'s own fallback and is unchanged), and the `Meta` scenarios after the overview is
regenerated.

Manual check: open the "Holotropic Mind" project; the Source tab's info line shows `The Holotropic Mind`. Clear the
translated title, run a trial: the proposed title is a translation of "The Holotropic Mind". The "Last job" card
shows a title note when one is set (checked with a copy of a PDF renamed to `Untitled.pdf`, title `Untitled`).

## 6. Diagrams

```plantuml
@startuml
class BookReader <<static>> {
  +Read(path, pdfPagesPerChapter) : Book
  -ReadEpub(path) : Book
  -ReadPdf(path, pagesPerChapter) : Book
}
class SourceTitle <<static>> {
  +Resolve(declared : string?, path : string) : string
  +IsPlaceholder(title : string) : bool
}
class Book <<record>> {
  +Title : string
}
class TranslationRun
class OutputBuilder <<static>>

BookReader ..> SourceTitle : title
BookReader ..> Book : creates
TranslationRun ..> Book : title request
OutputBuilder ..> Book : original title, EPUB title
@enduml
```

```plantuml
@startuml
start
:declared title (dc:title / PDF Title);
:trim, collapse whitespace;
if (empty or placeholder?) then (yes)
  :file name without extension;
else (no)
endif
:keep the first non-empty part before " -- ";
if (the part is a placeholder?) then (yes)
  :file name without extension,
  same cut;
endif
if (empty?) then (yes)
  :file name without extension, as it is;
endif
:Book.Title;
if (run: project has a translated title?) then (no)
  if (Book.Title is a placeholder?) then (yes)
    :no title request;
    :title note: type it by hand,
    see the trial's first chunk;
  else (no)
    :title request to the model;
  endif
else (yes)
endif
stop
@enduml
```
