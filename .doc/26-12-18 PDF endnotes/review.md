# QA Review — PR B: superior-figure marks (draft PR #36)

Branch `feature/pdf-superior-figure-marks` against `main`, reviewed 2026-12-19 (Phase 4). Scope: the PR B parts of
`spec.md` (§2 PR B, §3 PR B, §4 PR B, §5 `Reading.PdfFootnoteMarks`), `todo.md` B1–B5, `manual-check.md` "PR B (B5)".

## 1. Summary & verdict

The change is small and matches the spec: two optional trailing fields on `PdfLetterInfo` (`GlyphRise`, `GlyphHeight`)
read from `letter.BoundingBox`, a computed `IsSuperiorFigure` with the specified thresholds, one `|| letter.IsSuperiorFigure`
branch in `PdfFootnoteMarks.IsRaisedDigit`, and `PdfReaderVersion` 5 → 6. `IsSuperiorFigure` has exactly one consumer
(`PdfFootnoteMarks.cs:193`); the pre-scan and `Link` both go through `Marked`, so they use the same test. No other
reader step (page zones, page numbers, headings, page footnotes, body-size metrics, mark detaching) reads the new fields,
and a superior figure keeps its body `Size`, so those steps see the same letters as before.

Build and tests: 1280 passed, 0 failed, 0 skipped; 0 warnings. The guided manual check ran: Schlütter 918/918 linked,
0 pairs rejected, ten notes compared with the page images by the user (ok); the four control books are identical on v5
and v6.

**Verdict: ready to merge.** No High or Medium findings. The findings below are test gaps and documentation points
(Low/Info); none blocks the merge.

## 2. Spec compliance checklist

| Spec item | Status | Evidence |
|---|---|---|
| §2 `PdfLetterInfo` gets optional trailing `GlyphRise`, `GlyphHeight`, 0 = unknown | ✅ | `src/BookTranslator.Core/Books/PdfLayout.cs:12-13` |
| §2 read from `letter.BoundingBox` (not the obsolete `GlyphRectangle`) | ✅ | `src/BookTranslator.Core/Books/PdfLayoutReader.cs:165-167` |
| §2 construction sites compile unchanged | ✅ (more than six, see F5) | all `new PdfLetterInfo(` in `tests/` use 7 or 8 positional arguments |
| §2 `PdfScaleInvarianceTests` scales the new fields with `k` | ✅ | `tests/BookTranslator.Specs/Units/PdfScaleInvarianceTests.cs:30-31` (`1.5 * k`, `2.6 * k`) |
| §2 `IsRaisedDigit` / `AppendWithRaisedDigits` get the superior branch | ✅ | `PdfFootnoteMarks.cs:190-193`; `AppendWithRaisedDigits` (`:164-188`) calls `IsRaisedDigit` and needed no change |
| §2 `DetachMarks` not involved | ✅ | `PdfLayoutReader.cs:107-124` uses `IsSmall` only; a body-size superior figure is never detached |
| §3 digit, `GlyphHeight > 0`, `GlyphRise ≥ 0.15 × Size`, `GlyphHeight ≤ 0.55 × Size`, ratios of the letter size | ✅ | `PdfLayout.cs:27-39` (also `Size > 0`, `Text.Length == 1`) |
| §3 no "after a letter or punctuation" condition; a superior digit after a digit is a mark | ✅ | `PdfFootnoteMarks.cs:173-187`; test `ASuperiorFigureRightAfterANumberIsAMarkAndTheNumberStays` |
| §2 `PdfReaderVersion` +1 with its comment | ✅ | `src/BookTranslator.Core/Books/PdfBookReader.cs:14-17` (6) |
| §5 example 1 `ever.27` raised → mark | ✅ unit | `PdfFootnoteMarksTests.ASuperiorFigureAtBodySizeInsideAWordIsAMark` |
| §5 example 2 body-size digit on the baseline → no mark | ✅ unit | `ABodySizeDigitOnTheBaselineIsNoMark` |
| §5 example 3 `10` + raised digit → mark; `⁶` (U+2076) never a mark | ✅ unit | `ASuperiorFigureRightAfterANumberIsAMarkAndTheNumberStays`, `ASuperscriptDigitCharacterIsNeverAMark` |
| §5 `Reading.feature` scenarios for the PR B examples | ❌ (decided in B3, see F3) | `todo.md:120` |
| §5 rules overview regenerated | ✅ unchanged (no feature file change) | `todo.md:122` |
| §5 manual check: Schlütter 9 groups / 918 notes, ten notes, other books unchanged | ✅ | `manual-check.md:94-139` |
| `.version/pr-36` marker | ✅ | `.version/pr-36` |

