# Review — Output file name limited by the full path length

Phase 4, 2026-12-06 (second pass, after the test-review follow-ups of todo tasks 6–9). Branch `bug/output-name-path-length`, compared with its base `feature/output-name` (`795093f`).
The change is uncommitted in the working tree (9 modified files, this folder untracked).

## 1. Summary & Verdict

`OutputName.MaxLengthFor(folder)` computes the stem limit from the output folder (`min(150, 240 − folder − 1 − 7)`,
at least 30), `OutputName.Stem` takes it as an optional `maxLength`, `OutputBuilder.Write` uses it and reports a too
long full path in `OutputFiles.PathNote`, and `JobService` / `ProjectService` log that note as a warning. The new rule
`Output.PathLength` has 6 scenarios (8 examples), all green.

Build: green, 0 warnings, 0 errors. Tests: `dotnet test BookTranslator.slnx` — 200 passed, 0 failed, 0 skipped (the
`Meta` scenarios included; `.doc/rules-overview.md` lists `Output.PathLength`, ✅ 6 / 8).

Second pass: the production code is unchanged since the first pass; tasks 6–9 touched tests only. Build and the
200 tests were run again today (0 warnings, 0 failed).

**Verdict: approved, with the manual check (todo task 5) still open.** The implementation matches the spec; no
logic error, leak or concurrency issue found. The findings are minor (test coverage, commit scope).

## 2. Spec Compliance Checklist

- [x] `MaxFullPath = 240`, `MinLength = 30`, `MaxLength = 150` unchanged (§3).
- [x] Longest suffix is `".md" + AtomicFile.TempExtension` (7); the EPUB is written directly by `EpubWriter`
      (`File.Create`, no temp name), so `.md.tmp` really is the longest name the builder creates.
- [x] `MaxLengthFor` measures `Path.GetFullPath(folder)` and does no file system access (§3).
- [x] `Stem` keeps its shortening order (brackets first, then a whole-word cut); `maxLength < MinLength` throws
      `ArgumentOutOfRangeException` (§3, §4).
- [x] `OutputFiles` gets `string? PathNote = null`; the note text matches §3, with the actual length.
- [x] The note is computed after writing and after `DeleteOthers`; the length check never throws (§4).
- [x] `JobService` and `ProjectService.RebuildOutputAsync` log `PathNote` as a warning with the project slug, next to
      `NotDeleted` (§3).
- [x] Existing `Output.FileName` scenarios unchanged and green (§4, §5).
- [x] Rule `Output.PathLength` with the approved description and all 8 examples of §5 (the 210-character one asserts
      the exact 28-character name instead of "at most 30": the whole-word cut gives 28).
- [x] `.doc/rules-overview.md` regenerated; `.doc/plans-issues.md` marks cause 1 as done, cause 2 stays open (§2).
- [ ] Manual check in Calibre with the OneDrive projects root (§5, todo task 5) — not done yet.

## 3. Findings

| # | Severity | Finding |
|---|---|---|
| F1 | Low | `.doc/plans-issues.md` also holds four new, unrelated *Ideas* entries (app icon, edited title and author in the output, Word / Markdown / text sources, modest formatting). They are not part of this bug. |
| F2 | Low | The guard `maxLength < MinLength → ArgumentOutOfRangeException` in `Stem` (spec §4) has no scenario. |
| F3 | Resolved | The old-files scenario was green without the fix. Task 6 added the exact name assertion (`hu - ` + 19 × `alpha`); the scenario is now red without `MaxLengthFor` in `OutputBuilder.Write` (todo done notes). |
| F4 | Info | The step `the project's output folder is {int} characters long` replaces `RunContext.Paths`, so it must come before any step that writes into the project. The step's doc comment says so; nothing enforces it. All current scenarios use it first. |
| F5 | Info | The warning log entries in the App have no automated test (accepted in spec §5). |

Details:

