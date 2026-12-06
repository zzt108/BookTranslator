# A stop during the process launch leaves `llama-server` running

Source: backlog entry in `.doc/plans-issues.md` (2026-12-06), picked up the same day.

Found while doing task 53 (of `26-12-05 BookTranslator app`), older than it. In `LlamaServerHost.Launch` the session
is published before `launcher.Start` returns. A stop in that gap ends a session with no process yet, and the
process started right after is not killed until the app exits (Job Object). Proposed fix: after `launcher.Start`,
kill the process if the session is no longer current.
