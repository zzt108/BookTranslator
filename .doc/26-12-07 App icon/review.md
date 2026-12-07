# Review — App icon, with a status tooltip in the tray

Branch: `feature/app-icon`. Base: `origin/main` (`ff69101`, already merged into `HEAD`; the local `main` is behind it
and is not a valid base). The whole feature is still uncommitted: the diff is the working tree against `HEAD` plus
the untracked files.

## 1. Summary & Verdict

**Verdict: approved, no blocking findings.**

The feature matches the spec: one hand-drawn master SVG, a hand-run file-based tool that produces the ICO and the
favicons, the exe / tray / browser tab all showing the icon, and a dynamic tray tooltip composed by a pure Core
function (`TrayStatus.Compose`) that is covered by Reqnroll scenarios. The App-side mapping (`TrayTooltip`) and the
STA-thread refresh in `TrayIcon` follow spec §3 and §4. All six manual checks of spec §5 were reported as passed
by the user (todo task 13).

Build and tests (2026-12-07):

- `dotnet build BookTranslator.slnx`: 0 warnings, 0 errors.
- `dotnet test BookTranslator.slnx`: 294 passed, 0 failed, 0 skipped.
- `.doc/rules-overview.md`: lists `Tray.StatusTooltip` (8 scenarios, 23 cases) and `Tray.TooltipLength`
  (3 scenarios, 3 cases), both ✅.

Generated assets checked by reading the files:

- `Icon/app.ico`: type 1, 6 entries — 16, 20, 24, 32, 48 px as 32-bit BMP, 256 px as PNG.
- `wwwroot/favicon.ico` is byte-identical to `Icon/app.ico`; `wwwroot/favicon.svg` is byte-identical to
  `Icon/app-icon.svg`.

## 2. Spec Compliance Checklist

| Spec item | Status | Note |
|---|---|---|
| §2 master `Icon/app-icon.svg` with `id="detail"` group | ✅ | |
| §2 `Icon/app.ico`, `wwwroot/favicon.svg`, `wwwroot/favicon.ico` generated | ✅ | sizes and formats verified (§1) |
| §2 `tools/icon/BuildIcon.cs`, `Svg` package script-only | ✅ | `#:package Svg@3.4.8`; not in `BookTranslator.slnx` |
| §2 `.csproj`: `ApplicationIcon` + `EmbeddedResource` with `LogicalName` | ✅ | |
| §2 `App.razor`: SVG link first, ICO fallback | ✅ | |
| §3 tray loads embedded icon via `SmallIconSize`, falls back with a warning | ✅ | see F1 on the DPI assumption |
| §3 icon disposed with the `NotifyIcon` | ✅ | `using var image` declared before `icon`, so disposed after it |
| §3 `TrayStatus.Compose` line rules, time format, percent, `Untitled` | ✅ | |
| §3 length guard: only the title is shortened, ends in `…`; last-line drop | ✅ | plus surrogate-safe cut (beyond spec, F2) |
| §3 `DurationText` shared by `JobPanel` and the tooltip; `null` stays in the page | ✅ | |
| §3 `TrayTooltip` mapping (phase, engine state, outcome, local time, `TimeProvider`) | ✅ | `Cancelling → Stopping`; `Starting/Loading/Ready → Running`; rest `Off` |
| §3 `TrayTooltip` disposes both `Changes` subscriptions | ✅ | |
| §3 `TrayIcon`: initial `Text` before the loop, `BeginInvoke`, assign only when different | ✅ | |
| §3 `Changed` unsubscribed before the loop ends | ✅ | via `ApplicationContext.ThreadExit`, raised by `ExitThread()` in `Dispose` |
| §4 `IsHandleCreated` check; shutdown exceptions swallowed | ✅ | one `catch (InvalidOperationException)` also covers `ObjectDisposedException` (subclass) |
| §2 `JobOutcome.Cancelled` set only on the cancellation path | ✅ | optional positional parameter, `with { Cancelled = true }` |
| §2 `Program.cs` creates the tooltip, disposes it after the tray | ✅ | nested `using`: tray disposed first |
| §2 `README.md` one sentence on the tooltip | ✅ | |
| §5 every `Tray.StatusTooltip` / `Tray.TooltipLength` example is a scenario | ✅ | all 14 + 3 examples, and the four `DurationText` values |
| §5 manual checks 1–6 | ✅ | reported passed by the user (todo task 13) |

## 3. Findings

| ID | Severity | Finding |
|---|---|---|
| F1 | Low | DPI assumption in spec §4 most likely does not hold |
| F2 | Low | Surrogate-safe title cut is untested |
| F3 | Nit | Fully qualified `DurationText` in `JobPanel.razor` |
| F4 | Nit | Two step phrasings for the same job setup |
| F5 | Info | Feature is uncommitted; generated files are untracked |
| F6 | Info | Accepted spec risks confirmed as implemented |