## 3. Findings

### F1 — The reader test cannot catch a wrong sign or a wrong box edge (Low)

**Evidence:** `tests/BookTranslator.Specs/Units/PdfStepsBoldTests.cs:44-45` accepts `0 < GlyphHeight < 2 × Size` and
`-Size < GlyphRise < Size`. The letters of `"Plain text."` have no descenders, so their real rise is about 0. If
`PdfLayoutReader.cs:167` used `BoundingBox.Top` instead of `Bottom`, every rise would be about 0.7 × size and the test
would still pass. Only the manual check (Schlütter 0 linked, controls unchanged) would show it.

**Recommendation:** tighten the assertion for this text, e.g. `Math.Abs(l.GlyphRise) < 0.1 * l.Size` (Helvetica's AFM
boxes put these letters on the baseline), and `GlyphHeight` below `Size`. Consider moving the test to
`PdfLayoutReaderTests` (it tests the reader, not bold steps).

### F2 — Threshold edges and guard clauses of `IsSuperiorFigure` are not tested (Low)

**Evidence:** `PdfLayout.cs:37-39`; `PdfFootnoteMarksTests.TheSuperiorFigureThresholdsSitInTheGapOfTheMeasuredBook`
tests 0.14 / 0.24 / 0.28 rise and 0.41 / 0.46 / 0.66 / 0.70 height, but not the exact limits (rise 0.15 → true, height
0.55 → true, the `>=`/`<=` choice), `Size ≤ 0`, a non-digit letter with a raised box (e.g. `a` set as a superior
letter), or a ligature letter (`Text.Length > 1`). Removing `Size > 0` or `char.IsAsciiDigit(Value)` from
`IsSuperiorFigure` would leave the suite green (`IsRaisedDigit` repeats the digit and length checks, so the mark
behaviour is still protected; the property itself is not).

**Recommendation:** add the two boundary rows and a non-digit row to the threshold test (Phase 5 can decide).

### F3 — `Reading.PdfFootnoteMarks` has no scenario for superior figures (Low)

**Evidence:** `spec.md:171` lists "unit tests + `Reading.feature`"; `todo.md:120` records that the in-memory PDF builder
cannot raise a glyph. That reason holds: `PdfSteps` writes Standard 14 fonts, whose digit boxes sit on the baseline, and
a text rise (`Ts`) moves the baseline together with the box, so the rise relative to the baseline stays 0. A real
scenario would need an embedded test font with superior-figure glyphs, which is out of proportion for this PR. The unit
tests cover the examples. The gap is traceability: the rules overview shows the rule as covered by its existing
scenarios only, and nothing on the rule says the PR B examples live in `PdfFootnoteMarksTests`.

**Recommendation:** accept the decision. Optionally mark the gap on the rule (`@partial` with a `Gaps:` line naming the
superior-figure examples and the unit tests); the rule tag is the user's choice.

### F4 — The rule wording does not name superior figures (Low, wording is the user's)

**Evidence:** `tests/BookTranslator.Specs/Features/Reading.feature:1222`: "a clearly smaller digit (raised, or on the
baseline in a scan)". A superior figure is drawn smaller and raised, so the sentence is still true for the reader of the
book, but in the code a superior figure has the body font size and is found by its glyph box, not by its size.

