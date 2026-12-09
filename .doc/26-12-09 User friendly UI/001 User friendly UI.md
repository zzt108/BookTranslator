# 001 — User friendly UI

Reported 2026-12-09 by the user:

> * The UI is cluttered. especially the dashboard.
> * Projects should be possible to sort by name and creation date
> * pls create a user friendly UI

## Observed state (2026-12-09, v1.14)

- Dashboard (`Components/Pages/Dashboard.razor`): five stacked sections of equal weight (Engine, Resources, Job,
  Queue, unfinished runs as loose cards below the queue). Every section is a full-width card or heading, so the page
  reads as a long log of status blocks; the work (job, queue) sits below the machine state (engine, VRAM, RAM).
- Projects (`Components/Pages/Projects.razor`): a large dropzone first, then a bullet list of
  `Title — From → To`, always sorted by title (`ProjectStore.List()`). No creation date exists:
  `TranslationProject` has no timestamp.
- Styling (`wwwroot/app.css`, 32 lines): browser-default buttons, no spacing scale, no visual hierarchy.

## Decisions (agreed 2026-12-09)

- **A — Dashboard layout:** two columns. Wide left column = the work: "Now translating" (running job with
  progress bar; when idle, the last outcome on one line), the queue, then the unfinished runs that are not queued as a
  compact list. Narrow right column = "System": engine state as a coloured label with a Stop link, VRAM and RAM as
  bars. Queue row actions (move up/down, remove, retry) go into a per-row menu; long explanatory sentences move into
  tooltips. Razor + CSS only; services unchanged.
- **B — Projects list:** a table (Name · Languages · Created) with a name filter, sortable by clicking the Name and
  Created headers, both directions. New nullable `CreatedAt` (UTC) in `project.json`, set by
  `ProjectStore.CreateFrom`; for older projects the store returns the project folder's creation time instead, without
  writing it back. Sorting logic lives in Core (testable); the chosen sort is kept in the browser's `localStorage`.
- **Upload on Projects — option 2:** the large dropzone is replaced by an "Add books" button (opens the file picker)
  plus whole-page drop: files can be dropped anywhere on the Projects page, and a drop highlight appears only while
  dragging. A short muted hint line tells that dropping works. Duplicate handling is unchanged.
- **C — Visual style:** no component library. `wwwroot/app.css` is rewritten around design tokens (CSS variables for
  colours, spacing, radius), styled buttons, one card and table style, light and dark mode. Applies to every page.

## Out of scope (parked)

- Reworking the Project page tabs (Source … Output) and the Setup page beyond what the new CSS gives them.
