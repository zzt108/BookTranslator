# Todo — App icon, with a status tooltip in the tray

Spec: `spec.md`. Branch: `feature/app-icon` (from `main`).
Every task ends with `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` green, unless its
Verification line says otherwise.

## Tooltip text (Core)

- [x] 1. Add `src/BookTranslator.Core/Status/DurationText.cs` (`Format(TimeSpan)`: `"less than 1 min"`, `"N min"`,
  `"H h M min"`) and make `Components/Shared/JobPanel.razor` use it for the ETA (its `null` branch stays in the page).
  **Verification:** build + tests green; the four `DurationText` values of spec §5 are covered in task 2's scenarios.

- [x] 2. Add `src/BookTranslator.Core/Status/TrayStatus.cs` (`TrayJobPhase`, `TrayEngine`, `TrayJob`, `TrayOutcome`,
  `TrayStatusInput`, `TrayStatus.Compose`) with the line rules of spec §3 (job line; without a job the engine line
  and the outcome line; `HH:mm` vs. `yyyy-MM-dd HH:mm`; percent rounded down, left out for total 0; `Untitled`),
  without the length guard. Create `tests/BookTranslator.Specs/Features/Tray.feature` with
  `Rule: Tray.StatusTooltip` (description as approved in spec §5) and `tests/BookTranslator.Specs/Steps/TraySteps.cs`.
  Rule IDs: `Tray.StatusTooltip`. Feature file: `Tray.feature`.
  **Verification:** every `Tray.StatusTooltip` example of spec §5 is a scenario (or an outline row) and passes;
  `dotnet test tests/BookTranslator.Specs --filter "Description=Tray"` runs a non-zero count.

- [x] 3. Add the length guard to `TrayStatus.Compose` (`MaxLength` 127; only the title is shortened, ending in `…`;
  last-line drop as a guard) and `Rule: Tray.TooltipLength` in `Tray.feature`.
  Rule IDs: `Tray.TooltipLength`. Feature file: `Tray.feature`.
  **Verification:** the three `Tray.TooltipLength` examples of spec §5 pass (length 127, title ends in `…`,
  `" chunks"` intact; an exactly fitting title unchanged; long title in the outcome line).

