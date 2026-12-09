# Spec — Dashboard profile picker removal

## 1. Context & Goal

The Dashboard's Engine card offers a `Profile` picker and a **Start** button. Every project carries its own
`TranslationProject.ProfileId`, and every job switches the engine to that profile
(`JobService.EnsureEngineAsync` → `LlamaServerHost.StartAsync`, which restarts the server when another profile is
loaded). So the picker has no effect on any job; it only suggests a global engine choice that does not exist, and a
manual Start with a different profile wastes a full model load.

Goal: the Dashboard's Engine card shows what is loaded and lets the user unload it, nothing more.

- Remove the `Profile` `<select>` and the **Start** button.
- Keep `EngineStatusLine` (state + loaded profile name, failure text), **Stop**, and the "llama-server is not set up
  yet" link.
- Adjust the page hint so it is clear the project decides the model.

Out of scope: the Setup page (its profile picker and "Start the engine" serve the one-sentence test and stay),
`EngineService.StartInBackground` (still used by Setup), any Core change.

## 2. Affected Files

| Path | Change |
|---|---|
| `src/BookTranslator.App/Components/Pages/Dashboard.razor` | modify: drop the picker, Start, `_profileId`, the `IProfileStore` injection; reword the hint |
| `.doc/plans-issues.md` | modify: park the idea "per-project engine warm-up" (optional, only if the user wants it) |

No test project changes: no scenario covers the Dashboard markup, and no rule changes.

## 3. Architecture & Data Flow

UI-only change inside one Razor page.

- Before: `Dashboard._profileId` (default `BuiltInProfiles.QwenId`, or `Engine.Status.ProfileId`) →
  `Engine.StartInBackground(_profileId)`.
- After: the Dashboard never starts the engine. Engine start paths left:
  1. a job: `JobService.EnsureEngineAsync(profile of the project)`;
  2. Setup: "Start the engine" with the Setup picker (test only).
- Engine card markup after the change:
  - `<EngineStatusLine />` — unchanged; shows `Engine: Ready — <profile name>`.
  - row: **Stop** (unchanged: disabled while a job runs or when the engine is not running) and, when
    `Engine.ServerPath is null`, the Setup link.
  - `<ErrorBox Message="@Error" />` — kept, Stop can still fail.
- Hint text (proposal): "To translate a book, open Projects. Each project picks its own model; jobs start the
  engine by themselves."
- `@code`: remove `_profileId` and its assignment in `OnInitialized`; keep the `Watch(Engine.Changes)` subscription
  (the status line and Stop's `disabled` depend on it).

SOLID: the page loses a responsibility it never really had (choosing a model); model choice stays with the project
(single source of truth).

## 4. Edge Cases & Risks

- **Engine already running from Setup or a previous job:** the status line still shows its profile; Stop works.
  No behaviour change.
- **Engine idle, no job:** the card shows `Engine: Stopped` and a disabled Stop. Nothing to click is correct: the
  next job starts it.
- **Engine failed:** `EngineStatusLine` keeps showing the failure and suggestion; the user retries by starting a
  job or from Setup. Acceptable: a retry from the Dashboard would load an arbitrary profile anyway.
- **Unused members:** removing `IProfileStore` must not leave a warning; build with 0 warnings.
- **Concurrency / memory:** none; fewer engine start paths reduce the overlapping-start cases noted in the app review.

## 5. Verification Strategy — Rules & Examples

No Example Mapping (decided with the user: no rule is created or changed).

- Build: `dotnet build BookTranslator.slnx` green, 0 new warnings.
- Tests: `dotnet test BookTranslator.slnx` all green (unchanged suite, `Meta` scenarios included).
- Manual check (user, fake model is fine):
  1. Dashboard with the engine stopped: no `Profile` picker, no Start; Stop disabled; hint mentions that each
     project picks its own model.
  2. Start a job of a project: the status line shows that project's profile name; Stop is disabled while it runs.
  3. After the job: Stop unloads the engine, the status line turns to `Stopped`.
  4. Setup page: its profile picker and "Start the engine" still work.

## 6. Diagrams

Engine start paths after the change:

```plantuml
@startuml
skinparam componentStyle rectangle
component "Dashboard" as Dash
component "Project job\n(JobService)" as Job
component "Setup test" as Setup
component "EngineService /\nLlamaServerHost" as Engine

Job --> Engine : StartAsync(project profile)
Setup --> Engine : StartInBackground(Setup picker)
Dash --> Engine : StopAsync only
Engine ..> Dash : Status (state, profile)
@enduml
```
