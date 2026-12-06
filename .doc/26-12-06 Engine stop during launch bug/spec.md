# Spec — A stop during the process launch leaves `llama-server` running

Input: `001 Engine stop during launch.md`. Agreed in Phase 1 on 2026-12-06: option C (the stop path owns the kill),
a launch that fails after a stop ends `Stopped`, Example Mapping yes.

## 1. Context & Goal

`LlamaServerHost.Launch` publishes the new session (`_session = session`, status `Starting`) before
`launcher.Start` returns, so for a few milliseconds the current session has no process. `StopAsync` does not take
the `_lifecycle` semaphore (a loading start holds it for minutes), so it can run in that gap. `EndAsync` then
clears the session, finds no process to kill, and publishes `Stopped`. The process that `launcher.Start` returns
right after is never killed: `OnExited` ignores it (not current), `WaitUntilReadyAsync` returns quietly. It holds
the port and the VRAM until the app exits and the Job Object kills it; every start in between fails with
`PortInUse`.

Goal: a stop ends a start whose server is still being launched, exactly like any other stop. The kill stays in one
place (`EndAsync`), `Stopped` is still published only after the server has been killed and has exited (or the
10-second wait has passed), and a later start waits for that exit through `_ending` as it does today.

Second, smaller change: a launch that throws after a stop arrived in the gap no longer publishes
`Failed: llama-server did not start` after `Stopped`. The stop wins; the error only goes to the server log.

Out of scope: `Dispose` in the same gap (it runs at app exit, when the Job Object kills the process anyway).

## 2. Affected Files

Modify:
- `src/BookTranslator.Core/Engine/LlamaServerHost.cs` — `Session.Launched`, `Launch`, `EndAsync`.
- `tests/BookTranslator.Specs/Features/Engine.feature` — rule `Engine.HealthStates` (description extended, new
  scenarios).
- `tests/BookTranslator.Specs/Steps/HealthSteps.cs` — `FakeLauncher` gets a hook that runs inside `Start`, a switch
  that makes `Start` throw, and the list of launched processes; new steps.
- `.doc/rules-overview.md` — regenerated, never edited by hand.
- `.doc/plans-issues.md` — the backlog entry marked done at the end.

No new files, no App changes (`JobObjectProcessLauncher` is untouched).

## 3. Architecture & Data Flow

### `Session`

New member:

```csharp
/// <summary>Completed when launcher.Start has returned or thrown; null when no process was started.</summary>
public TaskCompletionSource<IRunningProcess?> Launched { get; } =
    new(TaskCreationOptions.RunContinuationsAsynchronously);
```

`RunContinuationsAsynchronously` keeps a waiting `EndAsync` from running inline inside `Launch` while `Launch` still
holds no lock but is in the middle of its own steps. `Process` stays as it is (set before `Launched` completes).

### `Launch`

Everything after the session is published runs inside one `try`/`finally` whose `finally` completes
`session.Launched` with the started process, or with `null` when none was started. This includes the
`StatusChanged` call for `Starting`: a throwing subscriber must not leave `Launched` incomplete, or a stop would
wait for ever.

After `launcher.Start` returns:
- the session is no longer current (a stop ended it in the gap) → return `null`. `EndAsync`, which is waiting for
  `Launched`, kills the process. No `Exited` continuation is registered for it.
- the session is still current → register the `Exited` continuation and return the session, as today. A stop that
  arrives after this check finds the process through `Launched` (already completed) and kills it; `OnExited` then
  sees a session that is not current and returns, as today.

When `launcher.Start` throws (`IOException`, `Win32Exception`, `InvalidOperationException`, as today):
- the session is still current → clear it, close the log, publish `Failed` (`llama-server did not start: …`), as
  today.
- the session is no longer current → write `llama-server did not start: …` to the server log and return `null`
  without publishing. The log is still open: `EndAsync` closes it only after `Launched` completes in the `finally`.
  `EndAsync` publishes `Stopped`.

`StartAsync` needs no change: a `null` from `Launch` already means "nothing to wait for".

### `EndAsync`

After it has taken the session (`_session = null`, `_ending = ended.Task`), and before the kill, it waits for the
launch to finish:

```csharp
var process = await session.Launched.Task;
```

and then kills `process` (instead of reading `session.Process`), waits for its exit for at most 10 seconds,
disposes it, closes the log and publishes the final status, as today. `ended` is still completed in the `finally`,
so a later start keeps waiting on `_ending` until the late process has exited.

No time-out on the wait for `Launched`: it covers only `Process.Start`, which returns or throws; the `finally` in
`Launch` guarantees completion.

### SOLID

The change stays inside `LlamaServerHost`; `IProcessLauncher`, `IRunningProcess` and `ILlamaServerHost` keep their
signatures. Single responsibility of the kill is restored: `EndAsync` is again the only place that kills a server on
purpose (`Dispose` aside).

## 4. Edge Cases & Risks

- **Stop after the `IsCurrent` check in `Launch`, before the `Exited` continuation is registered.** `EndAsync` gets
  the process from the completed `Launched` and kills it; the continuation registered afterwards finds the session
  not current and returns. No leak, no double dispose (`OnExited` returns before `Dispose` when not current).