- [x] 4. Regenerate the rules overview:
  `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.
  **Verification:** `.doc/rules-overview.md` lists `Tray.StatusTooltip` and `Tray.TooltipLength`; the `Meta`
  scenarios are green in a normal `dotnet test` run.

## Tooltip wiring (App)

- [x] 5. `JobOutcome` gains `bool Cancelled`, set on the cancellation path of `JobService` (the existing
  `"Cancelled."` branch); other callers unchanged.
  **Verification:** build + tests green; the cancellation path sets `Cancelled = true`, the success and failure
  paths `false` (code review in the done note; App code has no Specs coverage).

- [x] 6. Add `src/BookTranslator.App/Hosting/TrayTooltip.cs`: maps `JobService.Current`, `EngineService.Status`,
  `JobService.LastOutcome` and `TimeProvider` to `TrayStatusInput` (mapping table of spec §3), exposes `Current` and
  `Changed`, subscribes to both `Changes` notifiers and disposes the subscriptions in `Dispose`.
  **Verification:** build + tests green; the mapping matches spec §3 item by item (listed in the done note).

- [x] 7. `TrayIcon` takes a `TrayTooltip` instead of the fixed text: initial `Text` before `Application.Run`, refresh
  through `_invoker.BeginInvoke` only when the text differs, `IsHandleCreated` check, shutdown exceptions swallowed,
  `Changed` unsubscribed before the loop ends. `Program.cs` creates the `TrayTooltip` and disposes it after the tray.
  **Verification:** build + tests green; the app starts, the tooltip reads `BookTranslator` (idle) and
  `Engine running` after starting the engine from the UI.
  *Note (2026-12-07):* code done, full rebuild and 294 tests green; the live tooltip check passed (user).

## Icon assets

- [x] 8. Draw `src/BookTranslator.App/Icon/app-icon.svg`: filled rounded square in a saturated mid-dark colour,
  white open book, letters in a `<g id="detail">`. **Stop for the user's approval of the image** (show it rendered
  at 256, 32 and 16 px on a light and a dark background).
  **Verification:** the user approves the image.

- [x] 9. Add `tools/icon/BuildIcon.cs` (.NET 10 file-based app, `Svg` package): renders 16, 20, 24, 32, 48 px (BMP
  entries, `detail` hidden below 32 px) and 256 px (PNG entry), writes `src/BookTranslator.App/Icon/app.ico`,
  `src/BookTranslator.App/wwwroot/favicon.ico` and copies the master to `src/BookTranslator.App/wwwroot/favicon.svg`.
  Run it once; commit the generated files with the feature.
  **Verification:** `dotnet run tools/icon/BuildIcon.cs` exits 0; the `.ico` directory lists the six sizes (16, 20,
  24, 32, 48 as BMP, 256 as PNG), checked by reading its header; `dotnet build BookTranslator.slnx` does not pick the
  script up.

- [x] 10. `BookTranslator.App.csproj`: `<ApplicationIcon>Icon\app.ico</ApplicationIcon>` and
  `<EmbeddedResource Include="Icon\app.ico" LogicalName="BookTranslator.app.ico" />`. `TrayIcon` loads it with
  `new Icon(stream, SystemInformation.SmallIconSize)`, disposes it with the `NotifyIcon`, falls back to
  `SystemIcons.Application` with a logged warning when the resource is missing.
  **Verification:** build + tests green; the built `BookTranslator.exe` shows the icon in Explorer; the tray shows it.
  *Note (2026-12-07):* code done, build and tests green, icon extracted from the exe checked; the tray look passed (user).

- [x] 11. `Components/App.razor`: `<link rel="icon" href="favicon.svg" type="image/svg+xml" />` and
  `<link rel="icon" href="favicon.ico" sizes="any" />` in `<head>`.
  **Verification:** build + tests green; `GET /favicon.svg` and `GET /favicon.ico` answer 200; the browser tab shows
  the icon.
  *Note (2026-12-07):* build and tests green, both favicons answer 200; the browser tab look passed (user).

## Wrap-up

- [x] 12. `README.md`: one sentence in the tray section on what the tooltip shows.
  **Verification:** the sentence matches spec §3 (app name, job state, engine state, last outcome).

- [x] 13. Manual checks of spec §5, items 1–6 (Explorer / taskbar / shortcut; 100, 125, 150 % scaling; light and
  dark taskbar; favicon in Edge and Chrome; tooltip through a trial run, cancel and an engine failure, long title;
  exit during a run without a late-refresh exception in the log). Needs the user at the machine for the scaling and
  theme switches.
  **Verification:** each item recorded as pass / fail in the done note; failures reported, not fixed silently.
  *Done (2026-12-07):* the user reported all manual checks as passed (items 1–6).

## Follow-ups from review.md and test-quality.md (2026-12-07)

Sources: `review.md` (F1–F4) and `test-quality.md` (TQ1–TQ6). Test tasks: Rule IDs and feature file named; every
task ends with build + tests green. A new step phrase needs a reason in the task's done note.

- [x] 14. **Decision (stop for the user):** step vocabulary of TQ5 / F4. Options to choose from: (a) a title cell
  form `(<n> characters)` in the title transformation, so the length scenarios reuse `a job for … in phase …` and
  `the last job for … <outcome> at …` and the two `a book with a <n>-character title …` steps are deleted;
  (b) keep both phrasings and record the reason in a done note. Separately: rename `Given the engine is <state>` to
  `Given the engine state is <state>` (yes / no).
  **Verification:** the user's choice is written in this task's done note.
  *Done (2026-12-07):* the user chose (a), the `(<n> characters)` title cell form, and the rename to
  `Given the engine state is <state>`.

- [x] 15. Apply the choice of task 14 to `TraySteps.cs` and `Tray.feature`, and merge the near-duplicates (TQ4):
  delete *An idle app shows only its name* (same as the `Off` row); turn the two running-job length scenarios into
  one Scenario Outline with rows 200 → ends `"…: 42/180 chunks (23%)"`, 91 → ends `"x: 42/180 chunks (23%)"`
  (length 127 both) and a new row 92 (one over) → length 127, ends `"x…: 42/180 chunks (23%)"`.
  Rule IDs: `Tray.StatusTooltip`, `Tray.TooltipLength`. Feature file: `Tray.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Tray"` runs a non-zero count, all
  green; no unused step definition left in `TraySteps.cs`.
  *Note (2026-12-07):* `TitleArg` transformation (`(<n> characters)`), the two `a book with …` steps deleted. The rules overview was
  regenerated here and after each later test task, so that every task ends green.

