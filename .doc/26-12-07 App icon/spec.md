# Spec — App icon, with a status tooltip in the tray

Input: `001 App icon.md` (backlog idea of 2026-12-06).

## 1. Context & Goal

BookTranslator shows the generic Windows window icon (`System.Drawing.SystemIcons.Application`) in the tray, the
exe has no icon of its own (no `ApplicationIcon` in `BookTranslator.App.csproj`), and the browser tab has no favicon
(`wwwroot` holds only `app.css`).

Goal:

- One master image, drawn for this project (Apache 2.0, like the repo), is the source of every icon: the exe
  (Explorer, taskbar, shortcuts), the tray icon and the browser favicon.
- The icon is **static**: one design, no state variants. It carries its own background (a filled rounded square in a
  saturated mid-dark colour with a white motif), so it reads on light and dark taskbars without theme detection.
- The tray **tooltip is dynamic**: its first line is always `BookTranslator`, the next lines show the job state, the
  engine state and the last outcome. The text is composed by a pure function in Core, so it is covered by Reqnroll
  scenarios; the App only maps its service state to that function's input and pushes the result to the tray.

Out of scope: state variants of the icon, following the Windows light/dark theme at run time, a tray balloon
notification at the end of a job, generating the icon during the build.

## 2. Affected Files

| Path | Change |
|---|---|
| `src/BookTranslator.App/Icon/app-icon.svg` | create: the master image. The detail that does not survive small sizes (the letters) is in a group with `id="detail"`. |
| `src/BookTranslator.App/Icon/app.ico` | create (generated, committed): 16, 20, 24, 32, 48 px as 32-bit BMP entries, 256 px as a PNG entry |
| `src/BookTranslator.App/wwwroot/favicon.svg` | create (generated copy of the master) |
| `src/BookTranslator.App/wwwroot/favicon.ico` | create (generated copy of `app.ico`) |
| `tools/icon/BuildIcon.cs` | create: a .NET 10 file-based app (`dotnet run tools/icon/BuildIcon.cs`), renders the master with the `Svg` NuGet package (MS-PL, used by the script only, never shipped) and writes the three generated files |
| `src/BookTranslator.App/BookTranslator.App.csproj` | modify: `<ApplicationIcon>Icon\app.ico</ApplicationIcon>`, `<EmbeddedResource Include="Icon\app.ico" LogicalName="BookTranslator.app.ico" />` |
| `src/BookTranslator.App/Components/App.razor` | modify: two `<link rel="icon">` lines in `<head>` (SVG first, ICO as fallback) |
| `src/BookTranslator.App/Hosting/TrayIcon.cs` | modify: loads the embedded icon; takes a tooltip source and refreshes `NotifyIcon.Text` on its STA thread |
| `src/BookTranslator.App/Hosting/TrayTooltip.cs` | create: maps `JobService` and `EngineService` state to `TrayStatusInput`, subscribes to both `Changes` notifiers |
| `src/BookTranslator.App/Program.cs` | modify: creates `TrayTooltip` and hands it to `TrayIcon` |
| `src/BookTranslator.App/Services/JobService.cs` | modify: `JobOutcome` gains `bool Cancelled` (set on the `OperationCanceledException` path), so the tooltip does not parse the message text |
| `src/BookTranslator.App/Components/Shared/JobPanel.razor` | modify: its ETA text uses `DurationText.Format` (the `null` case stays in the page) |
| `src/BookTranslator.Core/Status/TrayStatus.cs` | create: `TrayStatusInput` and the related records, `TrayStatus.Compose` |
| `src/BookTranslator.Core/Status/DurationText.cs` | create: the short duration text shared by the Run tab and the tooltip |
| `tests/BookTranslator.Specs/Features/Tray.feature` | create: rules `Tray.StatusTooltip`, `Tray.TooltipLength` |
| `tests/BookTranslator.Specs/Steps/TraySteps.cs` | create |
| `.doc/rules-overview.md` | regenerated |
| `README.md` | modify: one sentence on the tooltip in the tray section |

`tools/` is not the repository root, so the layout rule ("the repository root holds no source files") holds.

## 3. Architecture & Data Flow

### Icon assets

`BuildIcon.cs` is run by hand after the master changes; the build never runs it, and no package is added to the
solution. For each size it renders the SVG with the `detail` group hidden below 32 px, so 16–24 px show only the
book silhouette. The ICO writer is a few lines: header, directory, then one entry per size (BMP with an AND mask
for the small sizes, PNG for 256, which Windows expects compressed). The generated files are committed.

The exe gets its icon from `ApplicationIcon` (Win32 resource, used by Explorer, the taskbar and shortcuts). The tray
loads the same `.ico` from the embedded resource:

