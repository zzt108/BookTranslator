# 001 Folders and subfolders on the Projects tab

Source: `.doc/plans-issues.md`, entry "Folders and subfolders on the Projects tab (2026-12-18)".

User's idea: group projects in folders and subfolders on the Projects tab (for example by author, series or topic).

Open questions from the backlog entry:
- Real folders under `projectsRoot` on disk, or a virtual grouping stored in `settings.json` (a project's folder name
  is its `slug`, and the slug is unique across the root)?
- Real folders: a project is then found by walking the tree, and a slug must stay unique over all of it; moving a
  project between folders is a folder move (refuse for a queued or running project).
- Virtual grouping: no file moves, but a project can be in one place only, or in several (tags)?
- UI: a tree with collapse, or breadcrumbs; drag a project onto a folder; the duplicate book check and the queue see
  all projects whatever the folder.
- Interplay with "Archive and restore projects to Google Drive" and with a project clone (the clone lands in the
  same folder as the original?).