- [x] 16. TQ2: the length scenarios also check the start, so a cut fixed part goes red. New step
  `Then the tooltip starts with "<text>"` (" / " stands for a line break, as in `the tooltip lines are`). Running job:
  starts with `"BookTranslator / x"`; outcome: starts with `"BookTranslator / Engine running / Finished x"`.
  Rule ID: `Tray.TooltipLength`. Feature file: `Tray.feature`.
  **Verification:** green; break check: temporarily drop the first line in `TrayStatus.Lines` when shortening
  (non-empty `git diff` shown), the scenarios go red; revert.
  *Note (2026-12-07):* New step `the tooltip starts with` (as the task names it). Break check: 3 red (the 91 row does not shorten).
  Dropping the first line also changes the length, so the length step fails too.

- [x] 17. TQ1: a progress row where rounding down and rounding to nearest differ:
  `2 | 3 | (null) | "BookTranslator / Hiob: 2/3 chunks (66%)"`.
  Rule ID: `Tray.StatusTooltip`. Feature file: `Tray.feature`.
  **Verification:** green; break check with `Math.Round` in `TrayStatus.Progress` goes red (67 %); revert.
  *Note (2026-12-07):* Break check with `Math.Round`: 1 red; reverted.

- [x] 18. TQ6: `DurationText` boundary rows in the progress outline: `"00:01:00"` → `~1 min left`,
  `"01:00:00"` → `~1 h 0 min left`.
  Rule ID: `Tray.StatusTooltip`. Feature file: `Tray.feature`.
  **Verification:** green; both rows run (case count of the rule up by 2 in the overview).

- [x] 19. TQ3: one scenario under a culture whose time separator is not `:`, with the existing step
  `Given the system culture is "<name>"` (confirm the separator of the chosen culture under ICU first, e.g. `fi-FI`);
  a waiting job starting today at 23:00 → `"BookTranslator / Hiob: starts at 23:00"`. Check that the culture is
  restored after the scenario (as `MonitoringSteps` does it).
  Rule ID: `Tray.StatusTooltip`. Feature file: `Tray.feature`.
  **Verification:** green; break check: `CultureInfo.CurrentCulture` instead of `InvariantCulture` in
  `TrayStatus.Time` goes red; revert.
  *Note (2026-12-07):* `fi-FI` time separator is `.`; the culture is restored by `MonitoringSteps.Dispose`. Break check: 1 red; reverted.

- [x] 20. Review F2: a scenario where the cut point falls inside a surrogate pair: a running job (no remaining
  time) whose 200-unit title has a non-BMP character (e.g. an emoji) at UTF-16 units 89–90, so the cut at 90 would
  split it → the tooltip has 126 characters and ends with `"x…: 42/180 chunks (23%)"`. Step form follows task 14.
  Rule ID: `Tray.TooltipLength`. Feature file: `Tray.feature`.
  **Verification:** green; break check: remove the `IsHighSurrogate` line in `TrayStatus.Shorten`, the scenario goes
  red; revert.
  *Note (2026-12-07):* Title cell form extended to `(<n> characters, emoji at <i>)` (0-based UTF-16 index): the plain form cannot
  place an emoji. Break check without the `IsHighSurrogate` line: 1 red; reverted.

- [x] 21. Review F3: `JobPanel.razor` uses `DurationText.Format` through `@using BookTranslator.Core.Status` (in the
  page or `_Imports.razor`), not the fully qualified name.
  **Verification:** build + tests green.
  *Note (2026-12-07):* `@using BookTranslator.Core.Status` added to `_Imports.razor`.

- [x] 22. Review F1: replace the DPI bullet of `spec.md` §4 with what was found: the process is DPI-unaware, so
  `SmallIconSize` is most likely 16 px at every scaling; the 20/24 px entries serve Explorer and the taskbar; the
  manual check at 100/125/150 % passed. (Making the process DPI-aware stays out of scope.)
  **Verification:** the §4 bullet matches `review.md` F1.

- [x] 23. Regenerate the rules overview:
  `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.
  **Verification:** `.doc/rules-overview.md` shows the new scenario and case counts of both Tray rules; the `Meta`
  scenarios are green in a normal `dotnet test BookTranslator.slnx` run.
  *Note (2026-12-07):* Overview: `Tray.StatusTooltip` 8 scenarios / 26 cases, `Tray.TooltipLength` 3 / 5. Full rebuild and 299 tests green.
