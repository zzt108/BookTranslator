# Drag and drop a book to create a project

Original request (2026-12-06): drag and drop creates a new project if the file is not in a project already.

Follow-up request (2026-12-06): "drag'n'drop and things compatible with it". Split in the backlog
(`.doc/plans-issues.md`) into:

- Drag and drop a book to create a project (this feature).
- Paste a book from the clipboard (small; may go into this feature).
- Drop files on a project's tabs, Drag the output out of the app, Open a book from the Windows shell (low
  priority): separate backlog entries, not part of this feature.

Added on 2026-12-06 (user: "can we include project deletion too?"): the backlog entry "Delete projects that are no
longer needed" is part of this feature.

Suggested first slice (from the backlog): drop on the Projects page in the browser only, next to the existing
`InputFile`, with the duplicate check by content hash. No shell integration, no second app instance.
