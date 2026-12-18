# Manual check — Clone a project

## What and why

We check that the **Clone…** button on the project page makes a new project with another profile that has the source, glossary and trials of the original, and no run state. The automated tests prove the copying on temp folders; only the real app shows the panel, the navigation and the Trial tab.

## Setup (prepared by Claude)

*   Test book: `Documents\BookTranslator\clone-check` (title **Clone check book**), a copy of `english-translation`. Never use the original.
    *   It has: `source/English Translation.xml`, `glossary.txt` (1 line), `trials/qwen36-35b-a3b-q6k` with 3 chunks, and an `archive/` folder (must NOT appear in the clone).
    *   Profile: `qwen36-35b-a3b-q6k`. Other profiles to clone with: `qwen36-35b-a3b-q6k-copy`, `-copy-2`, `-copy-3`.
*   Queue (`%LOCALAPPDATA%\BookTranslator\queue.json`) is empty and not paused: no book starts by itself.
*   App: `src\BookTranslator.App\bin\Debug\net10.0-windows\BookTranslator.exe`, built from this branch. Start it, open the browser page from the tray icon.
*   Do NOT reuse clones from earlier runs. After the check the clones are test data (delete only with approval).

## Steps

1.  Start the app; open **Projects**, open **Clone check book**. Expect the Source tab and, next to **Delete project…**, a **Clone…** button. If it is missing: stop and tell me. -- ok
2.  On the Source tab type one letter into any settings field (do not save). Expect **Clone…** greyed out, with a hint on hover. Undo the change (or reload the page) and expect it enabled again. -- ok, but translated title and authors box dont trigger this.
3.  Press **Clone…**. Expect a panel with a Profile drop-down (first entry is NOT the current profile) and a Title box filled with `Clone check book (<profile name>)`.-- ok
4.  Change the profile in the drop-down. Expect the title to follow it. Do not press Clone yet. --ok
5.  Press **Cancel**. Expect the panel to close and nothing new in Projects. --ok
6.  Press **Clone…** again, keep the defaults, press **Clone**. Expect "Cloning…" and then the new project page (`projects/clone-check-book-…`).--ok
7.  In the new project: Source tab shows the same languages and settings; the Glossary tab has the line "The English text uses 1899 American frontier slang…"; the **Trial** tab shows the trial column of the original profile with 3 chunks.--ok
8.  In the new project open the **Run** tab. Expect no run, no progress; the **Output** tab has no files.--ok
9.  Go back to **Clone check book** (the original). Expect it unchanged: its profile, glossary, trial and the archive are as before.--ok
10.  In the original press **Clone…** again with the same profile and the same title as in step 6. Expect a second new project whose address ends with `-2`.-- bug -2 is missing. they point to the same folder
11.  (Needs the model engine; skip if it is not installed) In the original start a Trial, and while it runs press **Clone…** and **Clone**. Expect the message "A job is running for this project." in the panel and no new project. Stop the trial afterwards.

Anything else than the expected result: stop and tell me.

## Claude reads afterwards

*   `Documents\BookTranslator`: the new folders hold `source/`, `glossary.txt`, `trials/`, `project.json`, and no `chunks/`, `run.json`, `accepted.json`, `output/`, `archive/`.
*   `%LOCALAPPDATA%\BookTranslator\logs\app-YYYYMMDD.log`: no error for these steps.

## Outcome

Run with the user on 2026-12-18.

- Steps 1–9: ok. Step 2 note: the Translated title and Authors boxes save themselves on leaving the field, so they never make the Source tab dirty and never grey out **Clone…**. By design, not a defect.
- Step 10, first run: found that two clones had the identical title (the slug had `-2`, the title did not). Fixed in the same phase: the default title is numbered while another project has it, and the panel warns about a duplicate title. Rerun: ok.
- Step 11: **skipped** (engine not started). The refusal while a job runs is covered by the automated scenario `Projects.CloneRefused` only; the panel's display of it was not seen in the real app.
- Disk: the clones hold `source/`, `glossary.txt`, `trials/`, `project.json` and no `chunks/`, `run.json`, `accepted.json`, `output/`, `archive/` (`clone-check` has `archive/`, its clones do not). The original `clone-check` is unchanged.
- Log: no error or warning for these steps. Queue: empty, not paused.
- Test data left in `Documents\BookTranslator`: `clone-check`, `clone-check-book-k3dani-qwen4-35b-a3b-hu-gguf`, `…-b`, `test-antwort-auf-hiob-pdf-reading-…-gg`, `…-gg-2` (the last two are clones of a real book of yours). Not deleted.