**Recommendation:** the user decides whether to add, e.g., "(raised, or on the baseline in a scan; also a digit the font
draws raised and small at body size)". Not changed by this review.

### F5 — The spec's "six construction sites" list is out of date (Info)

**Evidence:** `spec.md:69-71` names six sites. PR A added three more positional constructions that also compile
unchanged: `tests/BookTranslator.Specs/Units/PdfEndnotePairsTests.cs:37,51`, `PdfEndnotesTests.cs:23`. The claim "no
call site broken" is true (the build is green).

**Recommendation:** none needed; noted for accuracy.

### F6 — Doc comment says "at body size", the code accepts any size (Info)

**Evidence:** `PdfLayout.cs:33-34` ("a digit the font draws raised and small inside a body-size run") and the class
comment `PdfFootnoteMarks.cs:7`; `IsSuperiorFigure` and the new branch of `IsRaisedDigit` (`PdfFootnoteMarks.cs:193`)
compare the box with the letter's own `Size`, never with `bodySize`, and skip the `MarkDropRatio` baseline test. A
superior figure in a heading or a larger line is therefore also a mark. That is the desired behaviour (a note mark in a
heading is a mark), and a lowered superior glyph is not a realistic case; the comment is merely narrower than the code.

**Recommendation:** optionally reword the comment to "a digit the font draws raised and small (whatever its font size)".

### F7 — Unmeasured false-positive classes (Info, risk accepted in spec §4)

**Evidence:** `PdfLayout.cs:37-39`. Checked by reasoning against the thresholds:
- old-style figures (`0 1 2` at x-height, height ≈ 0.45–0.5) pass the height test but fail the rise test (rise ≈ 0): safe;
- drop caps, headings, table numbers, normal digits: rise ≤ 0: safe;
- Unicode superscripts (`²`, `⁶`) and fraction characters (`½`) are not ASCII digits: safe (tested for U+2076);
- ordinals with superior letters (`1ˢᵗ`): letters, not digits: safe;
- **not safe:** a font that also uses superior-figure glyphs for exponents or units (`10⁶`, `m²` typed as ASCII digits)
  or for fraction numerators (OpenType `frac`). Such a digit becomes a mark candidate; if it pairs with nothing it stays
  printed, but in the endnote pre-scan a stray `1` starts a new group (`PdfEndnoteGroup.Restarts`) and a stray duplicate
  number could take the pairing before the real mark of that number.

The existing small-raised-digit branch has the same exposure, the 80% fit protects against wholesale damage, and the
control books show no change, but none of the control books uses superior glyphs, so this class is unmeasured.

**Recommendation:** no code change now; if a book with superior-figure exponents turns up, it is a backlog item.

### F8 — Rotated text (Info)

**Evidence:** `PdfLayoutReader.cs:167` computes `BoundingBox.Bottom - StartBaseLine.Y` and `BoundingBox.Height`. For
text rotated by 90° or 270° these do not mean rise and height. Reasoning: at 90° the box starts at the baseline point
(rise ≈ 0), at 270° it lies below it (rise < 0), so neither passes the rise test; the failure mode is a missed mark, not
a false one. The rest of the line model (left edge, baseline) does not handle rotated text either.

**Recommendation:** none.

No logic errors, memory leaks or broken consumers were found. The ligature case is handled twice (`Text.Length == 1` in
both `IsSuperiorFigure` and `IsRaisedDigit`, and the word-text guard at `PdfFootnoteMarks.cs:167-171`). Adding fields to
the positional record changes its equality and `Deconstruct`; no code compares or deconstructs `PdfLetterInfo`.

## 4. Build, tests, manual check

- `dotnet build BookTranslator.slnx`: Core and Specs build with 0 warnings, 0 errors. The App project's copy step failed
  with MSB3021/MSB3026 because the app was running (`BookTranslator.exe`, PID 53896, locks
  `src/BookTranslator.App/bin/Debug/net10.0-windows/BookTranslator.Core.dll`). Built separately into a scratch output
  folder, the App compiles with 0 warnings, 0 errors. Not a code issue.