- **Two stops in the gap.** The second finds `_session == null` in `StopCoreAsync` and returns; only the first
  waits for `Launched`. Unchanged.
- **A later start while the late process is being killed.** It is queued on `_lifecycle` behind the first start,
  which returns right after `Launch`. It then awaits `_ending`, which completes only after the kill and the exit
  (or the 10 seconds): the port and the VRAM are free before it launches.
- **A late process that ignores the kill.** As today, `EndAsync` gives up after 10 seconds, disposes it and
  publishes `Stopped`; the Job Object still kills it at app exit.
- **Log after the stop.** Lines the late process writes before `EndAsync` closes the log are kept; later lines are
  dropped by `Session.Ended`, as today.
- **`StopAsync` slightly longer.** It now also waits for `Process.Start` to return (milliseconds). It still does not
  take `_lifecycle`.
- **Cancellation of the start.** `ct` is not passed into `Launch`; a cancelled start reaches `StopCoreAsync` only
  after `Launch` returned, when `Launched` is already complete. Unchanged.
- **Null safety.** `Launched` may complete with `null` (no process); `EndAsync` skips the kill then, as it does for
  `Process == null` today.

## 5. Verification Strategy — Rules & Examples

All tests are Reqnroll scenarios under `Rule: Engine.HealthStates` in
`tests/BookTranslator.Specs/Features/Engine.feature`; the existing scenarios of the rule must stay green unchanged.

### Example Mapping

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Engine.HealthStates` | Changed | 1. Stop while the server is being launched → states `Starting`, `Stopping`, `Stopped`; 1 launch; no launched server still running. 2. Same, the first server exits late, a start is asked after the stop → the second launch happens only after the first server has exited; 2 launches; states `Starting`, `Stopping`, `Stopped`, `Starting`, `Ready`. 3. Stop while the server is being launched, and the launch fails → states `Starting`, `Stopping`, `Stopped`; the engine is not `Failed`. 4. The launch fails, no stop → states `Starting`, `Failed`; failure `Unknown`, says "did not start". | Examples 3 and 4 were added after decision 2 (3 is the decision, 4 guards today's behaviour, which no scenario covers yet): to be approved. | `Engine.feature` |

Rule description (extended; the user owns the wording, to be approved). Today's text, with the last sentence
extended:

> … A stop ends the starts asked before it, not the ones asked after it, also a start whose server is still being
> launched: the engine is Stopped only after that server has been killed and has exited, and a launch that fails
> after the stop leaves it Stopped.

### Steps

Existing vocabulary used: `the health check answers {}`, `the first server process exits late`,
`the number of launched servers is {int}`, `the engine states were {}`, `the engine failed with {word}`,
`the failure says {}`, `the engine is started`.

New phrases (each needs the test seam inside `launcher.Start`, which no existing step offers):
- `When the engine is stopped while its server is being launched` — the `FakeLauncher` hook calls `StopAsync`
  inside `Start` (without blocking on it); the step awaits the start and the stop.
- `When the engine is stopped while its server is being launched, and started again before the old server has exited`
  — as above with a second `StartAsync`; asserts 1 launch before the first process exits, then exits it, then
  awaits all three (with the same 5-second guard as the existing restart step).
- `Given the server cannot be launched` — `FakeLauncher.Start` throws a `Win32Exception` (after the hook ran).
- `Then no launched server is still running` — every process the `FakeLauncher` returned has exited.

Draft:

```gherkin
Scenario: A stop during the launch ends the server that was being launched
  Given the health check answers "200"
  When the engine is stopped while its server is being launched
  Then the number of launched servers is 1
  And no launched server is still running
  And the engine states were "Starting", "Stopping", "Stopped"
```

### Commands

- Feature: `dotnet test tests/BookTranslator.Specs --filter "Description=Engine"` (check the count is not 0).
- Whole suite: `dotnet test BookTranslator.slnx`.
- Overview: `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`;
  the `Meta` scenarios stay green.

## 6. Diagrams

Stop during the launch (option C):

```plantuml
@startuml
participant "StartAsync\n(Launch)" as S
participant "StopAsync\n(EndAsync)" as T
participant "session.Launched" as Tcs
participant "IProcessLauncher" as L
S -> S : _session = session, publish Starting
T -> T : _session = null, _ending = ended, publish Stopping
T -> Tcs : await
S -> L : Start(...)
L --> S : process
S -> Tcs : SetResult(process)
S -> S : not current: return null
Tcs --> T : process
T -> L : Kill, wait for Exited (max 10 s)
T -> T : publish Stopped, complete _ending
@enduml
```

`Launch` after the session is published:

```plantuml
@startuml
start
:publish Starting;
:launcher.Start;
if (Start threw?) then (yes)
  if (session still current?) then (yes)
    :clear session, close log;
    :publish Failed (did not start);
  else (no)
    :write the error to the server log;
  endif
  :Launched = null;
  :return null;
  stop
else (no)
  :Launched = process;
  if (session still current?) then (yes)
    :register Exited continuation;
    :return session;
  else (no)
    :return null;
    note right: EndAsync kills the process
  endif
endif
stop
@enduml
```