```csharp
using var stream = typeof(TrayIcon).Assembly.GetManifestResourceStream("BookTranslator.app.ico")!;
var icon = new Icon(stream, SystemInformation.SmallIconSize); // the entry that fits the current DPI
```

The icon is disposed together with the `NotifyIcon`. If the resource is missing (a build mistake), the tray falls
back to `SystemIcons.Application` and logs a warning: a missing icon must not stop the app.

### Tooltip text (Core)

```csharp
namespace BookTranslator.Core.Status;

public enum TrayJobPhase { Waiting, StartingEngine, Translating, Stopping }
public enum TrayEngine { Off, Running, Failed }

public sealed record TrayJob(string Title, TrayJobPhase Phase, DateTimeOffset? StartAt,
                             int? Completed, int? Total, TimeSpan? Remaining);
public sealed record TrayOutcome(string Title, bool Succeeded, bool Cancelled, DateTimeOffset Finished);
public sealed record TrayStatusInput(TrayJob? Job, TrayEngine Engine, TrayOutcome? LastOutcome, DateTimeOffset Now);

public static class TrayStatus
{
    public const int MaxLength = 127; // NotifyIcon.Text throws above this
    public static string Compose(TrayStatusInput input);
}

public static class DurationText
{
    public static string Format(TimeSpan duration); // "less than 1 min", "20 min", "1 h 20 min"
}
```

`Compose` builds lines joined by `\n`:

1. Always `BookTranslator`.
2. With a job, one line, and nothing else:
   - `Waiting`: `<title>: starts at <time>` (without `StartAt`: `<title>: waiting`)
   - `StartingEngine`: `<title>: starting the engine`
   - `Translating` with progress: `<title>: <completed>/<total> chunks (<percent>%)`, followed by
     `, ~<DurationText> left` when `Remaining` is known; without progress yet: `<title>: translating`
   - `Stopping`: `<title>: stopping`
3. Without a job, up to two lines:
   - the engine: `Engine failed` or `Engine running` (`Off` adds no line);
   - the last outcome: `Finished <title> at <time>`, `Stopped <title> at <time>` (cancelled) or
     `<title> failed at <time>`.

The engine and the outcome lines can appear together because the engine keeps running after a job: after a night
run the tooltip reads `BookTranslator`, `Engine running`, `Finished Hiob at 06:12`.

Formatting:
- `<time>` is `HH:mm` when the date of the value equals the date of `Now` (both in their own offset), otherwise
  `yyyy-MM-dd HH:mm`. Invariant culture. The App passes local times.
- `<percent>` is `completed * 100 / total`, rounded down; with `total` 0 the `(…%)` part is left out.
- A blank title is shown as `Untitled`.
- The job kind (full, trial, retranslate) is not shown.
- When the text would exceed `MaxLength`, only the title is shortened, ending in `…`; the fixed parts are never cut.
  If the text is still too long with a one-character title, the last line is dropped (cannot happen with the lines
  above; it is a guard, not a feature).

### Tooltip wiring (App)

`TrayTooltip` (App, `IDisposable`) owns the mapping:
- `JobService.Current` → `TrayJob` (`JobPhase.Cancelling` → `Stopping`; progress from `RunProgress`).
- `EngineService.Status.State`: `Failed` → `TrayEngine.Failed`; `Starting`, `Loading`, `Ready` → `Running`;
  everything else → `Off`.
- `JobService.LastOutcome` → `TrayOutcome` (local time of `Finished`).
- `Now` from the injected `TimeProvider`.

It exposes `string Current` (calls `TrayStatus.Compose`) and `event Action? Changed`, raised from both `Changes`
subscriptions; it disposes both subscriptions in `Dispose`.

`TrayIcon` takes the tooltip in its constructor instead of a fixed text. It sets `Text` once on its own thread
before `Application.Run`, then on every `Changed` it calls `_invoker.BeginInvoke` (the notifiers call from any
thread; `NotifyIcon` belongs to the tray STA thread), reads `Current` there and assigns `Text` only when it
differs. `Changed` is unsubscribed before the message loop ends, so no `BeginInvoke` reaches a disposed control.

SOLID: Core knows nothing about WinForms or the App services (the input records are its own); `TrayIcon` knows
nothing about jobs or the engine (it sees a string and an event); the mapping lives in one App class.

## 4. Edge Cases & Risks

- **Length.** `NotifyIcon.Text` throws `ArgumentOutOfRangeException` above 127 characters; a long book title can
  pass that. `Compose` guarantees `MaxLength` (rule `Tray.TooltipLength`).
- **Threads.** `ChangeNotifier.Notify` runs subscribers on the caller's thread (job loop, download, engine
  monitor). All `NotifyIcon` access goes through `BeginInvoke`; `BeginInvoke` before the handle exists or after it
  is destroyed throws, so the handler checks `IsHandleCreated` and swallows `InvalidOperationException` /
  `ObjectDisposedException` during shutdown.
