# Review — Version display (Phase 4)

Spec: `spec.md` · Todo: `todo.md` · Branch: `feature/version-display` · PR #10 · Base: `origin/main` (`86e9d9b`).
Reviewed 2026-12-09 against the working tree (Phase 3 is not committed yet).

## 1. Summary & verdict

The feature is implemented as specified. The rules live once in `VersionRules.cs`, compiled into Core and as the
build task; `AppVersion` and the tray/nav display follow §3. Build green with 0 warnings, 351/351 tests green
(`Description=Version`: 13/13). The build wiring, which has no automated test (§5.3), was checked by hand on the
rebuilt exe and matches the spec exactly.

No blocking findings. Two low-severity robustness points (F1, F2) and two nits.

**Verdict: ready to merge after the manual check (task 9).** F1 and F2 are recommended, not required.

## 2. Spec compliance checklist

| Spec item | Status | Note |
|---|---|---|
| §2 every file created / modified | ✅ | All 15 files in the diff; `TrayIcon.cs` and `Specs.csproj` unchanged as planned |
| §3.1 `FeatureNumber` (ordinal `pr-`, `NumberStyles.None`, invariant, overflow ignored) | ✅ | |
| §3.1 `TryParseDate` / `UtcDate` (AssumeUniversal, seconds cut, build-time fallback) | ✅ | |
| §3.1 `FileVersion` `major.feature.yy*1000+doy.HH*100+mm` | ✅ | |
| §3.1 file header of `VersionRules.cs` (`#nullable enable`, explicit usings, block namespace, `#if !BOOKTRANSLATOR_CORE`) | ✅ | Comment explains why |
| §3.1 `AppVersion` texts invariant, blank sha → null, `FromAssembly` null without `VersionMarkers` | ✅ | `Text`/`ShortText` are computed (`=>`) instead of `{ get; }`: no behaviour difference |
| §3.2 props: `MajorVersion`, `IncludeSourceRevision…=false`, `UpToDateCheckInput`, `UsingTask`, target only for App, `AssemblyVersion` pinned, metadata | ✅ | |
| §3.3 `Program.cs` singleton when not null, `version?.ShortText` into `TrayTooltip` | ✅ | |
| §3.3 `MainLayout.razor` via `GetService`, last child of `nav`, `title` = sha | ✅ | |
| §3.3 `app.css` `nav .version` | ✅ | |
| §3.3 `TrayStatus` first line, length rule unchanged | ✅ | Guard comment updated (F11) |
| §5 `Version.Number` all 15 examples | ✅ | 6 scenarios, 13 test cases (two markers + date, none, ignored names, `pr-007`, null / `fatal:` date, 4 date/file-version rows, `fi-FI`, blank / kept sha) |
| §5 `Tray.StatusTooltip` 4 examples, `Tray.TooltipLength` 3 examples | ✅ | 85 / 86 characters = old 91 / 92 minus the 6 characters of `" v1.10"` |
| §5.2 step phrases, reasons in done notes | ✅ | |
| §5.3 `rules-overview.md` regenerated, `Meta` green | ✅ | `Version.Number` ✅ 6/13 |
| Docs: `plans-issues.md`, project `CLAUDE.md` + mirror | ✅ / ◐ | See F4; mirror synced, not committed in AiPrompts |

### Build wiring, checked by hand

Rebuilt `src/BookTranslator.App` with `--no-incremental`; last commit `c635b38`, `2026-12-09T02:29:10+01:00`.

| Fact | Expected | Actual |
|---|---|---|
| `BookTranslator.exe` `FileVersion` | `1.10.26343.129` (01:29 UTC) | `1.10.26343.129` ✅ |
| `ProductVersion` | `1.10` (no `+sha`) | `1.10` ✅ |
| `AssemblyVersion` | `1.0.0.0` | `1.0.0.0` ✅ |
| `AssemblyMetadata` | `MajorVersion=1`, `VersionMarkers=pr-10;pr-9`, `CommitDate`, `CommitSha`, no `BuildDate` | exactly these ✅ |
| `BookTranslator.Core.dll` `FileVersion` | unchanged | `1.0.0.0` ✅ |

Still open for the user (task 9): the nav on Dashboard and Logs with the sha tooltip, the tray tooltip's first line,
a build from a copy without `.git`, the Visual Studio rebuild after a new marker.

## 3. Findings

### F1 — Low — git's stderr ends up in the commit date and sha

`Exec ConsoleToMSBuild="true"` collects stderr lines into `ConsoleOutput` too, `;`-joined. Only a non-zero exit code
clears the value. When git prints a warning and still exits 0 (for example a warning about an unreadable global
config), `_CommitDate` becomes `warning: …;2026-12-09T…`: `TryParseDate` rejects it, so the build time is shown
although a commit date exists. `_CommitSha` becomes `warning: …;c635b38` and is shown as the nav tooltip, and both
junk values are written into `AssemblyMetadata`.