- `dotnet test BookTranslator.slnx`: **1280 passed, 0 failed, 0 skipped** (`BookTranslator.Specs.dll`).
- Guided manual check (`manual-check.md` "PR B (B5)"): ran on a scratchpad copy of Schlütter with commit `dbe0d63`.
  Reader 5: `0 notes, 0 linked`; reader 6: `endnotes: 918 notes, 918 linked, 0 pairs rejected`, 1836 `[^n]` (918
  marks + 918 note labels), paragraphs 871 → 1878. Ten notes (1, 60, 150, 260, 380, 500, 620, 740, 850, 918) compared
  with the page images by the user: ok. Wallace, Dream Yoga, Magid and Beyond Belief: same paragraph count and same
  SHA-256 of the text on v5 and v6.
- **Out of scope (not a PR B finding):** a paragraph after a mark starts in lower case
  (`...the climate.[^3] the elite Chan clergy`). The same lower case is on `main` (`climate.3 the elite`): the book sets
  the first word of a paragraph in small caps, and the reader keeps the lower-case letters. Backlog candidate.

## 5. Recommended follow-ups

1. F1: **fixed (T-B6)**: `TheReaderGivesTheGlyphBoxOfEveryLetter` now needs |rise| < 0.1 x size and height < size; with `BoundingBox.Top` in the reader it fails. Not moved to `PdfLayoutReaderTests`.
2. F2: **fixed (T-B6)**: `TheSuperiorFigureLimitsThemselvesCount` (exact limits) and `OnlyASingleAsciiDigitWithAKnownSizeCanBeASuperiorFigure` (non-digit, size 0, ligature); each fails with its mutation.
2a. F6: **fixed (T-B6)**: the doc comments say "whatever its font size".
3. F3/F4: the user decides on a `@partial` + `Gaps:` note and on the rule wording of `Reading.PdfFootnoteMarks`.
4. Backlog: the small-caps first word (out-of-scope note above); F7 only if a book shows it.

## 6. As-built design

How a letter becomes a mark. No deviation from the spec's PR B design; the spec diagram (§6) covers PR A's flow and is
unchanged by PR B, which only widens the mark test that both the pre-scan and `Link` use.

```plantuml
@startuml
start
:PdfLayoutReader.Letter: PdfPig letter;
:PdfLetterInfo(Size, Baseline, ...,\nGlyphRise = BoundingBox.Bottom - StartBaseLine.Y,\nGlyphHeight = BoundingBox.Height);
note right: PR B: new optional fields, 0 = unknown
:DetachMarks: small words only (IsSmall);
note right: superior figures have body size,\nthey stay inside their word
:page cleanup, page footnotes, endnote runs (PR A);
:Marked(line) -> AppendWithRaisedDigits(word);
if (IsRaisedDigit(letter)?) then (yes)
  :digit joins the mark run;
else (no)
  :letter is text;
endif
:mark run -> Put(label);
if (called from PreScan?) then (yes)
  :record label (not a page-note mark)\n-> endnote groups (restart rule);
else (Link)
  if (page note or endnote pair?) then (yes)
    :ReferenceSlot + note key;
  else (no)
    :label stays printed;
  endif
endif
stop
@enduml
```

```plantuml
@startuml
start
:IsRaisedDigit(letter, lineBaseline, bodySize);
if (Text.Length == 1 and ASCII digit?) then (yes)
  if (IsSmall(bodySize) and baseline not dropped\n(> lineBaseline - bodySize / 24)?) then (yes)
    :mark (existing branch);
    stop
  elseif (IsSuperiorFigure?) then (yes)
    :mark (PR B branch);
    note right: Size > 0, GlyphHeight > 0,\nGlyphRise >= 0.15 x Size,\nGlyphHeight <= 0.55 x Size;\nno body-size or baseline test (F6)
    stop
  else (no)
    :not a mark;
    stop
  endif
else (no)
  :not a mark;
  stop
endif
@enduml
```
