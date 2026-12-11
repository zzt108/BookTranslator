# Review — Input formats, footnotes and table of contents

Phase 4, 2026-12-11. Branch `feature/input-formats` (commits `e11faa8`, `b81d127`) against `main`.

## 1. Summary & verdict

The feature is complete against `spec.md`: all three new readers, footnotes for EPUB / DOCX / Markdown, the source
TOC in the output EPUB, the label chapter, the book `LayoutHash` and the drift rules are in place, and every rule of
§5 has scenarios. Build green with 0 warnings, **859 / 859 tests green** (`-c Release`).

On the local source books (read-only measurement, §4 "Cost of `LayoutHashOf`"), reading takes at most 713 ms (a
0.6 MB PDF, 778 paragraphs); every EPUB, the 23.9 MB one included, reads in under 70 ms. No cache is needed. The same
run shows the EPUB footnote detection working on real books: *The Case Against Reality* gives 320 notes with 320
marks, *Zhuangzi* 97 / 97; the TOC is found in every EPUB (8–130 entries).

**Verdict: ready to merge after the manual check (task 15)**, with two Medium findings recommended as follow-ups
before merging (R1, R2). Neither breaks existing behaviour; both affect output quality on real books.

## 2. Spec compliance checklist

| Spec item | Status | Note |
|---|---|---|
| §3.1 `Book.Toc`, `TocEntry` | ✅ | |
| §3.2 `StrictText`, `PlainTextReader` | ✅ | R6: BOM-less UTF-16 slips through |
| §3.2 `MarkdownReader`, `FrontMatter` | ✅ | R3: a leading thematic break can swallow text |
| §3.2 `DocxReader` (styles, text boxes, Word TOC, tracked changes, notes, core.xml) | ✅ | R2: inherited heading styles not found |
| §3.2 `HeadingChapters`, `NoteCollector` | ✅ | |
| §3.2 `EpubReader`, `XhtmlBlocks` (entities, ids, notes, nav / NCX, fallback) | ✅ | |
| §3.2 PDF bookmarks | ✅ | |
| §3.3 label chapter, `IsTargetText`, `LayoutHash` | ✅ | |
| §3.3 `FootnoteMarkCheck` in `TranslateAsync` and `CheckEdit`, warning only | ✅ | Extra: `[^n] 3 times` wording |
| §3.3 `EnsureSameLayout` in `CheckEdit` and `OutputBuilder.Write` | ✅ | R4: also reaches Review, Retranslate and metadata save |
| §3.4 `OutputToc.Resolve` | ✅ as specified | R1: the specified mismatch fallback gives poor labels |
| §3.4 `EpubWriter` (nested nav, ids, noteref / aside) and `MarkdownWriter` | ✅ | |
| §3.5 drift (`RunFingerprint`, `RunRestore`, `LayoutHashOf`) | ✅ | `JobService` unchanged: `LayoutHashOf` itself skips the book without a run layout |
| §3.6 extensions and messages | ✅ | |
| §2 file list | ⚠️ | R5: `Chunker.cs` modified, `SourceBlock.cs` and four step files new, not listed |
| §4 `LayoutHashOf` cost measured | ✅ | max 713 ms, see §1 |
| §4 "TOC target in a chunk with a paragraph count mismatch" | ⚠️ | implemented, no scenario (part of R1) |
| `docs/user-guide.md` paragraph on old runs | ✅ | |
| `.doc/rules-overview.md` regenerated, `Meta` green | ✅ | |
| Task 15 manual check | ⏳ | open, user |

Security and resources: DOCX parts load with the default `XmlReader` settings (DTD prohibited); EPUB pages with
`DtdProcessing.Ignore` and no resolver, so no external entity is ever fetched. Every zip and stream is disposed. No
shared state; the readers are pure functions of the file.

## 3. Findings

### R1 — Medium: a TOC label can become a whole body paragraph (`OutputToc.cs`)

`OutputToc.Read` maps a target in a chunk whose translation has another paragraph count to the chunk's first
translated paragraph, and `Resolve` then uses that paragraph's text as the label of an entry whose label equals its
target. That is what §3.4 says, but the result is poor when the target is not the chunk's first paragraph: the label
is the translation of some other paragraph, often a long body paragraph, and every such entry of the chunk gets the
same label and the same link. Mismatched counts happen with local models, so a real book will hit it.

