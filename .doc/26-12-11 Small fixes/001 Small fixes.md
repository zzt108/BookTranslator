# Small fixes

Four items picked from `.doc/plans-issues.md` on 2026-12-11, to be done as one feature (user decision).

1. **A project created from an empty file.** An upload with zero bytes still became a project. Expected: an empty or
   unreadable book is refused (decision, user, 2026-12-11: corrupt and textless EPUB/PDF are refused too).
2. **`NumberedLines.Parse` throws on a non-ASCII digit in a line prefix.** `[１] x` passes the `\d` regex and
   `int.Parse` throws `FormatException`, which fails the run instead of asking again.
3. **The Setup test button has a fixed target language.** Expected: "Translate a test sentence to" with a language
   selector, and the test uses the selected language.
4. **A line with a broken `]` is asked again although its text is fine.** The model writes `[n>`, `[n~` or `[n|` in
   place of `[n]`. Decision (user, 2026-12-11): option A, accept only these three characters, and only when the number
   is the expected one and the line count matches.

Also: bring the stale entries of `.doc/plans-issues.md` up to date.
