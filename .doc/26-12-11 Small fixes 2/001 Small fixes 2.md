# Small fixes 2

Two items from `.doc/plans-issues.md`, taken together (decided 2026-12-11):

1. **The job ETA stands still between chunks and shows no finish time.** The job line shows an ETA that does not follow
   the run, and only as a duration. Expected: an ETA that counts down, plus the finish time, e.g.
   `ETA 1 h 1 min (~14:35)`. Decision: option B (fix the measurement and the display, not only add the finish time).
2. **Unsaved changes of the other Source tab fields are not seen by a job.** Languages, chunk size, PDF pages and
   profile are saved only by **Save**. Decision: option A (a warning, no blocking, no auto-save).

Left out on purpose: "App logs split between two folders" (the app cannot see the MSIX redirection; the real fix is a
log root outside `%LOCALAPPDATA%`, which needs its own design). It stays in the backlog.
