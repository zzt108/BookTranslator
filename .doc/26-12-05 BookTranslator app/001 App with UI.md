# 001 — App with UI

## Original request (2026-12-05)

Starting point: a console tool generated in a Claude chat (`Program.cs`, `Options.cs`, `BookReader.cs`,
`Chunker.cs`, `EpubWriter.cs`, `LlmClient.cs`, `Prompts.cs`, Hungarian `README.md`).

- I need an app with UI.
- The app should help me set up, manage and monitor the AI.
- Use slnx.
- `README.md` should be English and describe the final app, not the initial state. The current
  `README.md` can be archived.

## Decisions from the brainstorm

1. UI: Blazor Server, hosted in a tray app (one `BookTranslator.exe`, tray icon, browser UI on
   `localhost` only; LAN access later, with authentication).
2. AI engine: `llama-server` (llama.cpp). The app installs it and downloads models into its own folder,
   starts/stops it as a child process, and always shows the manual alternative.
3. No CLI. Overnight runs are started from the app (sleep is blocked during a run, optional delayed start).
   One active job at a time; no queue in v1.
4. A book is a project (folder with settings, glossary, chunks, trials, output). Trial runs are kept per
   model profile. Chunks can be reviewed, edited and re-translated in the UI (plain text editor, no
   paragraph alignment).
5. Model profiles: model + server arguments + request parameters + prompt strategy. Two built-in
   profiles (Qwen3.6-35B-A3B, TranslateGemma 12B). Manual `--n-cpu-moe`, no auto-tuning in v1.
6. Dashboard: engine state, VRAM/GPU/RAM, job progress, token/s, ETA, live log, end-of-run summary.
   No history or charts in v1.
7. UI language: English. No installer. Example Mapping: yes, for the core (not the UI).
