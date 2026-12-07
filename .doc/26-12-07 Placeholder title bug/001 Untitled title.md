# A trial proposed "Névtelen" (Untitled) as the translated title

Reported by the user on 2026-12-07 with the "The Holotropic Mind" project
(`the-holotropic-mind-stanislaw-grof-2011-unknown-publisher-f1`, a PDF, English → Hungarian).

The user ran a trial on a project with an empty translated title, and the translated title became `Névtelen`.
The user recalls that the project had a translated title before, which was replaced.

## Findings

- The PDF's metadata title is the placeholder `Untitled` (both `/Title(Untitled)` in the info dictionary and
  `<dc:title>Untitled</dc:title>` in the XMP).
- `BookReader.ReadPdf` falls back on the file name only for an empty or whitespace title, so `Book.Title` is
  `Untitled`. `BookReader.ReadEpub` has the same rule for `dc:title`.
- `TranslationRun.ProposeTitleAsync` sends that title to the model, which translates it faithfully to `Névtelen`;
  `TitleAnswer.Accept` accepts it (one short line) and the run saves it in `project.json` at once.
- The output of the full run is named `hu - Névtelen (Untitled).epub` / `.md`, and its EPUB title is `Névtelen`.

## Timeline (app log and file times, 2026-12-07)

| Time | Event |
|---|---|
| 01:08 | Project created (`source/`) |
| 01:24:18 | First trial starts |
| 01:24:21 | `project.json` written: the title proposal (`Névtelen`) |
| 01:26:52 | Trial done (3/121) |
| 01:27:47–03:23:59 | Full run, output written as `hu - Névtelen (Untitled)` |
| 10:03 | Trial again; `project.json` is not written |

The code proposes a title only when both the job's project and the saved `project.json` have none, and no other
code path writes the translated title. So the saved title was empty before 01:24. A title typed into the Source tab
but never saved with **Save** would look exactly like the reported case: the field keeps the typed text while the
trial saves its own proposal, and the typed text is lost when the page is reloaded.

The book had two earlier projects, both deleted to the Recycle Bin at 01:08 on 2026-12-07
(`…-f1`, `project.json` 00:32, and `…-f1-2`, `project.json` 00:38). Both hold `"translatedTitle": null`, and the
app log of 2026-12-06 has no entry for the book. No saved translated title of this book has been found anywhere.

## Expected

- A placeholder metadata title (`Untitled` and similar) is treated as no title.
- A translated title the user has typed is never replaced by a proposal.

Related backlog entry: "Junk title and `Unknown Author` copied from the source metadata" (`.doc/plans-issues.md`).
