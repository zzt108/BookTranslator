# Spec — Output file name limited by the full path length

Input: `001 Output path length.md`. Agreed in Phase 1 on 2026-12-06 (decisions: option A, 240-character full path
measured on the Markdown temp file, a floor with a warning instead of an error, Example Mapping yes).

## 1. Context & Goal

`OutputName.Stem` cuts the output file name at 150 characters whatever folder the file goes into. With a long
projects root (OneDrive: the output folder was 114 characters) the full path of the EPUB was 264 characters, over
the Windows `MAX_PATH` limit (260 including the terminating NUL, so 259 usable). .NET writes such a path without
complaint, but programs that are not long-path aware (Calibre) get the file through its 8.3 alias (`HU-JBV~1.EPU`)
and refuse the three-letter extension.

Goal: the name limit takes the output folder into account, so that the full path of every file the output builder
writes, the Markdown temp file included, stays within **240 characters**. The 20 characters left below 259 are
headroom for copies into a subfolder and for temp names added by other programs. The 150-character cap stays for
short folders. A folder so long that even a short name does not fit is reported, not refused.

After the fix a rebuild writes the shorter name, and the existing output cleanup removes the old, too long files.

Out of scope: the length of the source file's path (`source\<uploaded name>`, only read by the app itself), the
project slug, cause 2 of the backlog entry (source metadata), checking the path anywhere other than the output.

## 2. Affected Files

Modify:
- `src/BookTranslator.Core/Books/OutputName.cs` — `Stem` gets a `maxLength` parameter; new `MaxLengthFor(folder)`
  and the constants `MaxFullPath`, `MinLength`.
- `src/BookTranslator.Core/Translation/ChunkedBook.cs` — `OutputBuilder.Write` computes the limit from the output
  folder and reports a full path over the limit; `OutputFiles` gets `string? PathNote`.
- `src/BookTranslator.App/Services/JobService.cs` — logs `PathNote` as a warning, next to `NotDeleted`.
- `src/BookTranslator.App/Services/ProjectService.cs` — the same in `RebuildOutputAsync`.
- `tests/BookTranslator.Specs/Features/Output.feature` — new rule `Output.PathLength`.
- `tests/BookTranslator.Specs/Steps/OutputSteps.cs` — steps for the rule (an output folder of a given length,
  a real nested folder for the rebuild scenario).
- `.doc/rules-overview.md` — regenerated.
- `.doc/plans-issues.md` — cause 1 of "Output EPUB cannot be opened in Calibre…" marked as done by this bug; cause 2
  stays open.

Create: nothing.

## 3. Architecture & Data Flow

### Names

```csharp
public static class OutputName
{
    public const int MaxLength = 150;    // unchanged: the cap for short folders
    public const int MaxFullPath = 240;  // the longest full path the builder writes
    public const int MinLength = 30;     // the floor: never cut below this

    /// The stem limit for files written into <paramref name="folder"/>:
    /// min(MaxLength, MaxFullPath - full folder path - 1 - LongestSuffix.Length), at least MinLength.
    public static int MaxLengthFor(string folder);

    /// Unchanged rules, with maxLength in place of the fixed MaxLength.
    /// maxLength below MinLength → ArgumentOutOfRangeException.
    public static string Stem(string languageCode, string? translatedTitle, string originalTitle,
                              string fallbackTitle = "", int maxLength = MaxLength);
}
```

- `LongestSuffix` (private) is `".md" + AtomicFile.TempExtension` (`.md.tmp`, 7 characters): the Markdown is written
  to `<stem>.md.tmp` first and then moved, so that is the longest name the builder ever creates. The EPUB
  (`.epub`, 5 characters) always fits when the temp file fits.
- The folder is measured with `Path.GetFullPath`, so a relative projects root does not under-count. Lengths are in
  UTF-16 code units, which is what `MAX_PATH` counts.
- Examples: folder 114 → 240 − 114 − 1 − 7 = **118**; folder 50 → 182 → capped at **150**; folder 210 → 22 →
  raised to **30**.
- `Stem` keeps its order of shortening: the bracketed original title goes first, then the title is cut at a whole
  word, never inside a surrogate pair. Only the number changes.
- `MinLength` 30 leaves at least 24 characters of title after the longest prefix in use (`und - `, 6 characters).
- SOLID: `OutputName` stays a pure function of strings (single responsibility: the name); it does not touch the
  file system. `MaxLengthFor` only does string arithmetic on the folder path, it does not check that it exists.

### Output builder

```csharp
/// PathNote: why the full path of the output is over OutputName.MaxFullPath; null when it is not.
public sealed record OutputFiles(string Epub, string Markdown, IReadOnlyList<string> NotDeleted,
                                 string? PathNote = null);
```

`OutputBuilder.Write`:

1. `var limit = OutputName.MaxLengthFor(paths.Output);`
2. `var stem = OutputName.Stem(code, project.TranslatedTitle, book.Book.Title, fallback, limit);`
3. Writes the Markdown and the EPUB as today, deletes the other `.epub` / `.md` files as today (this is what removes
   an old, too long name after the fix).
4. If `Path.GetFullPath(markdown).Length + AtomicFile.TempExtension.Length > OutputName.MaxFullPath`: `PathNote` =
   `"The output folder is too long: the full path of the output is <n> characters, over 240; programs that are not
   long-path aware (Calibre) may not open it. Move the projects root to a shorter folder."` This happens only when
   the floor of 30 was used and the name really is that long.