Recommended change (spec §3.4, needs your approval): keep the target as it is (the chunk's first paragraph), but take
the translated paragraph as the label only when the target **is** the chunk's first paragraph (`sources[0]` is the
target, so the text really is its translation, typically a heading opening a chapter). Otherwise use the source
label, as the label chapter already does on a mismatch.

```diff
-When that chunk's translation has the source's paragraph count, the target is the same index in it; otherwise the
-chunk's first paragraph. A label equal to its target takes the translated target paragraph;
+When that chunk's translation has the source's paragraph count, the target is the same index in it; otherwise the
+chunk's first paragraph. A label equal to its target takes the translated target paragraph, on a count mismatch only
+when the target is the chunk's first paragraph (otherwise its source label);
```

Missing tests (same area): the §4 edge case "TOC target in a chunk with a paragraph count mismatch → the chunk's
first paragraph" has no scenario. Add two under `Output.Toc`: mismatch with the target first in the chunk (translated
label, link to the chunk's first paragraph) and mismatch with the target later in the chunk (source label, same link).

### R2 — Medium: DOCX custom heading styles are not headings (`DocxReader.cs`, `Styles`)

A style is a heading only by its own `w:name` (`heading N`) or its own `w:pPr/w:outlineLvl`. Word writes only the
properties that differ from the base style, so a custom style such as "Chapter title" **based on** `Heading 1`
(`w:basedOn`) carries no `outlineLvl` of its own and is not recognised. Manuscripts often use such styles; the whole
book then becomes one chapter with an empty TOC. A paragraph-level `w:outlineLvl` (direct formatting) is not read
either.

Recommended: resolve the `w:basedOn` chain (with a cycle guard) for the outline level; optionally also read a direct
`w:outlineLvl` in the paragraph's `w:pPr`. The rule wording ("by its style's built-in name or outline level") already
covers an inherited level, so only an example row is added to `Reading.HeadingChapters`: style `Chapter` based on
`Heading1` (named `heading 1`) → new chapter.

### R3 — Low: a Markdown file starting with a thematic break loses text (`FrontMatter.cs`)

(Flagged in task 2.) A file whose first line is `---` and which has another `---` line later (a second thematic
break, or the underline of a setext `##` heading) is read as front matter: everything up to the second `---` is cut
off silently. §3.2 specifies exactly this, so it is a spec gap, not a deviation. Rare, but the loss is silent.

Recommended: take the block as front matter only when every non-blank line in it looks like YAML (`key:` at the start
of the line, an indented line, a `- item` line, or a `#` comment); otherwise there is no front matter and the file is
parsed whole. One example row under `Reading.MarkdownParagraphs`: `"---\nintro\n\ntext\n---\nmore"` → `"intro"`,
`"text"`, `"more"`.

### R4 — Low: the "reset the run" refusal now reaches more places for books

`EnsureSameLayout` was a no-op for books (`LayoutHash` was null). Now that books have a layout, every existing caller
applies to them too, so after a chunking change (chunk size, PDF pages per chapter, source language, or a new app
version that reads the book differently) these refuse with "The chunks of the source changed since the run started;
reset the run.":

- the Review tab (`ProjectService.ReviewAsync`, `ProjectService.cs:157`) — not named in §3.3;
- saving an edit (`BookSource.CheckEdit`) and rebuilding the output (`OutputBuilder.Write`) — as specified;
- translating one chunk again (`TranslationRun.RetranslateAsync`, `TranslationRun.cs:226`) — not named in §3.3;
- saving the title or the authors on the Source tab when an output exists (`ProjectMetadata.Save` →
  `WriteOutput`) — not named in §3.3.

The refusal itself is right and safer than before: until now a book with a changed chunk size showed chunk N next to
the stored translation of the *old* chunk N, and a rebuild glued old translations onto new chunk ids (missing or
doubled text). String tables already behave this way. Three rough edges remain:

1. The message names only "reset the run", but when the cause is a changed setting, `Restore settings` fixes it too
   and keeps the translation.
2. The metadata save stores the new title first and then fails on the output, so the title is saved but the output is
   not rewritten, and the user sees an error.
3. One chunk size change is listed twice among the changed settings (`ChunkWords` and `SourceLayout`).

Recommended: only (1): `EnsureSameLayout` says "…; restore the previous settings or reset the run." The existing
scenarios check the substring "reset the run" and stay green. (2) and (3) are accepted as they are (same as string
tables).

### R5 — Info: files changed outside the spec's §2 list