Recommendation: redirect stderr in both commands (`git log -1 --format=%25%25cI 2>nul`, `git rev-parse --short HEAD
2>nul`); the exit code still decides. No test change (the wiring has no automated test); re-check the exe metadata by
hand.

### F2 — Low — a malformed assembly metadata crashes the start-up

`AppVersion.FromAssembly` runs in `Program.cs` before anything else is shown. It throws instead of returning `null`
in two cases: `ToDictionary` on a duplicate `AssemblyMetadata` key (another target or a future package adding the
same key), and `int.Parse(metadata["MajorVersion"]!)` when `MajorVersion` is missing or not a number while
`VersionMarkers` exists. Today the props always write both keys once, so this is not reachable now; but a display
nicety should not be able to stop the app.

Recommendation: read the metadata tolerantly (last value wins per key, `int.TryParse` for the major, `null` when it
fails), matching the spec's "null without the metadata". Testable only by hand or with a reflection-free overload
(`From`-like, taking the key/value pairs) — optional.

### F3 — Nit — "no marker" is not verified end to end

With no `.version/pr-*` file the target writes `AssemblyMetadata VersionMarkers` with an empty `Value`. Whether the
SDK emits an attribute with an empty value was not checked; if it drops it, `FromAssembly` returns `null` and nothing
is shown instead of `v1.0`. Unreachable in this repository (`pr-9` is tracked), so only noted.

### F4 — Nit — backlog entry does not follow the "manual check" convention

`.doc/plans-issues.md` moves the feature to **Done** with "Manual check open (task 9)", but, unlike the other
features with an open hand check (e.g. "Output path length bug"), it has no entry under **Waiting for a manual
check**. The entry also lists `Version.Number` and `Tray.StatusTooltip` but not the changed `Tray.TooltipLength`.

Recommendation: add a "Waiting for a manual check" line pointing to task 9, add `Tray.TooltipLength` to the Done
entry; drop the waiting line once the user confirms task 9.

### Process notes (not findings)

- All Phase 3 work is uncommitted. The commit must include `.version/pr-10` (still untracked) and must **not**
  include `.doc/26-12-09 XML translation/` (untracked, another feature).
- PR #10 is open but no longer a draft.
- The mirror `C:\Git\AiPrompts\domain\personal\BookTranslator\CLAUDE.md` is synced and modified in AiPrompts; it
  needs its own approved commit there.
- The working-copy `LF will be replaced by CRLF` warnings are harmless: every changed file is consistently CRLF and
  `git diff --check` is clean.

## 4. Recommended follow-ups

1. F1: `2>nul` on both `git` `Exec` commands; re-check the exe metadata.
2. F2: tolerant `FromAssembly` (no throw on duplicate keys or a bad major).
3. F4: backlog wording.
4. Task 9 manual check by the user, then commit (with `.version/pr-10`) and the AiPrompts mirror commit.

F3 needs no action.

## 5. Diagrams (as built)

Data flow, unchanged from the spec; the findings are marked where they apply.

```plantuml
@startuml
folder ".version" {
  [pr-9]
  [pr-10]
}
database "git" {
  [last commit date + sha]
}
package "Build (Directory.Build.props, App only)" {
  [BookTranslatorVersion target]
}
package "BookTranslator.Core" {
  [VersionRules.cs]
  [AppVersion]
  [TrayStatus]
}
package "BookTranslator.App" {
  [Assembly: FileVersion + metadata]
  [MainLayout nav]
  [TrayTooltip]
}
[pr-9] --> [BookTranslatorVersion target]
[pr-10] --> [BookTranslatorVersion target]
[last commit date + sha] --> [BookTranslatorVersion target]
note right of [last commit date + sha] : F1 — stderr lines are captured too
[VersionRules.cs] ..> [BookTranslatorVersion target] : compiled as the task
[AppVersion] --> [VersionRules.cs]
[BookTranslatorVersion target] --> [Assembly: FileVersion + metadata]
[Assembly: FileVersion + metadata] --> [AppVersion] : FromAssembly
[AppVersion] --> [MainLayout nav] : Text, Sha
[AppVersion] --> [TrayTooltip] : ShortText
[TrayTooltip] --> [TrayStatus] : Compose
@enduml
```

Start-up wiring as built:

```plantuml
@startuml
start
:AppVersion.FromAssembly(App assembly);
note right: F2 — throws on duplicate keys\nor a missing / bad MajorVersion
if (VersionMarkers present?) then (yes)
  :Register AppVersion singleton;
else (no)
  :No version (nav shows nothing);
endif
:Build and start the web app;
:new TrayTooltip(..., version?.ShortText);
:TrayStatus.Compose first line\n"BookTranslator v1.10" or "BookTranslator";
stop
@enduml
```