- **Notification rate.** Progress notifies once per chunk, downloads more often. The tray assigns `Text` only when
  the string changed; no throttling is needed.
- **Leaks.** Both `Changes` subscriptions are disposed in `TrayTooltip.Dispose`; `ChangeNotifier` logs the
  subscriber count at debug level, so a leak shows up.
- **Exit.** During exit the icon is hidden first (existing behaviour); tooltip refreshes while hidden are harmless.
- **Clock.** The tooltip is refreshed only on a change; a `starts at 23:00` written yesterday is not rewritten at
  midnight. Acceptable: the date is only shown for values not on the day of the last change.
- **Missing resource.** Falls back to the system icon with a logged warning (see §3).
- **DPI.** The process is DPI-unaware, so `SystemInformation.SmallIconSize` is most likely 16 px at every scaling
  and the tray shows the 16 px entry (scaled by Windows). The 20 and 24 px entries serve Explorer and the taskbar.
  The manual check at 100 %, 125 % and 150 % passed. Making the process DPI-aware is out of scope.
- **Favicon cache.** Browsers cache favicons aggressively; a changed icon may need a hard refresh. Documentation
  only.
- **Old ICO readers.** Small sizes are BMP entries, so any reader can use them; only 256 px is PNG.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (the tooltip creates new rules). Rule descriptions are drafts for the user to approve.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Tray.StatusTooltip` | New | no job, engine off, no outcome → `"BookTranslator"` · job "Hiob" waiting, starts today 23:00 → `"BookTranslator\nHiob: starts at 23:00"` · same, starts tomorrow → `"…Hiob: starts at 2026-12-08 23:00"` · job starting the engine → `"…Hiob: starting the engine"` · translating 42/180, 1 h 20 min left → `"…Hiob: 42/180 chunks (23%), ~1 h 20 min left"` · translating, no progress yet → `"…Hiob: translating"` · translating 0/0 → `"…Hiob: 0/0 chunks"` · stopping → `"…Hiob: stopping"` · no job, engine failed → `"BookTranslator\nEngine failed"` · no job, engine running, finished at 06:12 → `"BookTranslator\nEngine running\nFinished Hiob at 06:12"` · no job, cancelled → `"…Stopped Hiob at 06:12"` · no job, failed → `"…Hiob failed at 06:12"` · job running while the engine failed earlier → job line only · blank title → `"…Untitled: stopping"` | none | `Tray.feature` |
| `Tray.TooltipLength` | New | 200-character title, translating → length 127, title ends in `"…"`, `" chunks"` part intact · title that fits exactly → unchanged · outcome line with a long title → length 127 | none | `Tray.feature` |

Draft descriptions:

- `Tray.StatusTooltip`: The tray tooltip names the app, then the running job's state; without a job, the engine's
  state and the last job's outcome.
- `Tray.TooltipLength`: The tray tooltip never exceeds 127 characters; only the book title is shortened.

Sketch:

```gherkin
Rule: Tray.StatusTooltip
  Scenario Outline: A running job is shown
    Given a job for "Hiob" in phase <phase>
    And it has translated <completed> of <total> chunks with <remaining> left
    When the tooltip is composed
    Then the tooltip is "<text>"
```

Unit level (`DurationText`, covered through the scenarios): `00:00:30` → `"less than 1 min"`, `00:20:00` →
`"20 min"`, `01:20:00` → `"1 h 20 min"`, `26:05:00` → `"26 h 5 min"`.

Build and existing suite: `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` green; overview
regenerated, `Meta` scenarios green.

Manual checks (Phase 3, last task; not automatable from the Specs project, which references Core only):
1. Explorer shows the icon on `BookTranslator.exe`; the taskbar and a pinned shortcut too.
2. Tray icon at 100 %, 125 % and 150 % scaling: crisp, the book readable.
3. Light and dark taskbar (Windows personalisation): the icon reads on both.
4. Browser tab shows the favicon (Edge and Chrome).
5. Tooltip while idle, during a trial run (waiting → starting → translating with progress), after cancel, after an
   engine failure; a book with a very long title does not crash the tray.
6. Exit from the tray during a run: no exception in the log from a late tooltip refresh.

## 6. Diagrams

Asset flow:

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
Build --> FavSvg
Build --> FavIco
Ico --> [Exe icon] : ApplicationIcon
Ico --> [Tray icon] : EmbeddedResource
FavSvg --> [Browser tab] : link rel=icon
FavIco --> [Browser tab] : fallback
@enduml
```

Tooltip refresh:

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
Tray -> Tray : BeginInvoke
activate Tray
Tray -> Tooltip : Current
Tooltip -> Compose : TrayStatusInput
Compose --> Tooltip : text
Tooltip --> Tray : text
alt text differs
  Tray -> Icon : Text = text
end
deactivate Tray
@enduml
```
