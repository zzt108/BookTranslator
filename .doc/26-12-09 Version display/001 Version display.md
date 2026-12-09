# 001 — Version display

## Request (26-12-09)

> look at template_claude.md and JobTracker/claude.md. they contain workflow 1b and app versioning improvements. incorporate them into this project

The workflow part (Phase 1b, draft PR + `.version/pr-<N>` marker in Phase 2) went into the project `CLAUDE.md` on
26-12-09. This feature implements the versioning itself.

Backlog entry: `.doc/plans-issues.md` ("The app shows no version", 2026-12-09).

## Starting point

- No project sets a version: the exe shows `1.0.0.0`, the app shows nothing.
- Reference implementation: JobTracker, `C:\Git\JobTracker\.doc\26-12-08 Version display\` (spec, spec review,
  review; merged as PR #20). Text `v<major>.<feature> · <yyyy-MM-dd HH:mm> UTC`, feature = highest
  `.version/pr-<N>`, date = last commit's in UTC, file version `<major>.<feature>.<yy*1000+day of year>.<HH*100+mm>`,
  rules in one `VersionRules.cs` shared by Core and a RoslynCodeTaskFactory build task.
- Differences in BookTranslator:
  - The tray tooltip is a multi-line status text composed in Core (`TrayStatus.Compose`, rules `Tray.StatusTooltip`
    and `Tray.TooltipLength`, 127-character limit, the book title is shortened to fit).
  - `MainLayout.razor` has a top `nav` bar and no footer.
  - Source lives under `src/`, `Directory.Build.props` already exists (`TreatWarningsAsErrors`).
  - The last PR is #8; no `.version/` folder yet.

## Decisions (Phase 1)

- **Reuse JobTracker's design** (approved 26-12-09): same text, marker files, UTC commit date, file version, one
  `VersionRules.cs` shared by Core and a RoslynCodeTaskFactory build task. Adapted: paths under `src/`, the target
  conditioned on `BookTranslator.App`, the existing `Directory.Build.props` extended. A shared package for both apps
  was rejected (more upkeep than it saves).
- **Tray tooltip: short version only** (approved 26-12-09): the first line reads `BookTranslator v1.10`. The date
  and the sha are on the page. The version is an optional input of `TrayStatus.Compose`; without it the first line
  stays `BookTranslator`, so the existing Tray examples do not change. The full text was rejected (29 characters
  less for the book title under the 127-character limit).
- **Page: right end of the `nav` bar** (approved 26-12-09), small and muted, the commit sha as its tooltip. A footer
  was rejected: on long pages (Logs, Review tab) it is far below the fold.
- **Example Mapping: yes** (approved 26-12-09).
