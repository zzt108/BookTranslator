# Manual check — Project tags (todo task 14)

What we test: the tag editor on the Project page, the chips and the filter on the Projects tab (URL, Back, Untagged),
a tag added while a real run writes `project.json`, the clone copying the tags, and review finding F1
(`?untagged=yes`).

## Setup (prepared by Claude)

- Projects root: `C:\Users\zzt\OneDrive\Documents\BookTranslator\` (`projectsRoot` is null → Documents).
- Test data: `tags-test-a` ("TAGS TEST A") and `tags-test-b` ("TAGS TEST B"), copies of `eboks-1` (source PDF,
  `source.md`, `project.json` only; no run, chunks, output or trials). One chunk, profile `qwen36-35b-a3b-q6k`,
  `translatedTitle` null.
- No project had a `tags.json` before the check, so every other project counts as untagged.
- Queue: empty, not paused. App: built, not running.
- Needs: the local model server for `qwen36-35b-a3b-q6k` running (step 7).

## Steps and expected results

1. Start `src\BookTranslator.App\bin\Debug\net10.0-windows\BookTranslator.exe`, open the Projects tab.
   → one chip `Untagged (n)` above the table (n = all projects, about 16), a new `Tags` column, empty.
2. Open "TAGS TEST A". In `Add a tag` type `Test Grof`, press Enter; type ` test grof ` (spaces), press `Add`; type
   `Test Lelek`, press Enter. → two chips: `Test Grof`, `Test Lelek`.
3. Open "TAGS TEST B", add `Test Grof`. → one chip.
4. Projects tab. → chips `Test Grof (2)`, `Test Lelek (1)`, `Untagged (n − 2)`; `Tags` column filled for both tests.
   Click `Test Grof`, then `Test Lelek`. → only "TAGS TEST A"; address has `?tag=Test%20Grof&tag=Test%20Lelek`.
   Open the project, press the browser Back. → the same two chips selected, the same one row.
5. Click `Untagged`. → only untagged projects, the two tag chips not selected.
6. F1: in the address bar replace the query with `?untagged=yes`, press Enter. → expected: the page works (any
   list). Record what happens (an error page = F1 confirmed). -- no error, just blank page.
7. Open "TAGS TEST A", `Run` tab, `Add to queue` (start it if it does not start). While it runs, add the tag
   `Test Running`. → accepted. Wait until the run finishes.
8. Back on "TAGS TEST A": `Clone…`, pick any profile, `Clone`. → the clone opens with tags `Test Grof`,
   `Test Lelek`, `Test Running`.

Evidence Claude reads afterwards: `tags.json` of `tags-test-a` and of the clone, `project.json` of `tags-test-a`
(`translatedTitle` set), `%LOCALAPPDATA%\BookTranslator\logs\app-20261219.log`.

## Outcome

Run on 2026-12-19 by the user; evidence read by Claude.

| Step | Result | Evidence |
|---|---|---|
| 1–5 | ✅ as expected (no deviation reported) | `tags-test-b/tags.json` = `["Test Grof"]` |
| 6 (F1) | ❌ blank page | log 08:20:38 and 08:21:23: `InvalidOperationException: Cannot parse the value 'yes' as type 'System.Boolean' for 'untagged'`, then `Unhandled exception in circuit` (the circuit dies, the page goes blank) |
| 7 | ✅ tag accepted during the run, kept after it | `tags-test-a/tags.json` = `["Test Grof","Test Lelek","Test Running"]`; `project.json` `translatedTitle` set by the run |
| 8 | ✅ clone has the three tags | `tags-test-a-qwen3-6-35b-a3b-q6-k-29-gb/tags.json` = the same three tags |

Log: the only warnings and errors of the day are the two F1 attempts (each followed by an `ObjectDisposedException`
of the dead circuit).

Verdict: F1 confirmed (review.md), fixed in todo task 14a (`untagged` is a `string?`). Step 6 re-run 2026-12-19 after
the fix: `?untagged=yes` shows the page, the last warning/error in the log is still the 08:21:23 one (before the fix).
Everything else passed. Task 14 done.

Test data to remove (with the user's approval): `tags-test-a`, `tags-test-b`,
`tags-test-a-qwen3-6-35b-a3b-q6-k-29-gb`.
