Feature: StringTable

  Rule: StringTable.UnknownFormat
    An `.xml` is accepted only when a known string table format recognizes its root element; otherwise it is refused at upload with the root it has.

    Scenario: A known root element is recognized
      When the string table file "<StringTable><String id='0x1'>Yes</String></StringTable>" is read
      Then the string table is read as "RDR2 string table"

    Scenario Outline: Another file is refused
      When the string table file <file> is read
      Then the string table is refused with <reason>

      Examples:
        | file              | reason                                           |
        | "<resources/>"    | "unknown string table format (root <resources>)" |

    # The XML parser's message is localized by .NET, so only the refusal itself is checked.
    Scenario: A file that is not well-formed is refused
      When the string table file "<StringTable>" is read
      Then the string table is refused

  Rule: StringTable.Rdr2Structure
    An RDR2 string table is a `<StringTable>` root holding only `<String>` elements, each with a unique `id` as its only attribute and text without a line break as its only content. Anything else is refused at upload with the reason.

    Scenario Outline: An unexpected structure is refused
      When the string table file <file> is read
      Then the string table is refused with <reason>

      Examples:
        | file                                                                          | reason              |
        | "<StringTable><String id='0x1'><b/></String></StringTable>"                   | "a child element"   |
        | "<StringTable><String id='0x1'>a</String><String id='0x1'>b</String></StringTable>" | "duplicate id" |
        | "<StringTable><String id='0x1' n='2'>a</String></StringTable>"                | "another attribute" |
        | "<StringTable><String>a</String></StringTable>"                               | "without an id"     |
        | "<StringTable><Text id='0x1'>a</Text></StringTable>"                          | "<Text>"            |
        | "<StringTable><String id='0x1'>a&#10;b</String></StringTable>"                | "line break in 0x1" |
        | "<StringTable>a</StringTable>"                                                | "unexpected text"   |

    Scenario: An empty string is accepted
      When the string table file "<StringTable><String id='0x1'></String></StringTable>" is read
      Then the string table is read as "RDR2 string table"
      And the string table entries are "0x1="

  Rule: StringTable.Rdr2RoundTrip
    An RDR2 string table in the layout of the game files, read and written back without a translation, is byte-for-byte the source: declaration, indentation, line ends, final newline or none, escaping and order.

    Scenario Outline: An unchanged table gives the same bytes
      When the fixture <fixture> is read and written back unchanged
      Then the written file is byte for byte the fixture <fixture>

      Examples:
        | fixture                  |
        | "strings-newline.xml"    |
        | "strings-no-newline.xml" |

    Scenario Outline: A text is written escaped and closed
      When an RDR2 table with the text <text> is written
      Then the written file contains <line>

      Examples:
        | text         | line                                            |
        | "a & b <br>" | "<String id="0x1">a &amp; b &lt;br&gt;</String>" |
        | ""           | "<String id="0x1"></String>"                     |

  Rule: StringTable.Rdr2Tokens
    In an RDR2 string table, the dialogue mark `~z~`, the subtitle timings `~sl…~` and the numbered placeholders are structural tokens; every other `~…~` is a formatting token.

    Scenario Outline: A token is structural or formatting
      When the RDR2 tokens of <text> are listed
      Then the structural tokens are <structural> and the formatting tokens are <formatting>

      Examples:
        | text             | structural       | formatting    |
        | "~z~"            | "~z~"            | (none)        |
        | "~sl:0.0:3.5~"   | "~sl:0.0:3.5~"   | (none)        |
        | "~sl:~"          | "~sl:~"          | (none)        |
        | "~1~"            | "~1~"            | (none)        |
        | "~1p~"           | "~1p~"           | (none)        |
        | "~s~"            | (none)           | "~s~"         |
        | "~COLOR_RED~"    | (none)           | "~COLOR_RED~" |
        | "~~"             | (none)           | "~~"          |
        | "a ~ b"          | (none)           | (none)        |

  Rule: StringTable.StructuralTokens
    A translation keeps the source's structural tokens, as its format defines them, in any order; one that loses or adds such a token fails.

    Scenario Outline: Structural tokens are compared
      When the translation <translation> of <source> is checked for tokens
      Then the token failure is <failure>

      Examples:
        | source                       | translation                  | failure                    |
        | "~z~~sl:0.0:3.5~A~sl:0.2~B"  | "~z~~sl:0.0:3.5~X~sl:0.2~Y"  | (null)                     |
        | "~z~~sl:0.0:3.5~A~sl:0.2~B"  | "~z~~sl:0.0:3.5~XY"          | "structural tokens differ" |
        | "A"                          | "~1~ X"                      | "structural tokens differ" |
        | "~1~ and ~2~"                | "~2~ és ~1~"                 | (null)                     |

  Rule: StringTable.FormatTokens
    A translation whose formatting tokens, as its format defines them, differ from the source's is kept with a warning.

    Scenario Outline: Formatting tokens are compared
      When the translation <translation> of <source> is checked for tokens
      Then the token failure is (null)
      And the token warning is <warning>

      Examples:
        | source        | translation  | warning                |
        | "~s~Press~s~" | "Nyomd"      | "format tokens differ" |
        | "~o~X~s~"     | "~o~Y~s~"    | (null)                 |

  Rule: StringTable.TranslateOnce
    A text that occurs under several ids is sent once, and every one of those ids gets its translation.

    Scenario: A repeated text is in one batch only
      Given the string table texts "Yes", "No", "Yes"
      When the batches are planned with 300 words
      Then the texts to translate are "Yes", "No"

    Scenario: Every id with that text gets the translation
      Given a string table project with the texts "Yes", "Yes"
      When the book is translated
      And the output is rebuilt
      Then the model was asked 1 time
      And the output table holds "0x1=hu Yes", "0x2=hu Yes"

  Rule: StringTable.CopyWithoutLetters
    A text with no letter outside its tokens is not sent to the model and appears in the output unchanged.

    Scenario: A text without a letter is not sent
      Given the string table texts "~1~ 50%", "~s~...", "", "~COLOR_RED~", "Yes"
      When the batches are planned with 300 words
      Then the texts to translate are "Yes"

    Scenario: A text without a letter is copied to the output
      Given a string table project with the texts "~1~ 50%", "Yes"
      When the book is translated
      And the output is rebuilt
      Then the output table holds "0x1=~1~ 50%", "0x2=hu Yes"

  Rule: StringTable.BatchLimit
    Texts go to the model in source order, in batches of at most the chunk size in words and at most 40 texts; a longer text is a batch of its own.

    Scenario: At most 40 texts go together
      Given 41 different string table texts of 2 words
      When the batches are planned with 300 words
      Then the batch sizes are "40", "1"
      And the oversized batches are (none)

    Scenario Outline: The word limit cuts the batches
      Given string table texts of <words> words
      When the batches are planned with 300 words
      Then the batch sizes are <sizes>
      And the oversized batches are <oversized>

      Examples:
        | words            | sizes         | oversized |
        | "200", "150"     | "1", "1"      | (none)    |
        | "150", "150"     | "2"           | (none)    |
        | "10", "400", "5" | "1", "1", "1" | "2"       |

    Scenario: Chinese texts are cut by their characters
      Given the string table texts "上善若水。", "水善利万物。", "道可道。"
      When the batches of "Chinese" texts are planned with 10 words
      Then the batch sizes are "2", "1"

    Scenario: A Chinese project batches its texts by their characters
      Given a string table project with the texts "上善若水。", "水善利万物。", "道可道。"
      And the project is translated from "Chinese"
      And a chunk holds at most 10 words
      When the book is translated
      Then the model was asked 2 times

  Rule: StringTable.NumberedLines
    A batch is sent as numbered lines and its response must hold exactly the same numbers, once each and in order, with text the file can hold. A number is written with the digits `0` to `9`.

    Scenario Outline: A complete response is read
      When the response <response> is read as <count> numbered lines
      Then the numbered texts are <texts>

      Examples:
        | response                 | count | texts    |
        | "[1] A\n[2] B"          | 2     | "A", "B" |
        | "<think>x</think>[1] A"  | 1     | "A"      |
        | "[1]  A "                | 1     | "A"      |

    Scenario Outline: Anything else is refused
      When the response <response> is read as <count> numbered lines
      Then the response is refused with <reason>

      Examples:
        | response                 | count | reason             |
        | "[2] B\n[1] A"          | 2     | "order"            |
        | "[1] A"                  | 2     | "missing 2"        |
        | "[1] A\n[2] B\n[3] C"  | 2     | "extra 3"          |
        | "[1] A\n[1] B"          | 2     | "duplicate 1"      |
        | "Here it is:\n[1] A"    | 1     | "unnumbered line"  |
        | "[1] "                   | 1     | "empty text for 1" |
        | "   "                    | 1     | "empty response"   |
        | "[1] A\u0001"            | 1     | "invalid character in 1" |
        | "[１] A"                 | 1     | "unnumbered line"  |
        | "[١] A"                  | 1     | "unnumbered line"  |

    Scenario Outline: An unnumbered line is named with the start of its text
      When the response <response> is read as 1 numbered lines
      Then the refusal reads <reason>

      Examples:
        | response | reason |
        | "Here it is:\n[1] A" | "unnumbered line 1 of 2: "Here it is:"" |
        | "[1] A\nB" | "unnumbered line 2 of 2: "B"" |
        | "[1] A\n\n  \nB" | "unnumbered line 2 of 2: "B"" |
        | "[1] A\nxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx" | "unnumbered line 2 of 2: "xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx…"" |
        | "[1] A\nx\u0001y" | "unnumbered line 2 of 2: "x?y"" |
        | "[1] A\n[2~B" | "unnumbered line 2 of 2: "[2~B"" |

  Rule: StringTable.Salvage
    A batch answer of two or more strings that fails the numbering but has as many lines as were asked, each starting with its own number, keeps its good lines; a line whose prefix lost its `]`, or whose text is empty or cannot be written, is asked alone, and the batch is not asked again. A string asked alone is never salvaged.

    Scenario Outline: The good lines of an answer are kept
      When the response <response> is salvaged as 3 numbered lines
      Then the kept lines are <kept>
      And the salvage reason is <reason>

      Examples:
        | response                 | kept           | reason                                       |
        | "[1] a\n[2~b\n[3] c"      | "1: a", "3: c" | "unclosed prefix in 2"                       |
        | "[1] a\n[2]\n[3] c"       | "1: a", "3: c" | "empty text for 2"                           |
        | "[1] a\n[2] b\u0001\n[3] c" | "1: a", "3: c" | "invalid character in 2"                  |
        | "[1] a\n[2~b\n[3~c"       | "1: a"         | "unclosed prefix in 2; unclosed prefix in 3" |
        | "[1] a\n[2 b\n[3] c"      | "1: a", "3: c" | "unclosed prefix in 2"                       |
        | "[1] a\n[2> b\n[3] c"     | "1: a", "3: c" | "unclosed prefix in 2"                       |
        | "[1] a\n[2\n[3] c"        | "1: a", "3: c" | "unclosed prefix in 2"                       |

    Scenario Outline: An answer that is not proven line by line is not salvaged
      When the response <response> is salvaged as 3 numbered lines
      Then the kept lines are (none)
      And the salvage reason is (null)

      Examples:
        | response             |
        | "[1] a\n[23 b\n[3] c" |
        | "[1] a\nb\n[3] c"     |
        | "[1] a\n[２] b\n[3] c"  |
        | "[1] a\n[2~b"         |
        | "[1] a\n[2] b\n[3] c"  |

    Scenario: Only the line that lost its bracket is asked alone
      Given a string table project with the texts "Alpha", "Beta", "Gamma"
      And the model then answers 1 time with the lines "[1] x\n[2 y\n[3] z"
      When the book is translated
      Then the model was asked 2 times
      And batch 1 is stored as "[1] x\n[2] hu Beta\n[3] z"
      And batch 1 has the warning (null)
      And the notes are "0001_0001: asking 1 string one by one (unclosed prefix in 2)"
      And the run counts 0 retries

    Scenario: A salvaged answer still asks a line with differing tokens
      Given a string table project with the texts "~1~ Alpha", "Beta", "Gamma"
      And the model then answers 1 time with the lines "[1] x\n[2 y\n[3] z"
      When the book is translated
      Then the model was asked 3 times
      And batch 1 is stored as "[1] hu ~1~ Alpha\n[2] hu Beta\n[3] z"
      And the notes are "0001_0001: asking 2 strings one by one (unclosed prefix in 2; structural tokens differ)"

    Scenario: A string asked alone is not salvaged
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 1 time with the lines "[1] x\n[2 y"
      And the model then answers 3 times with the lines "[1 y"
      When the book is translated
      Then the model was asked 4 times
      And batch 1 is stored as "[1] x\n[2] Beta"
      And batch 1 has the warning "line 2: source text kept (unnumbered line 1 of 1: "[1 y")"

  Rule: StringTable.BentPrefix
    In a model answer with as many lines as were asked, a line that starts with `[`, its own number and `>`, `~` or `|` is read as if that character were `]`, unless a token of the string table starts there. The answer as it came is what gets saved when it is refused. An edit on the Review tab and a stored batch are never repaired.

    Scenario Outline: A bent bracket is closed only when it is proven
      When the bent prefixes of <response> are closed for 2 lines
      Then the closed answer is <closed answer> with <closed> closed

      Examples:
        | response           | closed answer      | closed |
        | "[1] a\n[2> b"     | "[1] a\n[2] b"     | 1      |
        | "[1~a\n[2\| b"     | "[1]a\n[2] b"      | 2      |
        | "[1] a\n[2> ~z~b"  | "[1] a\n[2] ~z~b"  | 1      |
        | "[1] a\n[2~z~b"    | "[1] a\n[2~z~b"    | 0      |
        | "[1] a\n[2~Z~b"    | "[1] a\n[2~Z~b"    | 0      |
        | "[1] a\n[23> b"    | "[1] a\n[23> b"    | 0      |
        | "[1] a\n[2) b"     | "[1] a\n[2) b"     | 0      |
        | "[1] a\n[2 b"      | "[1] a\n[2 b"      | 0      |
        | "[1> a"            | "[1> a"            | 0      |
        | "[1] a\n  [2> b"   | "[1] a\n  [2] b"   | 1      |

    Scenario: A closed prefix keeps the line
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 1 time with the lines "[1] x\n[2> y"
      When the book is translated
      Then the model was asked 1 time
      And batch 1 is stored as "[1] x\n[2] y"
      And batch 1 has the warning (null)
      And the notes are "0001_0001: closed 1 broken prefix"
      And the rejected answers are (none)

    Scenario: Every closed prefix is counted
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 1 time with the lines "[1~ x\n[2| y"
      When the book is translated
      Then batch 1 is stored as "[1] x\n[2] y"
      And the notes are "0001_0001: closed 2 broken prefixes"

    Scenario: A string asked alone is closed too
      Given a string table project with the texts "Alpha"
      And the model then answers 1 time with the lines "[1~x"
      When the book is translated
      Then the model was asked 1 time
      And batch 1 is stored as "[1] x"

    Scenario: A broken token left behind is caught by the token check
      Given a string table project with the texts "~z~Alpha", "Beta"
      And the model then answers 1 time with the lines "[1~z>x\n[2] y"
      When the book is translated
      Then the model was asked 2 times
      And batch 1 is stored as "[1] hu ~z~Alpha\n[2] y"
      And the notes are "0001_0001: closed 1 broken prefix", "0001_0001: asking 1 string one by one (structural tokens differ)"

    Scenario: A refused answer is handed over as it came
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 1 time with the lines "[1> x\n[2 y"
      When the book is translated
      Then batch 1 is stored as "[1] x\n[2] hu Beta"
      And the rejected answers are "0001_0001 attempt 1 of 3: unclosed prefix in 2"
      And rejected answer 1 was asked "[1] Alpha\n[2] Beta" and answered "[1> x\n[2 y"

    Scenario: A stored batch is never repaired
      Given a string table project with the texts "Alpha", "Beta"
      And batch 1 is stored as "[1] x\n[2~y"
      When the book is translated
      Then the model was asked 0 times
      And batch 1 is stored as "[1] x\n[2~y"
      And the output table holds "0x1=Alpha", "0x2=Beta"

    Scenario: A refused answer writes no note about its closed prefix
      Given a string table project with the texts "Alpha"
      And the model then answers 3 times with the lines "[1> "
      When the book is translated
      Then the model was asked 3 times
      And batch 1 is stored as "[1] Alpha"
      And batch 1 has the warning "line 1: source text kept (empty text for 1)"
      And the notes are "0001_0001: retry 1 (empty text for 1)", "0001_0001: retry 2 (empty text for 1)"

  Rule: StringTable.RejectedAnswer
    Every string table answer refused or salvaged for its numbering is handed over with its attempt, its reason, what was asked and the answer as it came; an empty, cut-off or token-differing answer is not.

    Scenario: Every refused attempt of a batch is handed over
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 3 times with the lines "[1] x"
      When the book is translated
      Then the rejected answers are "0001_0001 attempt 1 of 3: missing 2", "0001_0001 attempt 2 of 3: missing 2", "0001_0001 attempt 3 of 3: missing 2"
      And rejected answer 1 was asked "[1] Alpha\n[2] Beta" and answered "[1] x"
      And rejected answer 3 was asked "[1] Alpha\n[2] Beta" and answered "[1] x"

    Scenario: A salvaged answer is handed over with the reason of its broken lines
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 1 time with the lines "[1] x\n[2 y"
      When the book is translated
      Then the rejected answers are "0001_0001 attempt 1 of 3: unclosed prefix in 2"
      And rejected answer 1 was asked "[1] Alpha\n[2] Beta" and answered "[1] x\n[2 y"

    Scenario: Only the refused attempt is handed over
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 1 time with the lines "[1] x"
      When the book is translated
      Then the rejected answers are "0001_0001 attempt 1 of 3: missing 2"

    Scenario: A string asked alone is handed over too
      Given a string table project with the texts "Alpha"
      And the model then answers 3 times with the lines "[2] x"
      When the book is translated
      Then the rejected answers are "0001_0001 attempt 1 of 3: extra 2", "0001_0001 attempt 2 of 3: extra 2", "0001_0001 attempt 3 of 3: extra 2"
      And rejected answer 1 was asked "[1] Alpha" and answered "[2] x"

    Scenario: A retranslation hands over its refused answers
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 1 time with the lines "[1] x"
      When batch 1 is translated again
      Then the rejected answers are "0001_0001 attempt 1 of 3: missing 2"

    Scenario Outline: An answer with intact or no numbering is not handed over
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers <times> times with the lines <answer>
      When the book is translated
      Then the rejected answers are (none)

      Examples:
        | times | answer                         |
        | 3     | ""                             |
        | 1     | "[1] hu Alpha\\n[2] Beta ~z~"  |
        | 1     | "[1] hu Alpha\\n[2] hu Beta"   |

    Scenario: A cut-off answer is not handed over
      Given a string table project with the texts "Alpha", "Beta"
      And the next 1 response is cut off
      When the book is translated
      Then the rejected answers are (none)

  Rule: StringTable.Request
    A batch request carries the string table rules, the format's notes and the glossary in the system message and only the batch's numbered lines in the user message, never a previous batch.

    Scenario: The messages of a batch
      When the string table request is built for "Yes", "No" with the glossary "Arthur = Arthur"
      Then the system message holds "string table", "exactly one line for each input line", "Red Dead Redemption 2", "Arthur = Arthur"
      And the user message is "TEXT TO TRANSLATE:\n[1] Yes\n[2] No"

    Scenario: A batch request holds nothing of the batch before
      Given a string table project with the texts "Alpha", "Beta"
      And a chunk holds at most 1 word
      When the book is translated
      Then the model was asked 2 times
      And request 2 does not hold "Alpha"

  Rule: StringTable.NoTitle
    A string table run never asks the model for a title.

    Scenario: A string table without a translated title
      Given a string table project with the texts "Alpha", "Beta"
      And the project has no translated title
      And a chunk holds at most 1 word
      When the book is translated
      Then the model was asked 2 times

  Rule: StringTable.BatchRetry
    A batch whose answer has broken numbering and cannot be salvaged is asked again at once, at most three times in all; a cut-off batch answer is not asked again; strings whose structural tokens differ do not make the batch be asked again.

    Scenario: Numbering broken to the end sends the strings one by one
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 3 times with the lines "[1] x"
      When the book is translated
      Then the model was asked 5 times
      And batch 1 is stored as "[1] hu Alpha\n[2] hu Beta"
      And batch 1 has the warning (null)

    Scenario: Numbering broken once is asked again as a batch
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 1 time with the lines "[1] x"
      When the book is translated
      Then the model was asked 2 times
      And batch 1 is stored as "[1] hu Alpha\n[2] hu Beta"
      And batch 1 has the warning (null)

    Scenario: A salvaged answer is not asked again as a batch
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 1 time with the lines "[1] x\n[2 y"
      When the book is translated
      Then the model was asked 2 times
      And batch 1 is stored as "[1] x\n[2] hu Beta"

    Scenario: An answer salvaged on the second attempt ends the retries
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 1 time with the lines "[1] x"
      And the model then answers 1 time with the lines "[1] x\n[2 y"
      When the book is translated
      Then the model was asked 3 times
      And the notes are "0001_0001: retry 1 (missing 2)", "0001_0001: asking 1 string one by one (unclosed prefix in 2)"
      And the run counts 1 retry
      And the rejected answers are "0001_0001 attempt 1 of 3: missing 2", "0001_0001 attempt 2 of 3: unclosed prefix in 2"

    Scenario: Empty answers to the end send the strings one by one
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 3 times with the lines ""
      When the book is translated
      Then the model was asked 5 times
      And batch 1 is stored as "[1] hu Alpha\n[2] hu Beta"
      And batch 1 has the warning (null)

    Scenario: A cut-off batch is not asked again
      Given a string table project with the texts "Alpha", "Beta"
      And the next 1 response is cut off
      When the book is translated
      Then the model was asked 3 times
      And batch 1 is stored as "[1] hu Alpha\n[2] hu Beta"
      And batch 1 has the warning (null)

    Scenario: Only the string that lost a structural token is asked again
      Given a string table project with the texts "~1~ Alpha", "Beta"
      And the model then answers 1 time with the lines "[1] x\n[2] y"
      When the book is translated
      Then the model was asked 2 times
      And batch 1 is stored as "[1] hu ~1~ Alpha\n[2] y"

  Rule: StringTable.Fallback
    The strings a batch could not give are asked one by one, each at most three times in all; a string that still fails goes to the supporting sources, and without one keeps its source text, gets a warning, and the run goes on. Only a failure to reach the model stops the run.

    Scenario: A string asked alone is asked again after a cut-off
      Given a string table project with the texts "Alpha", "Beta"
      And the next 2 responses are cut off
      When the book is translated
      Then the model was asked 4 times
      And batch 1 is stored as "[1] hu Alpha\n[2] hu Beta"
      And batch 1 has the warning (null)

    Scenario: A string that still fails keeps its source text
      Given a string table project with the texts "Alpha", "Beta"
      And the model cannot translate "Beta"
      When the book is translated
      Then the model was asked 7 times
      And batch 1 is stored as "[1] hu Alpha\n[2] Beta"
      And batch 1 has the warning "line 2: source text kept (unnumbered line 1 of 1: "no idea")"

    Scenario: A batch of one is not asked in smaller pieces
      Given a string table project with the texts "Alpha"
      And the model cannot translate "Alpha"
      When the book is translated
      Then the model was asked 3 times
      And batch 1 is stored as "[1] Alpha"
      And batch 1 has the warning "line 1: source text kept (unnumbered line 1 of 1: "no idea")"

    Scenario: A string asked alone with an unclosed prefix keeps its source text
      Given a string table project with the texts "Alpha"
      And the model then answers 3 times with the lines "[1 x"
      When the book is translated
      Then the model was asked 3 times
      And batch 1 is stored as "[1] Alpha"
      And batch 1 has the warning "line 1: source text kept (unnumbered line 1 of 1: "[1 x")"

    Scenario: A model that cannot be reached stops the run
      Given a string table project with the texts "Alpha", "Beta"
      And the next 3 requests fail with the HTTP error "HTTP 500"
      When the book is translated and the run fails
      Then the run failed with "HTTP 500"
      And the model was asked 3 times

    Scenario: A model lost while asking a string alone stops the run
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 3 times with the lines "[1] x"
      And the next 3 requests fail with the HTTP error "HTTP 500"
      When the book is translated and the run fails
      Then the run failed with "HTTP 500"
      And the model was asked 6 times

  Rule: StringTable.SameIdsAndOrder
    The output holds every id of the source exactly once, in the source's order.

    Scenario: The ids keep their order
      Given a string table project with the entries "0x3=C", "0x1=A", "0x2=B"
      When the book is translated
      And the output is rebuilt
      Then the output table holds "0x3=hu C", "0x1=hu A", "0x2=hu B"

  Rule: StringTable.EdgeWhitespace
    A translation gets the leading and trailing whitespace of its source text, whatever the model put around it.

    Scenario Outline: The source's edges are put back
      Given a string table project with the texts <source>
      And the model then answers 1 times with the lines <answer>
      When the book is translated
      And the output is rebuilt
      Then the output table holds <output>

      Examples:
        | source | answer    | output     |
        | " x "  | "[1] A"   | "0x1= A "  |
        | "x"    | "[1]  A " | "0x1=A"    |

  Rule: StringTable.Untranslated
    Strings whose batch is not translated yet, or whose stored batch is unreadable, keep their source text, so the output is always complete.

    Scenario: A batch that is not translated yet keeps its source text
      Given a string table project with the texts "Alpha", "Beta"
      And a chunk holds at most 1 word
      And batch 1 is stored as "[1] x"
      When the output is rebuilt
      Then the output table holds "0x1=x", "0x2=Beta"

    Scenario: A stored batch with a line missing is left out
      Given a string table project with the texts "Alpha", "Beta"
      And batch 1 is stored as "[1] x"
      When the output is rebuilt
      Then the output table holds "0x1=Alpha", "0x2=Beta"

  Rule: StringTable.OutputName
    The output is named after the source file with the From language's name replaced by the To language's name; without it, `<language code> - <name>.xml`. The name is never shortened.

    Scenario Outline: The language name in the file name is replaced
      When the string table output name is built for <file> from <from> to "Hungarian"
      Then the string table output is named <name>

      Examples:
        | file                          | from      | name                               |
        | "English Translation.xml"     | "English" | "Hungarian Translation.xml"        |
        | "english strings.xml"         | "English" | "Hungarian strings.xml"            |
        | "GermanMini Translation.xml"  | "German"  | "hu - GermanMini Translation.xml"  |
        | "English_Translation.xml"     | "English" | "hu - English_Translation.xml"     |
        | "strings.xml"                 | "English" | "hu - strings.xml"                 |
        | "Englishman.xml"              | "English" | "hu - Englishman.xml"              |

    Scenario: A long path does not shorten the name
      When the string table output name is built for "English Translation.xml" in a folder of 230 characters
      Then the string table output is named "Hungarian Translation.xml"
      And the string table path note is set

  Rule: StringTable.OutputCleanup
    After the output is written, other `.xml` files of the output folder are deleted; other files are left alone, and one that cannot be deleted is reported.

    Scenario: Old tables go, other files stay
      Given a string table project with the texts "Alpha"
      And the output folder holds the files "old.xml", "x.md"
      When the output is rebuilt
      Then the output folder holds exactly the files "Hungarian Translation.xml", "x.md"
      And no old file is reported as not deleted

    Scenario: An old table in use is reported
      Given a string table project with the texts "Alpha"
      And the output folder holds the files "old.xml"
      And the file "old.xml" in the output folder is open in another program
      When the output is rebuilt
      Then the old file "old.xml" is reported as not deleted

  Rule: StringTable.ReviewSave
    An edited batch is saved only if its numbered lines are intact; a token difference is saved with a warning.

    Scenario: An edit that loses a line is refused
      Given a string table project with the texts "~sl:0.2~Alpha", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] ~sl:0.2~x"
      Then the edit is refused with "missing 2"
      And batch 1 is stored as "[1] hu ~sl:0.2~Alpha\n[2] hu Beta"

    Scenario: An edit that loses the bracket of a prefix is refused
      Given a string table project with the texts "Alpha", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] x\n[2~y"
      Then the edit is refused with "unnumbered line 2 of 2"
      And batch 1 is stored as "[1] hu Alpha\n[2] hu Beta"

    Scenario: An edit that loses a structural token is saved with a warning
      Given a string table project with the texts "~sl:0.2~Alpha", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] x\n[2] y"
      Then batch 1 is stored as "[1] x\n[2] y"
      And batch 1 has the warning "line 1: structural tokens differ"

    Scenario: A valid edit clears the warning
      Given a string table project with the texts "~sl:0.2~Alpha", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] x\n[2] y"
      And batch 1 is edited to "[1] ~sl:0.2~x\n[2] y"
      Then batch 1 has the warning (null)

  Rule: StringTable.SuspectRetry
    In a run, a suspect line of a batch answer is asked again alone and the other lines are kept; a suspect answer to a line asked alone counts as a failed attempt.

    Scenario: A line left in the source language is asked alone
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      And the model then answers 1 time with the lines "[1] Das ist ein Test.\n[2] hu Beta"
      When the book is translated
      Then the model was asked 2 times
      And batch 1 is stored as "[1] hu Das ist ein Test.\n[2] hu Beta"
      And the notes are "0001_0001: asking 1 string one by one (unchanged)"
      And batch 1 has the warning (null)
      And the run counts 0 retries

    Scenario: A line with the source echoed is asked alone
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      And the model then answers 1 time with the lines "[1] Das ist ein Test. -> Ez teszt.\n[2] hu Beta"
      When the book is translated
      Then the model was asked 2 times
      And batch 1 is stored as "[1] hu Das ist ein Test.\n[2] hu Beta"
      And the notes are "0001_0001: asking 1 string one by one (source echoed)"

    Scenario: One sentence for three sources is asked line by line
      Given a string table project with the texts "Eins zwei drei vier", "Fünf sechs sieben acht", "Neun zehn elf zwölf"
      And the model then answers 1 time with the lines "[1] Ich nem kérdeztelek téged.\n[2] Ich nem kérdeztelek téged.\n[3] Ich nem kérdeztelek téged."
      When the book is translated
      Then the model was asked 4 times
      And batch 1 is stored as "[1] hu Eins zwei drei vier\n[2] hu Fünf sechs sieben acht\n[3] hu Neun zehn elf zwölf"
      And the notes are "0001_0001: asking 3 strings one by one (repeated)"

    Scenario: A line that stays unchanged alone keeps its source text
      Given a string table project with the texts "Das ist ein Test."
      And the model then answers 3 times with the lines "[1] Das ist ein Test."
      When the book is translated
      Then the model was asked 3 times
      And batch 1 is stored as "[1] Das ist ein Test."
      And batch 1 has the warning "line 1: source text kept (unchanged)"
      And the notes are "0001_0001: retry 1 (unchanged)", "0001_0001: retry 2 (unchanged)"
      And the run counts 2 retries

    Scenario: A note names each reason once
      Given a string table project with the texts "Das ist ein Test.", "~1~ Beta"
      And the model then answers 1 time with the lines "[1] Das ist ein Test.\n[2] hu Beta"
      When the book is translated
      Then the model was asked 3 times
      And the notes are "0001_0001: asking 2 strings one by one (structural tokens differ; unchanged)"

  Rule: StringTable.StoredCheck
    The check of a stored translation lists every suspect line with its batch, line and reason, and marks an unchanged line that already kept its source text with a warning as translation failed. A line that kept a supporting text is listed as given up; so is a line that kept its source text when the project has a supporting source. A batch that is missing or unreadable is left out, and the check is refused when the batches changed since the run started.

    Scenario: A suspect line is listed with its batch and line
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] hu Beta"
      And the stored translation is checked
      Then the suspect lines are "0001_0001 line 1: unchanged"

    Scenario: A good translation has no suspect line
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And the stored translation is checked
      Then the suspect lines are (none)

    Scenario: A batch with a line missing is left out
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      And batch 1 is stored as "[1] Das ist ein Test."
      When the stored translation is checked
      Then the suspect lines are (none)

    Scenario: A deleted batch is left out
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] hu Beta"
      And batch 1 is deleted
      And the stored translation is checked
      Then the suspect lines are (none)

    Scenario: A line that kept its source text before is marked
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      Given batch 1 is stored as "[1] Das ist ein Test.\n[2] hu Beta"
      And batch 1 has the stored warning "line 1: source text kept (unchanged)"
      When the stored translation is checked
      Then the suspect lines are "0001_0001 line 1: unchanged, translation failed"

    Scenario: Changed batches refuse the check
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      Given a chunk holds at most 1 word
      When the stored translation is checked
      Then the check is refused with "The chunks of the source changed since the run started"

    Scenario: A kept source text is not listed without a supporting source
      Given a string table project with the texts "Alpha", "Bravo"
      And the model cannot translate "Bravo"
      When the book is translated
      And the stored translation is checked
      Then the suspect lines are (none)

    Scenario: A kept source text is given up once there is a supporting source
      Given a string table project with the texts "Alpha", "Bravo"
      And the model cannot translate "Bravo"
      When the book is translated
      Given the supporting source "en.xml" in "English" with the texts "Charlie", "Delta"
      When the stored translation is checked
      Then the suspect lines are "0001_0001 line 2: given up"
      When suspect line 2 of batch 1 is accepted
      And the stored translation is checked
      Then the suspect lines are "0001_0001 line 2: given up, accepted"

    Scenario: An unchanged line that was given up is listed once as given up
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      Given batch 1 is stored as "[1] Das ist ein Test.\n[2] hu Beta"
      And batch 1 has the stored warning "line 1: source text kept (unchanged)"
      And the supporting source "en.xml" in "English" with the texts "This is a test.", "Beta-en"
      When the stored translation is checked
      Then the suspect lines are "0001_0001 line 1: given up"

    Scenario: A kept supporting text stays listed after its source is removed
      Given a string table project with the texts "Alpha", "Bravo"
      And the user's native language is "English"
      And the supporting source "en.xml" in "English" with the texts "Charlie", "Delta"
      And the model cannot translate "Bravo"
      And the model cannot translate "Delta"
      When the book is translated
      And the supporting source "en.xml" is removed
      And the stored translation is checked
      Then the suspect lines are "0001_0001 line 2: given up"

  Rule: StringTable.Repair
    Fixing a stored translation asks only its open lines: a suspect line is asked again alone and goes to the supporting sources if it still fails; a given-up line goes to the supporting sources only. A given-up line stays open until it is accepted. The other lines and their warnings stay as they are. A batch that became missing or unreadable since the check is left out.

    Scenario: Only the suspect line is asked again
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      And the open lines are translated again
      Then the model was asked 2 times
      And batch 1 is stored as "[1] hu Das ist ein Test.\n[2] my Beta"
      And batch 1 has the warning (null)
      And the notes are "0001_0001: asking 1 string one by one (unchanged)"

    Scenario: The warning of another line stays
      Given a string table project with the texts "Das ist ein Test.", "~1~ Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] y"
      And the open lines are translated again
      Then batch 1 is stored as "[1] hu Das ist ein Test.\n[2] y"
      And batch 1 has the warning "line 2: structural tokens differ"

    Scenario: The warning of a fixed line goes
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test. ~s~ Ez teszt.\n[2] my Beta"
      And the open lines are translated again
      Then batch 1 is stored as "[1] hu Das ist ein Test.\n[2] my Beta"
      And batch 1 has the warning (null)

    Scenario: A line that still fails keeps its source text
      Given a string table project with the texts "Das ist ein Test.", "~1~ Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] y"
      Given the model then answers 3 times with the lines "[1] Das ist ein Test."
      When the open lines are translated again
      Then the model was asked 4 times
      And batch 1 is stored as "[1] Das ist ein Test.\n[2] y"
      And batch 1 has the warning "line 1: source text kept (unchanged); line 2: structural tokens differ"

    Scenario: A semicolon inside a warning does not split it
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      Given batch 1 is stored as "[1] Das ist ein Test.\n[2] Beta"
      And batch 1 has the stored warning "line 2: source text kept (unnumbered line 1 of 1: "a; b")"
      When the open lines are translated again
      Then batch 1 is stored as "[1] hu Das ist ein Test.\n[2] Beta"
      And batch 1 has the warning "line 2: source text kept (unnumbered line 1 of 1: "a; b")"

    Scenario: A line marked translation failed is not asked
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      Given batch 1 is stored as "[1] Das ist ein Test.\n[2] hu Beta"
      And batch 1 has the stored warning "line 1: source text kept (unchanged)"
      When the open lines are translated again
      Then the model was asked 1 time
      And batch 1 is stored as "[1] Das ist ein Test.\n[2] hu Beta"
      And batch 1 has the warning "line 1: source text kept (unchanged)"

    Scenario: Nothing suspect asks nothing
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And the open lines are translated again
      Then the model was asked 1 time

    Scenario: A trial is not fixed
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      And a repair of a trial is tried
      Then the repair is refused with "Only the full run can be fixed"
      And the model was asked 1 time

    Scenario: A book is not fixed line by line
      Given a book of 1 chunks
      When a repair is tried
      Then the repair is refused with "Only a string table can be fixed"

    Scenario: Without run.json the line is fixed
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      And run.json is deleted
      And the open lines are translated again
      Then batch 1 is stored as "[1] hu Das ist ein Test.\n[2] my Beta"
      And there is no run.json

    Scenario: A batch broken during the repair is left out
      Given a string table project with the texts "Das ist ein Test.", "Das ist auch ein Test."
      And a chunk holds at most 1 word
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test."
      And batch 2 is edited to "[1] Das ist auch ein Test."
      Given while the model answers, batch 2 is stored as "broken"
      When the open lines are translated again
      Then batch 1 is stored as "[1] hu Das ist ein Test."
      And batch 2 is stored as "broken"
      And the model was asked 3 times
      And the reported progress is "0/2", "1/2", "2/2", "0/2", "1/2", "1/1"

    Scenario: A given-up line is translated from a supporting source added later
      Given a string table project with the texts "Alpha", "Bravo"
      And the model cannot translate "Bravo"
      When the book is translated
      Given the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      When the open lines are translated again
      Then the model was asked for "Delta" 1 time
      And batch 1 is stored as "[1] hu Alpha\n[2] hu Delta"
      And batch 1 has the warning "line 2: translated via English "English Translation.xml" (unnumbered line 1 of 1: "no idea")"
      And the last note is "0001_0001: asking 1 string via English "English Translation.xml""
      And the repair counts 0 lines as not translated

    Scenario: A given-up line that fails again stays open until it is accepted
      Given a string table project with the texts "Alpha", "Bravo"
      And the user's other languages are "English C1"
      And the model cannot translate "Bravo"
      When the book is translated
      Given the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the model cannot translate "Delta"
      When the open lines are translated again
      Then batch 1 is stored as "[1] hu Alpha\n[2] Delta"
      And batch 1 has the warning "line 2: English text kept from "English Translation.xml" (unnumbered line 1 of 1: "no idea")"
      And the repair counts 1 line as not translated
      And the model was asked for "Delta" 3 times
      When the stored translation is checked
      Then the suspect lines are "0001_0001 line 2: given up"
      When the open lines are translated again
      Then the model was asked for "Delta" 6 times
      And batch 1 is stored as "[1] hu Alpha\n[2] Delta"
      When suspect line 2 of batch 1 is accepted
      And the open lines are translated again
      Then the model was asked for "Delta" 6 times

    Scenario: Without a supporting source left the source text comes back
      Given a string table project with the texts "Alpha", "Bravo"
      And the user's other languages are "English C1"
      And the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the model cannot translate "Bravo"
      And the model cannot translate "Delta"
      When the book is translated
      And the supporting source "English Translation.xml" is removed
      And the open lines are translated again
      Then the model was asked for "Delta" 3 times
      And batch 1 is stored as "[1] hu Alpha\n[2] Bravo"
      And batch 1 has the warning "line 2: source text kept (unnumbered line 1 of 1: "no idea")"

    Scenario: A suspect line that still fails goes to the supporting sources
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      Given the supporting source "English Translation.xml" in "English" with the texts "This is a test.", "Beta-en"
      And the model cannot translate "Das ist ein Test."
      When the open lines are translated again
      Then batch 1 is stored as "[1] hu This is a test.\n[2] my Beta"
      And batch 1 has the warning "line 1: translated via English "English Translation.xml" (unnumbered line 1 of 1: "no idea")"

    Scenario: An answer to a Chinese supporting source is checked as Chinese
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      Given the supporting source "zh.xml" in "Chinese" with the texts "这是一个很长的句子。", "贝塔"
      And the model cannot translate "Das ist ein Test."
      And the model leaves "这是一个很长的句子。" untranslated
      When the open lines are translated again
      Then batch 1 is stored as "[1] Das ist ein Test.\n[2] my Beta"
      And batch 1 has the warning "line 1: source text kept (unnumbered line 1 of 1: "no idea")"
      And the model was asked for "这是一个很长的句子。" 3 times

    Scenario: A batch deleted during the repair is left out
      Given a string table project with the texts "Das ist ein Test.", "Das ist auch ein Test."
      And a chunk holds at most 1 word
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test."
      And batch 2 is edited to "[1] Das ist auch ein Test."
      Given while the model answers, batch 2 is deleted
      When the open lines are translated again
      Then batch 1 is stored as "[1] hu Das ist ein Test."
      And batch 2 is not stored
      And the model was asked 3 times
      And the reported progress is "0/2", "1/2", "2/2", "0/2", "1/2", "1/1"

  Rule: StringTable.SuspectLines
    A translated line is suspect when it is its source unchanged although the source has four or more words and ends like a sentence (`.!?…。！？`); when it starts with a source of three or more words and goes on; or when it has three or more words and three or more lines of its batch have it. Any run of whitespace counts as one plain space.

    Scenario Outline: A suspect line is named with its reason
      When the translations <translations> of the string table texts <texts> are checked
      Then the suspect lines are <suspects>

      Examples:
        | texts                                    | translations                                       | suspects                |
        | "Steige in den Zug."                     | "Steige in den Zug."                               | "line 1: unchanged"     |
        | "~z~Du bist betrunken, Morgan."          | "~z~Du bist betrunken, Morgan."                    | "line 1: unchanged"     |
        | "Er sagte: „Komm sofort mit mir.“"       | "Er sagte: „Komm sofort mit mir.“"                 | "line 1: unchanged"     |
        | "Er rief: »Lauf jetzt sofort!«"          | "Er rief: »Lauf jetzt sofort!«"                    | "line 1: unchanged"     |
        | "~z~Lass uns jetzt gehen ...~sl:1.0~"    | "~z~Lass uns jetzt gehen ...~sl:1.0~"              | "line 1: unchanged"     |
        | " Ich bin gleich zurück. "               | "Ich bin gleich zurück."                           | "line 1: unchanged"     |
        | "Ein sammelbares Vogelei."               | "Ein sammelbares Vogelei. -> Gyűjthető tojás."     | "line 1: source echoed" |
        | "Komm mit mir."                          | "Komm mit mir. -> Gyere velem."                    | "line 1: source echoed" |
        | "~z~Ich gehe jetzt."                     | "~z~Ich gehe jetzt. ~z~Most megyek."               | "line 1: source echoed" |
        | "Ich habe es geschworen\u00A0..."        | "Ich habe es geschworen ..."                       | "line 1: unchanged"     |
        | "Ich gehe  jetzt los."                   | "Ich gehe jetzt los. -> Most indulok."             | "line 1: source echoed" |

    Scenario Outline: A Chinese line is judged by its characters
      When the translations <text> of the texts <text> in "Chinese" are checked
      Then the suspect lines are <suspects>

      Examples:
        | text                   | suspects            |
        | "这是一个很长的句子。" | "line 1: unchanged" |
        | "上善。"               | (none)              |
        | "道可道非常道"         | (none)              |

    Scenario Outline: A line that is not suspect
      When the translations <translations> of the string table texts <texts> are checked
      Then the suspect lines are (none)

      Examples:
        | texts                         | translations                      |
        | "Shady Belle, Bayou Nwa, LE"  | "Shady Belle, Bayou Nwa, LE"      |
        | "Das ist gut."                | "Das ist gut."                    |
        | "Nein, danke."                | "Nein, danke."                    |
        | "Hütte der hungernden Kinder" | "Die Hütte der hungernden Kinder" |
        | "Das ist ein Test."           | "Ein Test. Das ist ein Test."     |
        | "Nein, danke."                | "Nein, danke. -> Nem, köszönöm."  |

    Scenario: Three lines with one sentence are repeated
      When the translations "Ich nem kérdeztelek téged.", "Ich nem kérdeztelek téged.", "Ich nem kérdeztelek téged." of the string table texts "Eins.", "Zwei.", "Drei." are checked
      Then the suspect lines are "line 1: repeated", "line 2: repeated", "line 3: repeated"

    Scenario: Three words are enough to be repeated
      When the translations "Nem hiszem el.", "Nem hiszem el.", "Nem hiszem el." of the string table texts "Eins.", "Zwei.", "Drei." are checked
      Then the suspect lines are "line 1: repeated", "line 2: repeated", "line 3: repeated"

    Scenario: A no-break space does not part equal sentences
      When the translations "Ich nem kérdeztelek téged.", "Ich nem\u00A0kérdeztelek téged.", "Ich nem kérdeztelek téged." of the string table texts "Eins.", "Zwei.", "Drei." are checked
      Then the suspect lines are "line 1: repeated", "line 2: repeated", "line 3: repeated"

    Scenario Outline: A few or short equal translations are not repeated
      When the translations <translations> of the string table texts <texts> are checked
      Then the suspect lines are (none)

      Examples:
        | texts                    | translations                                         |
        | "Eins.", "Zwei."         | "Ich nem kérdeztelek téged.", "Ich nem kérdeztelek téged." |
        | "Eins.", "Zwei.", "Drei." | "Nem.", "Nem.", "Nem."                              |
        | "Eins.", "Zwei.", "Drei." | "Nem hiszem.", "Nem hiszem.", "Nem hiszem."         |

  Rule: StringTable.Accepted
    A suspect line the user accepted is listed as accepted and is not asked again while its stored translation is the one that was accepted; taking the acceptance back makes it open again.

    Scenario: An accepted line is listed as accepted
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      And suspect line 1 of batch 1 is accepted
      And the stored translation is checked
      Then the suspect lines are "0001_0001 line 1: unchanged, accepted"

    Scenario: An accepted line is not asked again
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      And suspect line 1 of batch 1 is accepted
      And the open lines are translated again
      Then the model was asked 1 time
      And batch 1 is stored as "[1] Das ist ein Test.\n[2] my Beta"

    Scenario: An edit of another line keeps the acceptance
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      And suspect line 1 of batch 1 is accepted
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] other Beta"
      And the stored translation is checked
      Then the suspect lines are "0001_0001 line 1: unchanged, accepted"

    Scenario: A changed translation is open again
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      And suspect line 1 of batch 1 is accepted
      And batch 1 is edited to "[1] Das ist ein Test. -> Ez teszt.\n[2] my Beta"
      And the stored translation is checked
      Then the suspect lines are "0001_0001 line 1: source echoed"

    Scenario: An acceptance can be taken back
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      And suspect line 1 of batch 1 is accepted
      And the acceptance of line 1 of batch 1 is taken back
      And the stored translation is checked
      Then the suspect lines are "0001_0001 line 1: unchanged"

    Scenario: An unreadable accepted lines file is not overwritten
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      Given the accepted lines file holds "x"
      When suspect line 1 of batch 1 is accepted
      Then the acceptance is refused with "accepted.json cannot be read"
      And the accepted lines file is still "x"

  Rule: StringTable.LineEdit
    A line edited by hand changes only that line and its warning, and a line that cannot be stored is refused.

    Scenario: A saved line changes only itself
      Given a string table project with the texts "Das ist ein Test.", "~1~ Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] y"
      And line 1 of batch 1 is saved as "Ez egy teszt."
      And the stored translation is checked
      Then batch 1 is stored as "[1] Ez egy teszt.\n[2] y"
      And batch 1 has the warning "line 2: structural tokens differ"
      And the suspect lines are (none)

    Scenario: A fixed line loses its warning
      Given a string table project with the texts "Das ist ein Test.", "~1~ Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] y"
      And line 2 of batch 1 is saved as "~1~ jó"
      Then batch 1 has the warning (null)

    Scenario: A changed control code is warned about
      Given a string table project with the texts "Das ist ein Test.", "~1~ Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] y"
      And line 1 of batch 1 is saved as "Ez ~s~ teszt."
      Then batch 1 has the warning "line 1: format tokens differ; line 2: structural tokens differ"

    Scenario Outline: A line that cannot be stored is refused
      Given a string table project with the texts "Das ist ein Test.", "~1~ Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] y"
      And line 1 of batch 1 is saved as <text>
      Then the line is refused with "Not saved"
      And batch 1 is stored as "[1] Das ist ein Test.\n[2] y"

      Examples:
        | text             |
        | ""               |
        | " "              |
        | "Ez egy\\nteszt." |
        | "Ez\u0001"       |

    Scenario: Changed batches refuse a saved line
      Given a string table project with the texts "Das ist ein Test.", "~1~ Beta"
      When the book is translated
      Given a chunk holds at most 1 word
      When line 1 of batch 1 is saved as "Ez egy teszt."
      Then the line is refused with "The chunks of the source changed since the run started"

    Scenario: A line of a batch with broken numbering is refused
      Given a string table project with the texts "Das ist ein Test.", "~1~ Beta"
      When the book is translated
      Given batch 1 is stored as "[1] x"
      When line 1 of batch 1 is saved as "Ez egy teszt."
      Then the line is refused with "Not saved: missing 2"
      And batch 1 is stored as "[1] x"

    Scenario: A line saved on the project page changes the stored batch
      Given a string table project with the texts "Das ist ein Test.", "~1~ Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] y"
      And line 1 of batch 1 is saved on the project page as "Ez egy teszt."
      Then batch 1 is stored as "[1] Ez egy teszt.\n[2] y"

  Rule: StringTable.SupportingUpload
    A string table project accepts a supporting source of its own format in any language, unless the content is the same as the primary's or another supporting source's; the file name does not count. A book project accepts none.

    Background:
      Given a string table project with the texts "~z~Guten Morgen."
      And the primary source is named "German Translation.xml"

    Scenario: A file of the same format is added
      When the supporting source "English Translation.xml" in "English" is added with the texts "~z~Good morning."
      Then the supporting sources are "English: English Translation.xml"
      And 1 supporting file is stored

    Scenario: A copy of the primary source is refused
      When a copy of the primary source is added as "Copy.xml" in "German"
      Then the supporting source is refused with "This file is already the primary source."
      And 0 supporting files are stored
      And the stored project has no supporting sources
      And the stored project has the hash of its primary source

    Scenario: The same content again is refused under another name
      Given the supporting source "English Translation.xml" in "English" with the texts "~z~Good morning."
      When the supporting source "Renamed.xml" in "English" is added with the texts "~z~Good morning."
      Then the supporting source is refused with "This file is already a supporting source."
      And 1 supporting file is stored

    Scenario: The same name with another content is kept too
      Given the supporting source "English Translation.xml" in "English" with the texts "~z~Good morning."
      When the supporting source "English Translation.xml" in "English" is added with the texts "~z~Morning."
      Then the supporting sources are "English: English Translation.xml", "English: English Translation.xml"
      And 2 supporting files are stored

    Scenario: A file in the language of the primary source is added
      When the supporting source "Other.xml" in "German" is added with the texts "~z~Morgen."
      Then the supporting sources are "German: Other.xml"

    Scenario: A language the app does not offer is refused
      When the supporting source "English Translation.xml" in "Klingon" is added with the texts "~z~Good morning."
      Then the supporting source is refused with "Klingon is not a language the app offers."
      And 0 supporting files are stored
      And the stored project has no supporting sources

    Scenario: The language is stored as the app writes it
      When the supporting source "English Translation.xml" in "english" is added with the texts "~z~Good morning."
      Then the supporting sources are "English: English Translation.xml"

    Scenario: A book project accepts no supporting source
      Given a book project
      When the supporting file "r.xml" holding "<StringTable/>" is added in "English"
      Then the supporting source is refused with "Only a string table can have supporting sources."
      And 0 supporting files are stored

    Scenario Outline: A file that is not accepted
      When the supporting file <file> holding <content> is added in "English"
      Then the supporting source is refused with <reason>
      And 0 supporting files are stored

      Examples:
        | file               | content          | reason                                           |
        | "r.xml"            | "<resources/>"   | "unknown string table format (root <resources>)" |
        | "a; line 2: b.xml" | "<StringTable/>" | "cannot hold"                                    |
        | "a.epub"           | "x"              | "only .xml"                                      |

    Scenario: A folder part of the file name is dropped
      When the supporting source "..\x\English.XML" in "English" is added with the texts "~z~Good morning."
      Then the supporting sources are "English: English.xml"

    Scenario: A project file from before supporting sources has none
      Given a project file without a list of supporting sources
      Then the stored project has no supporting sources

  Rule: StringTable.SupportingList
    Supporting sources keep the order the user gives them; a new one goes to the end, and a removed one's file is deleted.

    Background:
      Given a string table project with the texts "Alpha"

    Scenario: A new source goes to the end, and the order can be changed
      Given the supporting source "en.xml" in "English" with the texts "Charlie"
      And the supporting source "fr.xml" in "French" with the texts "Echo"
      Then the supporting sources are "English: en.xml", "French: fr.xml"
      When the supporting source "fr.xml" is moved up in the list
      Then the supporting sources are "French: fr.xml", "English: en.xml"
      When the supporting source "fr.xml" is moved up in the list
      Then the supporting sources are "French: fr.xml", "English: en.xml"
      When the supporting source "en.xml" is removed
      Then the supporting sources are "French: fr.xml"
      And 1 supporting file is stored

    Scenario: Saving a settings page opened before a source was added keeps it
      Given the settings page of the project is open
      And the supporting source "en.xml" in "English" with the texts "Charlie"
      When the open settings page is saved
      Then the supporting sources are "English: en.xml"

  Rule: StringTable.SupportingPairing
    A primary text gets, from each supporting source, the text of its first id in the primary file's order; nothing when that id is missing, when the text has no letter, or when its structural tokens differ from the primary text's.

    Scenario Outline: The supporting text of a primary text
      When the primary entries <primary> are paired with the supporting entries <supporting>
      Then the supporting text of the first primary text is <text>

      Examples:
        | primary                                              | supporting                                           | text                      |
        | "0x1=~z~Guten Morgen.", "0x2=~z~Guten Morgen."       | "0x1=~z~Good morning there.", "0x2=~z~Good morning." | "~z~Good morning there."  |
        | "0x2=~z~Guten Morgen.", "0x1=~z~Guten Morgen."       | "0x1=~z~Good morning there.", "0x2=~z~Good morning." | "~z~Good morning."        |
        | "0x1=Alpha"                                          | "0x9=Alpha-en"                                       | (null)                    |
        | "0x1=~z~~sl:0.0:1.7~Hallo"                           | "0x1=~z~~sl:0.0:1.4~Hello"                           | (null)                    |
        | "0x1=~z~Hallo ~s~Welt"                               | "0x1=~z~Hello world"                                 | "~z~Hello world"          |
        | "0x1=Hallo"                                          | "0x1=~1~"                                            | (null)                    |
        | "0x1=~sl:1.0:~Hallo"                                 | "0x1=~sl:1.0~Hello"                                  | (null)                    |

  Rule: StringTable.SupportingTranslation
    A string the primary source cannot give is translated from the supporting sources in their order; the first good translation is stored with a warning naming the source.

    Background:
      Given a string table project with the texts "Alpha", "Bravo"

    Scenario: Nothing fails, so no supporting source is asked
      Given the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] hu Bravo"
      And batch 1 has the warning (null)
      And the model was never asked for "Delta"

    Scenario: A given-up string is translated from the supporting source
      Given the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the model cannot translate "Bravo"
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] hu Delta"
      And batch 1 has the warning "line 2: translated via English "English Translation.xml" (unnumbered line 1 of 1: "no idea")"

    Scenario: The supporting sources are asked in their order
      Given the supporting source "French Translation.xml" in "French" with the texts "Echo", "Foxtrot"
      And the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the model cannot translate "Bravo"
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] hu Foxtrot"
      And batch 1 has the warning "line 2: translated via French "French Translation.xml" (unnumbered line 1 of 1: "no idea")"
      And the model was never asked for "Delta"

    Scenario: The next supporting source is asked when one fails
      Given the supporting source "French Translation.xml" in "French" with the texts "Echo", "Foxtrot"
      And the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the model cannot translate "Bravo"
      And the model cannot translate "Foxtrot"
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] hu Delta"
      And batch 1 has the warning "line 2: translated via English "English Translation.xml" (unnumbered line 1 of 1: "no idea")"

    Scenario: Without a supporting source the source text is kept
      Given the model cannot translate "Bravo"
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] Bravo"
      And batch 1 has the warning "line 2: source text kept (unnumbered line 1 of 1: "no idea")"

    Scenario: A model lost while asking a supporting text stops the run
      Given the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the model cannot translate "Bravo"
      And the model is lost when asked for "Delta"
      When the book is translated and the run fails
      Then the run failed with "HTTP 500"

    Scenario: A deleted supporting file fails the run that needs it
      Given the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the supporting file "English Translation.xml" is deleted
      And the model cannot translate "Bravo"
      When the book is translated and the run fails
      Then the run failed with "English Translation.xml"

    Scenario: A deleted supporting file is not read when nothing fails
      Given the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the supporting file "English Translation.xml" is deleted
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] hu Bravo"
      And batch 1 has the warning (null)

  Rule: StringTable.SupportingKept
    When no supporting source gives a translation, the supporting text in the language the user reads best is kept, on equal levels the first in the list; when the user reads none of them, the primary text is kept. Both get a warning.

    Background:
      Given a string table project with the texts "Alpha", "Bravo"
      And the model cannot translate "Bravo"
      And the user's native language is "Hungarian"

    Scenario: The text of a language the user reads is kept
      Given the user's other languages are "English C1", "French B1"
      And the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the model cannot translate "Delta"
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] Delta"
      And batch 1 has the warning "line 2: English text kept from "English Translation.xml" (unnumbered line 1 of 1: "no idea")"

    Scenario: A language the user does not read leaves the source text
      Given the user's other languages are "English C1", "French B1"
      And the supporting source "French Translation.xml" in "French" with the texts "Echo", "Foxtrot"
      And the model cannot translate "Foxtrot"
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] Bravo"
      And batch 1 has the warning "line 2: source text kept (unnumbered line 1 of 1: "no idea")"

    Scenario: The language the user reads best wins over the list order
      Given the user's other languages are "English C1", "French B1"
      And the supporting source "French Translation.xml" in "French" with the texts "Echo", "Foxtrot"
      And the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the model cannot translate "Foxtrot"
      And the model cannot translate "Delta"
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] Delta"
      And batch 1 has the warning "line 2: English text kept from "English Translation.xml" (unnumbered line 1 of 1: "no idea")"

    Scenario: On equal levels the first in the list is kept
      Given the user's other languages are "English C1"
      And the supporting source "A.xml" in "English" with the texts "Charlie", "Golf"
      And the supporting source "B.xml" in "English" with the texts "Echo", "Hotel"
      And the model cannot translate "Golf"
      And the model cannot translate "Hotel"
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] Golf"
      And batch 1 has the warning "line 2: English text kept from "A.xml" (unnumbered line 1 of 1: "no idea")"

    Scenario: An empty profile reads no supporting text
      Given the user's native language is (null)
      And the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the model cannot translate "Delta"
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] Bravo"
      And batch 1 has the warning "line 2: source text kept (unnumbered line 1 of 1: "no idea")"

    Scenario: The primary language does not compete with a supporting text
      Given the user's other languages are "German C2", "English B2"
      And the project is translated from "German"
      And the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the model cannot translate "Delta"
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] Delta"
      And batch 1 has the warning "line 2: English text kept from "English Translation.xml" (unnumbered line 1 of 1: "no idea")"

    Scenario: A kept text with other format tokens says so
      Given the user's other languages are "English C1"
      And the project has the entries "0x1=Alpha", "0x2=~z~Bravo ~s~now"
      And the supporting source "English Translation.xml" in "English" with the entries "0x1=Charlie", "0x2=~z~Delta now"
      And the model cannot translate "Delta"
      When the book is translated
      Then batch 1 is stored as "[1] hu Alpha\n[2] ~z~Delta now"
      And batch 1 has the warning "line 2: English text kept from "English Translation.xml" (unnumbered line 1 of 1: "no idea", format tokens differ)"

  Rule: StringTable.SupportingNoDrift
    Adding, removing or reordering a supporting source, or changing the user's languages, does not stop a started run.

    Background:
      Given a string table project with the texts "Alpha", "Bravo"
      And a chunk holds at most 1 word

    Scenario: A supporting source added to a started run
      When the book is translated and a yield is asked during request 1
      Given the supporting source "en.xml" in "English" with the texts "Charlie", "Delta"
      When the book is translated
      Then the model was asked 2 times
      And batch 2 is stored as "[1] hu Bravo"

    Scenario: A supporting source removed or moved after the run started
      Given the supporting source "en.xml" in "English" with the texts "Charlie", "Delta"
      And the supporting source "fr.xml" in "French" with the texts "Echo", "Foxtrot"
      When the book is translated and a yield is asked during request 1
      And the supporting source "fr.xml" is moved up in the list
      And the supporting source "en.xml" is removed
      And the book is translated
      Then the model was asked 2 times
      And batch 2 is stored as "[1] hu Bravo"

    Scenario: The user's languages changed after the run started
      When the book is translated and a yield is asked during request 1
      Given the user's native language is "Hungarian"
      When the book is translated
      Then the model was asked 2 times
      And batch 2 is stored as "[1] hu Bravo"

  Rule: StringTable.LostColon
    In a model answer, a token written without the colon before its closing `~` is read as the source's structural token with that colon, when the source has more of the token with the colon than the answer and never has it without the colon. As many are restored as are missing, left to right. A token dropped altogether, a colon lost inside a token and a non-structural token are not restored. The answer as it came is what gets saved when it is refused. An edit on the Review tab is never repaired.

    Scenario Outline: A lost colon is restored only when the source proves it
      When the tokens of <answer> are repaired against <source>
      Then the repaired answer is <repaired> with <count> repaired

      Examples:
        | source                         | answer                       | repaired                      | count |
        | "~sl:1.0:~Hallo"               | "~sl:1.0~Szia"               | "~sl:1.0:~Szia"               | 1     |
        | "~sl:~Hallo"                   | "~sl~Szia"                   | "~sl:~Szia"                   | 1     |
        | "~sl:1.0:~A ~sl:2.0:~B"        | "~sl:1.0~X ~sl:2.0:~Y"       | "~sl:1.0:~X ~sl:2.0:~Y"       | 1     |
        | "~sl:1.0:~A~sl:1.0:~B"         | "~sl:1.0~X~sl:1.0~Y"         | "~sl:1.0:~X~sl:1.0:~Y"        | 2     |
        | "~z~~sl:0.0:3.5~A~sl:1.0:~B"   | "~z~~sl:0.0:3.5~XY"          | "~z~~sl:0.0:3.5~XY"           | 0     |
        | "~sl:1.0~A~sl:1.0:~B"          | "~sl:1.0~X~sl:1.0~Y"         | "~sl:1.0~X~sl:1.0~Y"          | 0     |
        | "~sl:0.0:3.5~A"                | "~sl:0.03.5~X"               | "~sl:0.03.5~X"                | 0     |
        | "~sl:1.0~A"                    | "~sl:1.0~X"                  | "~sl:1.0~X"                   | 0     |
        | "~z~~sl:1.0:~Hallo"            | "~z~~sl:1.0~Szia"            | "~z~~sl:1.0:~Szia"            | 1     |
        | "~sl:1.0:~A~sl:1.0:~B"         | "~sl:1.0~X~sl:1.0:~Y"        | "~sl:1.0:~X~sl:1.0:~Y"        | 1     |
        | "~sl:1.0:~A"                   | "~sl:1.0~X~sl:1.0~Y"         | "~sl:1.0:~X~sl:1.0~Y"         | 1     |
        | "~sl:1.0:~A~sl:2.0:~B"         | "~sl:1.0~X~sl:2.0~Y"         | "~sl:1.0:~X~sl:2.0:~Y"        | 2     |
        | "~foo:~A"                      | "~foo~X"                     | "~foo~X"                      | 0     |

    Scenario: A repaired line keeps its batch place
      Given a string table project with the texts "~sl:1.0:~Alpha", "Beta"
      And the model then answers 1 time with the lines "[1] ~sl:1.0~x\n[2] y"
      When the book is translated
      Then the model was asked 1 time
      And batch 1 is stored as "[1] ~sl:1.0:~x\n[2] y"
      And batch 1 has the warning (null)
      And the notes are "0001_0001: restored 1 broken token"

    Scenario: Every repaired token is counted
      Given a string table project with the texts "~sl:1.0:~Alpha", "~sl:2.0:~Beta"
      And the model then answers 1 time with the lines "[1] ~sl:1.0~x\n[2] ~sl:2.0~y"
      When the book is translated
      Then batch 1 is stored as "[1] ~sl:1.0:~x\n[2] ~sl:2.0:~y"
      And the notes are "0001_0001: restored 2 broken tokens"

    Scenario: A string asked alone is repaired too
      Given a string table project with the texts "~sl:1.0:~Alpha"
      And the model then answers 1 time with the lines "[1] ~sl:1.0~x"
      When the book is translated
      Then batch 1 is stored as "[1] ~sl:1.0:~x"

    Scenario: A refused answer is handed over with its lost colon
      Given a string table project with the texts "~sl:1.0:~Alpha", "Beta"
      And the model then answers 3 times with the lines "[1] ~sl:1.0~x"
      When the book is translated
      Then the rejected answers are "0001_0001 attempt 1 of 3: missing 2", "0001_0001 attempt 2 of 3: missing 2", "0001_0001 attempt 3 of 3: missing 2"
      And rejected answer 1 was asked "[1] ~sl:1.0:~Alpha\n[2] Beta" and answered "[1] ~sl:1.0~x"

    Scenario: An edit is not repaired
      Given a string table project with the texts "~sl:1.0:~Alpha"
      When the book is translated
      And line 1 of batch 1 is saved as "~sl:1.0~x"
      Then batch 1 has the warning "line 1: structural tokens differ"

    Scenario: An answer via a supporting source is repaired
      Given a string table project with the texts "~sl:1.0:~Bravo"
      And the supporting source "English Translation.xml" in "English" with the texts "~sl:1.0:~Delta"
      And the model then answers 3 times with the lines "no idea"
      And the model then answers 1 time with the lines "[1] ~sl:1.0~x"
      When the book is translated
      Then batch 1 is stored as "[1] ~sl:1.0:~x"
      And batch 1 has the warning "line 1: translated via English "English Translation.xml" (unnumbered line 1 of 1: "no idea")"

  Rule: StringTable.TranslatedViaList
    The lines translated via a supporting source are listed with their batch, line, language and file, from the stored warnings, in batch and line order. A line that kept a supporting or its source text is not listed; an edited line, and every line of a chunk saved as a whole, leaves the list. A batch that is missing or unreadable, and an entry for a line outside its batch, are left out; the list is refused when the batches changed since the run started.

    Scenario: A line translated again via a supporting source is listed
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      Given the supporting source "English Translation.xml" in "English" with the texts "This is a test.", "Beta-en"
      And the model cannot translate "Das ist ein Test."
      When the open lines are translated again
      And the lines translated via a supporting source are listed
      Then the lines translated via a supporting source are "0001_0001 line 1: English, English Translation.xml"

    Scenario: A line translated via a supporting source in the run is listed
      Given a string table project with the texts "Alpha", "Bravo"
      And the supporting source "English Translation.xml" in "English" with the texts "Charlie", "Delta"
      And the model cannot translate "Bravo"
      When the book is translated
      And the lines translated via a supporting source are listed
      Then the lines translated via a supporting source are "0001_0001 line 2: English, English Translation.xml"

    Scenario: A translation without such a line lists nothing
      Given a string table project with the texts "Alpha", "Bravo"
      When the book is translated
      And the lines translated via a supporting source are listed
      Then the lines translated via a supporting source are (none)

    Scenario: A line that kept the supporting text is not listed
      Given a string table project with the texts "Alpha", "Bravo"
      When the book is translated
      Given batch 1 has the stored warning "line 2: English text kept from "English Translation.xml" (unchanged)"
      When the lines translated via a supporting source are listed
      Then the lines translated via a supporting source are (none)

    Scenario: A line that kept its source text is not listed
      Given a string table project with the texts "Alpha", "Bravo"
      When the book is translated
      Given batch 1 has the stored warning "line 2: source text kept (unchanged)"
      When the lines translated via a supporting source are listed
      Then the lines translated via a supporting source are (none)

    Scenario: A listed line saved by hand leaves the list
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      Given the supporting source "English Translation.xml" in "English" with the texts "This is a test.", "Beta-en"
      And the model cannot translate "Das ist ein Test."
      When the open lines are translated again
      And line 1 of batch 1 is saved as "Ez egy teszt."
      And the lines translated via a supporting source are listed
      Then the lines translated via a supporting source are (none)

    Scenario: A chunk saved as a whole leaves the list
      Given a string table project with the texts "Das ist ein Test.", "Beta"
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test.\n[2] my Beta"
      Given the supporting source "English Translation.xml" in "English" with the texts "This is a test.", "Beta-en"
      And the model cannot translate "Das ist ein Test."
      When the open lines are translated again
      And batch 1 is edited to "[1] Ez egy teszt.\n[2] my Beta"
      And the lines translated via a supporting source are listed
      Then the lines translated via a supporting source are (none)

    Scenario: A deleted batch is not listed
      Given a string table project with the texts "Alpha", "Bravo"
      When the book is translated
      Given batch 1 has the stored warning "line 2: translated via English "English Translation.xml" (unchanged)"
      When batch 1 is deleted
      And the lines translated via a supporting source are listed
      Then the lines translated via a supporting source are (none)

    Scenario: The list is in batch and line order
      Given a string table project with the texts "Alpha", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot"
      And a chunk holds at most 3 words
      When the book is translated
      Given batch 2 has the stored warning "line 3: translated via English "English Translation.xml" (unchanged); line 1: translated via English "English Translation.xml" (unchanged)"
      And batch 1 has the stored warning "line 2: translated via French "French Translation.xml" (unchanged)"
      When the lines translated via a supporting source are listed
      Then the lines translated via a supporting source are "0001_0001 line 2: French, French Translation.xml", "0001_0002 line 1: English, English Translation.xml", "0001_0002 line 3: English, English Translation.xml"

    Scenario: An entry for a line outside its batch is left out
      Given a string table project with the texts "Alpha", "Bravo"
      When the book is translated
      Given batch 1 has the stored warning "line 9: translated via English "English Translation.xml" (unchanged)"
      When the lines translated via a supporting source are listed
      Then the lines translated via a supporting source are (none)

    Scenario: Changed batches refuse the list
      Given a string table project with the texts "Alpha", "Bravo"
      When the book is translated
      Given a chunk holds at most 1 word
      When the lines translated via a supporting source are listed
      Then the check is refused with "The chunks of the source changed since the run started"
