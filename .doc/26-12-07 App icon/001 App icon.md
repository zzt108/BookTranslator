# An icon for the app, the tray included (2026-12-06)

Copied from the *Ideas* section of `.doc/plans-issues.md`.

Request: the app should have its own icon, in the tray too.

Not part of the current spec. Small; needs its own feature folder (Phase 1).

Current state: `TrayIcon` uses `System.Drawing.SystemIcons.Application` (the generic Windows window icon), the exe
has no `ApplicationIcon` in its `.csproj`, and the web UI has no favicon (`wwwroot` holds only `app.css`).

Open questions:
- Where: tray icon, exe (Explorer, taskbar, shortcuts), browser tab favicon; all three from one source image?
- The image itself: who makes it (drawn by hand, generated, a free icon set with a compatible licence)? One `.ico`
  with the sizes Windows needs (16, 20, 24, 32, 48, 256), plus a PNG or SVG favicon.
- A state in the tray icon (idle / translating / engine failed), or one static icon? The tooltip could carry the
  state instead.
- Light and dark taskbar: does the icon read on both?