**F1 — DPI assumption (Low).** Spec §4 says `SystemInformation.SmallIconSize` follows the primary monitor's DPI,
so the 20 and 24 px entries serve 125 % and 150 %. The app sets no DPI mode: no `ApplicationHighDpiMode` in the
`.csproj` (the generated editorconfig shows it empty), no `Application.SetHighDpiMode` or
`ApplicationConfiguration.Initialize` call, no app manifest. A DPI-unaware process gets 16 px from
`SmallIconSize` at every scaling, and Windows stretches that bitmap. The user's manual check at 100/125/150 %
passed, so this is not a visible defect today; the 20/24 px entries may simply be unused by the tray (Explorer and
the taskbar still read them from the Win32 resource). Not verified at run time. Options: accept and correct the
spec note, or log `SmallIconSize` once at start-up on a 150 % screen to settle it. Making the process DPI-aware is
out of scope (it would affect every WinForms dialog of the tray thread).

**F2 — Surrogate-safe cut untested (Low).** `TrayStatus.Shorten` never cuts between the two halves of a surrogate
pair (`char.IsHighSurrogate`). It is correct and sensible, but it goes beyond the spec and no scenario covers it, so
a later refactor could drop it silently. Recommended: one `Tray.TooltipLength` scenario with a title whose
cut point falls inside an emoji (or a non-BMP character), expecting length ≤ 127 and a valid string ending in `…`.
The last-line-drop guard stays untested, as spec §3 allows (unreachable with the current lines).

**F3 — Fully qualified name (Nit).** `JobPanel.razor` calls `BookTranslator.Core.Status.DurationText.Format(left)`;
an `@using BookTranslator.Core.Status` (in the page or `_Imports.razor`) would read like the rest of the
components. No behaviour change.

**F4 — Step vocabulary (Nit).** Jobs are set up with `a job for "<title>" in phase <phase>` and, for the length
rule, `a book with a <n>-character title is in phase <phase>`; outcomes likewise with `the last job for …` and
`a book with a <n>-character title succeeded at …`. Both work and do not collide, but a Phase 5 review would ask
whether one phrasing suffices. Left to Phase 5 if run.

**F5 — Uncommitted (Info).** Nothing of the feature is committed yet. The commit must include the untracked files:
`.doc/26-12-07 App icon/`, `src/BookTranslator.App/Hosting/TrayTooltip.cs`, `src/BookTranslator.App/Icon/`,
`src/BookTranslator.App/wwwroot/favicon.ico`, `src/BookTranslator.App/wwwroot/favicon.svg`,
`src/BookTranslator.Core/Status/`, `tests/BookTranslator.Specs/Features/Tray.feature`,
`tests/BookTranslator.Specs/Steps/TraySteps.cs`, `tools/`. Git warns that several modified files will have LF
converted to CRLF; harmless.

**F6 — Accepted risks (Info).** Confirmed as the spec describes them, no action: the tooltip is not rewritten at
midnight (a `starts at 23:00` keeps its short form until the next change); every notification queues one
`BeginInvoke` and composes one string, with no throttling; `TrayTooltip.Current` reads `JobService.Current` and
`LastOutcome` separately, so a momentary mixed state is possible and is corrected by the next notification.

## 4. Recommended Follow-ups

1. F2: add the surrogate-pair scenario under `Tray.TooltipLength` (small; Phase 2 → 3 loop).
2. F1: either correct the DPI bullet of spec §4, or check `SmallIconSize` once at 150 % and record the result.
3. F3: replace the fully qualified name with an `@using`.
4. F4: decide in Phase 5, if it is run.

## 5. Diagrams (as built)

Asset flow. Identical to the spec, with the DPI note of F1:

```plantuml
@startuml
package "Hand-run tool" {
  [app-icon.svg] as Svg
  [tools/icon/BuildIcon.cs] as Build
}
package "src/BookTranslator.App" {
  [Icon/app.ico] as Ico
  [wwwroot/favicon.svg] as FavSvg
  [wwwroot/favicon.ico] as FavIco
}
Svg --> Build
Build --> Ico
Build --> FavSvg : File.Copy
Build --> FavIco : File.Copy
Ico --> [Exe icon] : ApplicationIcon
Ico --> [Tray icon] : EmbeddedResource
FavSvg --> [Browser tab] : link rel=icon
FavIco --> [Browser tab] : fallback
note right of [Tray icon]
  F1: the process is DPI-unaware,
  so SmallIconSize is most likely
  always 16 px (not verified)
end note
@enduml
```

Tooltip refresh and shutdown. Matches the spec; the unsubscribe point is shown explicitly:

```plantuml
@startuml
participant "JobService /\nEngineService" as Svc
participant "ChangeNotifier" as Notifier
participant "TrayTooltip" as Tooltip
participant "TrayIcon\n(STA thread)" as Tray
participant "TrayStatus.Compose\n(Core)" as Compose
participant "NotifyIcon" as Icon

Svc -> Notifier : Notify()
Notifier -> Tooltip : subscriber (any thread)
Tooltip -> Tray : Changed
alt IsHandleCreated
  Tray -> Tray : BeginInvoke(SetText)
  activate Tray
  Tray -> Tooltip : Current
  Tooltip -> Compose : TrayStatusInput
  Compose --> Tooltip : text
  Tooltip --> Tray : text
  alt text differs
    Tray -> Icon : Text = text
  end
  deactivate Tray
end
== Shutdown ==
Tray -> Tray : Dispose: ExitThread()
Tray -> Tooltip : ThreadExit: Changed -= Refresh
note right of Tray
  A late BeginInvoke throws
  InvalidOperationException
  (incl. ObjectDisposedException),
  which Refresh swallows
end note
@enduml
```
