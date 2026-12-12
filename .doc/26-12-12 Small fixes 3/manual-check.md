# Small fixes 3 — Guided manual check

Proves the browser behaviour of spec §5.

## Test data

`Documents\BookTranslator\smallfixes3-check`: a copy of `eboks-1` with `slug` `smallfixes3-check` and title
`ZZ Small fixes 3 check`. Step 8 moves it to the Recycle Bin. The queue was empty and not paused.

## Start

```powershell
& "C:\Git\BookTranslator\src\BookTranslator.App\bin\Debug\net10.0-windows\BookTranslator.exe"
```

In the browser: menu **Projects**, open **ZZ Small fixes 3 check**. It opens on the **Source** tab.

Do not press **Delete project…** on any other project.

## Steps

| # | Step | Expected | Outcome |
|---|---|---|---|
| 1 | Add `X` to the Title, click **Dashboard** in the top menu | the card with **Stay** / **Discard changes** appears, the page stays | OK |
| 2 | **Stay** | same page, the title still has the `X` | OK |
| 3 | Click **Dashboard** again, then **Discard changes** | Dashboard; back on the project (menu **Projects**) the title has no `X` | OK |
| 4 | Change the title, press the browser back button | the card appears | OK |
| 5 | **Stay**, click into the Title field, press F5 | the browser's own prompt; **Cancel** keeps the typed title | OK |
| 6 | Press **Save**, click **Dashboard** | no question. Then open the project again | OK |
| 7 | Change the title, click the **Glossary** tab | the card; **Discard changes** opens Glossary | OK |
| 8 | Click the **Source** tab, change the title, **Delete project…** → **Delete** | Projects page, no question | OK |
| 9 | Read the hint on the Projects page | names EPUB, PDF, DOCX, Markdown, text and XML | OK |

If anything else happens, stop and say which step and what you saw.

## Result (2026-12-12)

The user ran all 9 steps: all OK. Checked afterwards: `logs\app-20261212.log` shows the start at 21:37:50 and no
exception or error from the run; the `smallfixes3-check` folder is gone (step 8).

After the run the warning on the Source tab was reworded (text only, not part of this check).
