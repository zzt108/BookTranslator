# Title and author: unsaved title, author field, output refresh

Picked by the user on 2026-12-07 from `.doc/plans-issues.md` (items 4 and 5 of the backlog recommendation), handled
together because both concern the Source tab's title field.

## Issue: a typed but unsaved translated title is lost when a trial runs (2026-12-07)

The Source tab's translated title field is saved only by **Save**. A trial started without saving does not see the
typed text, proposes its own title and saves it; the field keeps the typed text until the page is reloaded.
Open: warn on unsaved changes when a job is started, save the field on blur, or take the field's value into the job.

## Idea: edited title and author written into the finished output (2026-12-06)

Request: when the project's title or author changes, the finished output EPUB (and PDF) should carry the new values.

Current state: the translated title is editable on the Source tab and goes into the EPUB's `dc:title`, the Markdown
heading and the file name, but only when the output is written again (end of a full run, or "Rebuild from the
chunks" on the Output tab). The authors come only from the source file's metadata; the project has no author field.
There is no PDF output (EPUB and Markdown only).

Open questions (from the backlog):
- Rewrite the output automatically when the field is saved, or is the existing rebuild button enough (with a hint
  that the output is out of date)?
- A project field for the authors (several, in order), proposed from the source and editable? Also an editable
  original title?
- Is this the fix for the issue "Junk title and `Unknown Author` copied from the source metadata"?
- Which other metadata: language, publisher, date, series?

## Related open issue: `Unknown Author` copied from the source metadata (2026-12-06)

The source's only `dc:creator` was `Unknown Author`, copied to the output EPUB as is (found with the "Antwort auf
Hiob" project). The title part of this issue was fixed by "Placeholder title bug"; the author part is open.
