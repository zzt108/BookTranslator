# Review — Placeholder and catalogue titles in the source metadata

Phase 4, 2026-12-07. Branch `bug/placeholder-title` against `main` (working tree, nothing committed yet).
Inputs: `spec.md`, `todo.md`, `git diff main`.

## 1. Summary & Verdict

**Verdict: accept.** The change does what the spec asks, in the places the spec names, and nothing else.
`SourceTitle` is a small pure function, `BookReader` lost its two copies of the fallback, the run skips the title
request for a placeholder title and says why, and the "Last job" card shows the title note.

- `dotnet build BookTranslator.slnx`: 0 warnings, 0 errors.
- `dotnet test BookTranslator.slnx`: 233/233 green, `Meta` included.
- `.doc/rules-overview.md`: `Reading.SourceTitle` ✅ with 2 scenarios / 13 examples; `Translation.Title` ✅ 16 / 24.

No High or Medium findings. Two Low findings (one is a gap in the spec itself), the rest are test nits that a
Phase 5 test review would also pick up. Task 6 (manual check by the user) is still open.

## 2. Spec Compliance Checklist

| Spec item | Status | Note |
|---|---|---|
| §2 `SourceTitle.cs` created, `Resolve` + `IsPlaceholder` | ✅ | `partial` because of `[GeneratedRegex]` (done note 1) |
| §3 step 1: trim, collapse whitespace | ✅ | `Regex.Replace(declared ?? "", @"\s+", " ").Trim()` |
| §3 step 2: empty or placeholder → file name | ✅ | |
| §3 step 3: cut at ` -- `, first non-empty part | ✅ | `Split(" -- ", TrimEntries)`; `Dune--Messiah` untouched |
| §3 step 4: empty result → bare file name | ✅ | `first ?? fileName` |
| `IsPlaceholder`: whole title, IgnoreCase + CultureInvariant, the listed words | ✅ | `^(untitled( document\|[- ]\d+)?\|unknown\|no title\|title\|document)\z` |
| `BookReader.ReadEpub` / `ReadPdf` use `Resolve` | ✅ | EPUB no longer trims before, `Resolve` does |
| `TranslationRun`: no request for a placeholder, note with the title | ✅ | Text matches §3 word for word |
| `JobPanel.razor`: note under the counters, class `warning` | ✅ | `.warning` exists in `app.css`; also shows the "dropped" / "failed" notes |
| `JobService` keeps logging the note | ✅ | Unchanged (`JobService.cs:228`) |
| No migration of saved titles; `RunFingerprint` untouched | ✅ | |
| §5 `Reading.SourceTitle`: description and 13 examples | ✅ | All 13 rows present, split into EPUB / PDF outlines |
| §5 `Translation.Title`: description sentence + 2 scenarios | ✅ | |
| §5 new steps (`source file is named`, `source book is read`, `book title is`) | ✅ | Reasons given in the spec |
| §2 `.doc/plans-issues.md`: title part done, author part open | ✅ | Plus three new backlog entries found while debugging (logs, empty file, unsaved title) |
| Task 6 manual check | ⏳ | Waiting for the user |

## 3. Findings

### F1 — Low — A placeholder followed by a catalogue tail stays a placeholder

`Resolve` checks for a placeholder **before** the ` -- ` cut (as spec §3 orders it). A metadata title like
`Untitled -- Stanislaw Grof -- 2011` is not a placeholder as a whole, so it is cut to `Untitled`, and the good file
name is never used. The run then reports "no usable title" although the file name had one.

The spec also says that "only a file name that is itself a placeholder can produce such a title"; this case is a
second way. Not seen in the library, so Low.

Fix (small): after the cut, if the result `IsPlaceholder`, fall back to the file name (with the same cut). One more
example row: `"Untitled -- Stanislaw Grof"` / `"Grof.pdf"` → `"Grof"`.

### F2 — Low — Part of the placeholder list and of `Resolve` is not covered by an example

Covered: `Untitled`, `untitled` with edge spaces, `Untitled-1`, `Untitled 23`, `Unknown`, empty, null.
Not covered: `Untitled Document`, `No title`, `Title`, `Document`, whitespace inside the title being collapsed
(e.g. `"The\n  Hobbit"` → `"The Hobbit"`), and step 4 (` -- .pdf`). Removing any of these from the code would leave
the suite green. Each is a one-row addition to the existing outlines.

### F3 — Nit — The EPUB outline never varies the file name

All EPUB rows use `"book.epub"`, which is also the project's default `SourceFile`. The `the source file is named`
step is therefore only really exercised by the PDF rows. A row such as `"Unknown"` / `"Hiob.epub"` → `"Hiob"`
would prove the EPUB path reads the name too.

### F4 — Nit — The PDF step silently overrides a non-`.pdf` name

`GivenSourcePdf` replaces any name not ending in `.pdf` with `book.pdf`. A scenario that names the file
`"Grof.epub"` and then builds a PDF gets `book.pdf` without a hint. Harmless today; a failing guard (or a comment)
would make a mistake visible.

### F5 — Info — The "Last job" note is not covered by an automated test

UI only, as the spec planned; covered by the manual check (task 6).

## 4. Recommended Follow-ups

1. F1 + F2 + F3: one small task each in `todo.md` (code change for F1, example rows for all three). Suggested to do
   them now, before the manual check, since F1 changes `Resolve`.
2. F4: optional.
3. `.doc/plans-issues.md` "In progress" line: update to "Phase 4 done, manual check next" (done with this review).

## 5. Diagrams (as built)

The as-built design matches the spec's diagrams. The one point to call out is the order in `Resolve` (F1):
the placeholder check runs only on the declared title before the cut, not on the result of the cut.

```plantuml
@startuml
component "BookReader" as BR
component "SourceTitle" as ST
component "TranslationRun" as TR
component "OutputBuilder" as OB
component "JobService" as JS
component "JobPanel.razor" as JP

BR --> ST : Resolve(declared, path)
TR --> ST : IsPlaceholder(Book.Title)
BR ..> TR : Book.Title
BR ..> OB : Book.Title (original, EPUB title)
TR --> JS : RunResult.TitleNote
JS --> JP : LastOutcome.Result.TitleNote
JS ..> JS : log the note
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
note right
  As built: no placeholder check
  after the cut (F1)
end note
if (no part left?) then (yes)
  :file name without extension, as it is;
endif
:Book.Title;
if (run: project has a translated title?) then (no)
  if (Book.Title is a placeholder?) then (yes)
    :no title request;
    :title note: "no usable title ...";
  else (no)
    :title request to the model;
  endif
else (yes)
endif
:RunResult.TitleNote -> log + "Last job" card;
stop
@enduml
```