`JobService` (after a run) and `ProjectService.RebuildOutputAsync` log `PathNote` as a warning, the same way as
`NotDeleted`. No UI change: the Output tab shows the file name as today.

### Data flow

`AppSettings.ProjectsRoot` → `ProjectPaths.Output` → `OutputName.MaxLengthFor` → `OutputName.Stem` →
`ProjectPaths.OutputFile` → `AtomicFile` / `EpubWriter` → `DeleteOthers` → `OutputFiles` (with `PathNote`) → log.

## 4. Edge Cases & Risks

- **Short folder:** the limit is 150, the behaviour is exactly as before; all existing `Output.FileName` scenarios
  keep passing unchanged (they call `Stem` without `maxLength`).
- **Very long folder (over ~200 characters):** the name is cut to 30 characters, the files are written, a warning is
  logged. Never an exception from the length check: losing the output would be worse than an external program not
  opening it.
- **Title shorter than the limit:** nothing is cut, no warning, even in a long folder.
- **Old output with the too long name:** the next rebuild or run writes the new name and `DeleteOthers` removes the
  old one. .NET deletes the long path without problems. If the old file is open in a reader, it stays and is listed
  in `NotDeleted`, as today.
- **Projects root moved later** (setting changed): the limit is computed at every write, so the next rebuild adapts.
- **Two titles that differ only after the cut point:** same name, but each project has its own output folder; no
  clash (as in the original spec).
- **Non-BMP characters (emoji) in the title:** counted as two code units, like Windows counts them; the cut never
  splits a surrogate pair (existing `Cut`).
- **Relative projects root:** measured after `Path.GetFullPath`.
- **`Stem` called with `maxLength` below 30:** `ArgumentOutOfRangeException` (a programming error, `MaxLengthFor`
  never returns that).
- **Concurrency / memory:** none new; the builder runs as today, one job at a time per project.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (agreed 2026-12-06). Rule description below approved by the user on 2026-12-06.

`Output.FileName` is **not changed**: its "longer than 150 characters" still holds as the cap. The folder-dependent
limit gets its own rule, so the name format and the path limit can be read and tested separately.

**`Output.PathLength` (new):** The full path of every file the output is written to, its temporary file included,
stays within 240 characters: in a long output folder the name is shortened the same way as a name over 150
characters, but not below 30 characters; when even that does not fit, the files are still written and a warning
says the folder is too long.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Output.PathLength` | New | output folder of 50 characters → name limit 150 | — | `Output.feature` |
| | | output folder of 114 characters → name limit 118 | — | |
| | | output folder of 210 characters → name limit 30 | — | |
| | | output folder of 114 characters, "hu", translated title of 40 words "alpha", original "The Hobbit" → "hu - " + 19 × "alpha" (118 characters, no brackets) | — | |
| | | output folder of 114 characters, "hu", "A hobbit", "The Hobbit" → "hu - A hobbit (The Hobbit)" (nothing cut) | — | |
| | | project whose output folder is 114 characters long, translated title of 40 words; rebuild → the full path of the Markdown temp name is at most 240 characters, no path warning | — | |
| | | same project, the output folder holds the EPUB and Markdown of the old 150-character name; rebuild → only the new files remain | — | |
| | | project whose output folder is 210 characters long, translated title of 40 words; rebuild → EPUB and Markdown written, name 30 characters, a path warning | — | |

Step notes for Phase 3: the limit examples are pure (`MaxLengthFor` on a made-up folder string of the given length,
e.g. `C:\` padded with `x`), so they need no real folder. The rebuild examples need a real output folder of the
given length: the step nests padding folders under the temp projects root until `Output` has that length (.NET
creates and deletes such paths without problems).

Not covered by scenarios: the warning log entries in the App (as in the previous feature). Checked by hand in Phase
3: rebuild the "Antwort auf Hiob" project in the OneDrive projects root, check that the old 149-character files are
gone and the new EPUB opens in Calibre.

## 6. Diagrams

```plantuml
@startuml
class OutputName <<static>> {
  +MaxLength : int = 150
  +MaxFullPath : int = 240
  +MinLength : int = 30
  +MaxLengthFor(folder : string) : int
  +Stem(languageCode, translatedTitle, originalTitle, fallbackTitle, maxLength) : string
}
class OutputBuilder <<static>> {
  +Write(book, project, paths) : OutputFiles?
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
OutputBuilder ..> OutputName
OutputBuilder ..> ProjectPaths
OutputBuilder ..> OutputFiles : creates
OutputName ..> AtomicFile : longest suffix ".md.tmp"
note right of OutputName : pure string arithmetic,\nno file system access
@enduml
```

```plantuml
@startuml
start
:limit = OutputName.MaxLengthFor(paths.Output);
note right
  min(150, 240 - folder - 1 - 7)
  at least 30
end note
:stem = OutputName.Stem(code, translated, original, fallback, limit);
:write <stem>.md (via <stem>.md.tmp) and <stem>.epub;
:delete other *.epub / *.md in the output folder;
if (full path of <stem>.md.tmp > 240?) then (yes)
  :PathNote = "output folder too long";
else (no)
endif
:return OutputFiles;
:App logs NotDeleted and PathNote as warnings;
stop
@enduml
```
