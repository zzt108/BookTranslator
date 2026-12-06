# Output EPUB cannot be opened in Calibre: full path too long

Taken from `.doc/plans-issues.md` ("Output EPUB cannot be opened in Calibre, and its title and author are garbage",
2026-12-06), cause 1. Reported during `26-12-06 Output name and title`, task 10, with the "Antwort auf Hiob" project
(Anna's Archive source).

`OutputName` limits the stem to 150 characters regardless of the folder. Here the output folder is 114 characters
(OneDrive), the EPUB name 149, so the full path is 264 > 260 (`MAX_PATH`). Windows then hands out the 8.3 alias
`HU-JBV~1.EPU`; Calibre sees the extension `.EPU` and refuses ("Unsupported format"). A shorter copy of the same file
opens fine, so the file itself is valid.

**Expected:** the stem limit takes the folder path into account, so the full path of the `.epub` and the `.md` stays
comfortably below 260 (for example at most 240, minus the extension).

Cause 2 of the backlog entry (source metadata passed through as it is) is not part of this bug.

Branch: `bug/output-name-path-length`.