- **F1.** If this bug is committed as one commit, those entries ride along with a `fix:` commit and are hard to find
  later. Recommendation: commit them separately (`docs(backlog): …`), before or after the fix commit.
- **F2.** `MaxLengthFor` never returns less than 30, so the guard only catches a programming error. Recommendation:
  one scenario row (`maxLength` 29 → error) under `Output.PathLength`, or leave it as is; it is cheap either way.
- **F4.** Good enough for the test code; a guard (fail when the project folder already exists) would make a wrong
  step order fail loudly instead of silently writing into the wrong folder. Not needed now.

Boundary check, for the record: in the 114-character scenario the full temp path is 114 + 1 + 118 + 7 = **240**,
exactly at the limit. Since task 8 the scenario asserts exactly 240 with a literal `.tmp`, independent of
`AtomicFile.TempExtension`. The 210-character scenario asserts the exact name and the 246-character warning.

## 4. Recommended Follow-ups

1. **Task 5 (manual check)** — rebuild "Antwort auf Hiob" in the OneDrive projects root: old 149-character files gone,
   new EPUB path ≤ 240, opens in Calibre, no path warning. Required before closing the bug.
2. **F1** — split the unrelated backlog entries into their own docs commit.
3. **F2** — optional: a scenario for the `maxLength` guard.
4. Cause 2 of the backlog entry (source metadata passed through as it is) stays open; the new *Ideas* entry "Edited
   title and author written into the finished output" asks whether it is the fix for it.

## 5. Diagrams (as built)

The as-built design matches the spec diagrams. The only difference is a private helper `PathNoteFor(markdown)` in
`OutputBuilder`, which computes the note unconditionally; it can only fire when the floor of 30 was used, so the
behaviour is the one the spec describes.

```plantuml
@startuml
class OutputName <<static>> {
  +MaxLength : int = 150
  +MaxFullPath : int = 240
  +MinLength : int = 30
  -LongestSuffix : string = ".md.tmp"
  +MaxLengthFor(folder : string) : int
  +Stem(languageCode, translatedTitle, originalTitle, fallbackTitle, maxLength) : string
}
class OutputBuilder <<static>> {
  +Write(book, project, paths) : OutputFiles?
  -PathNoteFor(markdown : string) : string?
  -DeleteOthers(folder, keep) : IReadOnlyList<string>
}
class OutputFiles <<record>> {
  +Epub : string
  +Markdown : string
  +NotDeleted : IReadOnlyList<string>
  +PathNote : string?
}
class ProjectPaths {
  +Output : string
  +OutputFile(stem, extension) : string
}
class AtomicFile <<static>> {
  +TempExtension : string = ".tmp"
}
class JobService
class ProjectService
OutputBuilder ..> OutputName
OutputBuilder ..> ProjectPaths
OutputBuilder ..> AtomicFile
OutputBuilder ..> OutputFiles : creates
OutputName ..> AtomicFile : longest suffix
JobService ..> OutputFiles : logs PathNote
ProjectService ..> OutputFiles : logs PathNote
note right of OutputName : pure string arithmetic,\nno file system access
note bottom of OutputBuilder : PathNoteFor is the only\naddition to the spec design
@enduml
```

```plantuml
@startuml
start
:limit = OutputName.MaxLengthFor(paths.Output);
:stem = OutputName.Stem(code, translated, original, fallback, limit);
:AtomicFile.WriteAllText(<stem>.md) via <stem>.md.tmp;
:EpubWriter.Write(<stem>.epub) directly;
:DeleteOthers(output folder, [epub, markdown]);
:PathNoteFor(markdown);
if (full path + ".tmp" > 240?) then (yes)
  :PathNote = "The output folder is too long: ...";
else (no)
  :PathNote = null;
endif
:return OutputFiles;
:JobService / ProjectService log NotDeleted and PathNote as warnings;
stop
@enduml
```
