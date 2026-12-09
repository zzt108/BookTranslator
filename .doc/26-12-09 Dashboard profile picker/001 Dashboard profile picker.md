# Bug: the Dashboard engine profile picker is meaningless and misleading

## Report (user, 2026-12-09)

> bug: engine combobox on dashboard is meaningless and misleading as each project has its own engine configured.

## Findings (Phase 1 analysis)

- `src/BookTranslator.App/Components/Pages/Dashboard.razor` lines 15–23: a `Profile` `<select>` bound to `_profileId`
  (default `BuiltInProfiles.QwenId`, or the profile of the running engine) feeds the **Start** button
  (`Engine.StartInBackground(_profileId)`).
- Every project carries its own `TranslationProject.ProfileId`. A job always calls
  `JobService.EnsureEngineAsync(profile)` → `LlamaServerHost.StartAsync(profile)`, which stops and relaunches the
  server when the loaded profile differs (`IsReadyWith(profile)` is false).
- Consequence: what the user picks on the Dashboard has no effect on any job. Worse, starting a profile that differs
  from the next project's one costs a full model load (many GB into VRAM) that the job immediately throws away.
- The picker also suggests a global "current engine" setting that does not exist.
- Not affected: the profile picker on `Setup.razor` (step "test"), which really is about loading a model for the
  one-sentence test.

## Decisions

- 2026-12-09, option A: remove the `Profile` picker **and** the **Start** button from the Dashboard. Keep the
  engine status line (it names the loaded profile) and **Stop** (frees VRAM/RAM). Rejected: option B (Start loads
  the profile of the first queued project) — new logic for a rarely used pre-load; a per-project "warm up" can be a
  backlog idea instead.
- No Example Mapping: no business rule is created or changed, only a UI control goes away.