- `src/BookTranslator.Core/Books/Chunker.cs` — `Chunk` gets `Sources` (source paragraph index per chunk paragraph).
  The cut itself is unchanged: the same pieces in the same order. Its only production caller is `BookSource.Load`;
  the `Chunking` scenarios are green. Recorded in the done note of task 11.
- `src/BookTranslator.Core/Books/SourceBlock.cs` — the block type shared by the readers (task 3 done note).
- Tests: `DocxSteps.cs`, `EpubSteps.cs`, `PdfSteps.cs`, `TocChunkingSteps.cs` are new instead of extending
  `ChunkingSteps.cs` / `BookArgumentTransformations.cs`. Each new phrase has its reason in a done note.

No action needed; the deviations are small and documented.

### R6 — Low: a `.txt` saved as UTF-16 without BOM is accepted as garbage (`StrictText.cs`)

UTF-16 without a byte order mark is valid UTF-8 (its `00` bytes are valid characters), so it is read as text with a
NUL after every letter instead of being refused. Notepad always writes the BOM, so it is rare.

Recommended: refuse a text that holds U+0000 with the same message. One row under `Projects.Storage`:
`41 00 42 00` → refused "not UTF-8 text".

## 4. Recommended follow-ups

| # | Finding | Effort | Recommendation |
|---|---|---|---|
| 1 | R1 label fallback + two scenarios | small | do before merge (spec §3.4 wording to approve) |
| 2 | R2 inherited heading styles | small | do before merge |
| 3 | R3 stricter front matter | small | do, or park in `plans-issues.md` |
| 4 | R4 message names "restore settings" | tiny | do |
| 5 | R6 refuse NUL characters | tiny | do, or park |
| 6 | Task 15 manual check | user | before merge |

Accepted follow-ups go back to Phase 2 as new tasks in `todo.md`.

## 5. Diagrams (as built)

Reading: as in the spec, plus the shared `SourceBlock`. Deviations marked.

```plantuml
@startuml
skinparam componentStyle rectangle
package "BookReader.Read (by extension)" {
  [EpubReader] --> [XhtmlBlocks]
  [DocxReader] --> [HeadingChapters]
  [MarkdownReader] --> [HeadingChapters]
  [MarkdownReader] --> [FrontMatter]
  [MarkdownReader] --> [StrictText]
  [PlainTextReader] --> [StrictText]
  [PDF + bookmarks (in BookReader)] as Pdf
}
[SourceBlock] as Block
[XhtmlBlocks] ..> Block
[HeadingChapters] ..> Block
note right of Block : not in spec 2 (R5)
[EpubReader] --> [NoteCollector]
[HeadingChapters] --> [NoteCollector]
[NoteCollector] --> [Book]
[PlainTextReader] --> [Book]
Pdf --> [Book]
note bottom of [DocxReader] : R2 - heading only by own\nstyle name or outline level
note bottom of [FrontMatter] : R3 - leading thematic break\nread as front matter
@enduml
```

Output: the TOC resolution with the paragraph count mismatch (R1).

```plantuml
@startuml
start
:OutputBuilder.Write;
:EnsureSameLayout;
:body chapters without the label chapter;
:OutputToc.Resolve;
if (chunk of the target translated?) then (yes)
  if (same paragraph count?) then (yes)
    :target = same index;
    :label = translated target or label chapter line;
  else (no)
    :target = first paragraph of the chunk;
    :label = first translated paragraph of the chunk;
    note right: R1 - may be a long body paragraph\nproposed: source label unless the target\nis the chunk's first paragraph
  endif
else (no)
  :entry left out;
endif
:EpubWriter.Write with nested nav, ids, noteref and aside;
:MarkdownWriter with notes as [^n]: text;
stop
@enduml
```

Where the layout check now applies to books (R4).

```plantuml
@startuml
skinparam componentStyle rectangle
[TranslationSources.EnsureSameLayout] as Ensure
[BookSource.CheckEdit\n(save edit)] --> Ensure
[OutputBuilder.Write\n(rebuild, run end)] --> Ensure
[ProjectService.ReviewAsync\n(Review tab)] --> Ensure
[TranslationRun.RetranslateAsync] --> Ensure
[ProjectMetadata.Save\n(title, authors)] --> [OutputBuilder.Write\n(rebuild, run end)]
note right of Ensure : run layout differs ->\n"reset the run"\n(R4: Review, Retranslate and\nmetadata save not named in spec 3.3)
@enduml
```
