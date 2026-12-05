# Plans and issues

Backlog of ideas and issues.

## Ideas

### Build a topic glossary from an existing translation (2026-12-05)

Request: given an English book and its Hungarian translation (a different book than the one to translate),
build a glossary for that topic, to be used when translating other books.

Not part of the current spec. Needs its own feature folder (Phase 1).

Open questions:
- Input: two EPUB files of the same book? What if their chapters do not line up one to one?
- How are term pairs found and paired: with the local model, chapter by chapter?
- How does the user review the proposed pairs before they are used?
- Is a topic glossary its own object that several projects can share, or is it copied into a project?
- The whole glossary goes into every request today: how large may it grow, and should only the terms that
  occur in the chunk be sent?

Related: the user expects Qwen with a glossary to be able to beat Google Translate; not yet compared.

### EPUB output for translations (2026-12-05)

Request: there should be EPUB output for the translations.

Current state: a full job already writes `output\<Name>.<lang>.epub` next to the Markdown file, and the Output
tab can rebuild and download it. Trial runs write no output. To clarify with the user: is something missing
beyond this (for example EPUB for trial runs, cover and metadata, keeping the source EPUB's layout and images)?

### Add translations to the Calibre and FBReader libraries (2026-12-05)

Request: add translated books to the FBReader library and the Calibre library.

Not part of the current spec. Needs its own feature folder (Phase 1).

Seen on this machine: calibre 9.20.0 (`C:\Program Files\Calibre2\calibredb.exe`) and the Microsoft Store
FBReader 2.5.2.0.

Open questions:
- Automatic after a finished job, or a button on the Output tab?
- Calibre: which library, and what happens to an earlier version of the same book after a rebuild?
- Calibre: behaviour while the Calibre GUI is open (to be checked).
- FBReader: how a book gets into its library from outside (not yet investigated).
