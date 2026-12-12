Feature: Translation

  Rule: Translation.ResponseCleanup
    Thinking blocks and surrounding space are removed from a response and it is split into paragraphs on blank lines; an empty response is an error. A response cut off at the length limit is an error too.

    Scenario Outline: A response becomes paragraphs
      When the model response <response> is cleaned
      Then the translated paragraphs are <paragraphs>

      Examples:
        | response                        | paragraphs |
        | "<think>hmm</think>\n\nSzia."   | "Szia."    |
        | "A\n\n\nB"                      | "A", "B"   |
        | "A\r\n\r\nB"                    | "A", "B"   |

    Scenario Outline: A response with nothing to keep is an error
      When the model response <response> is cleaned
      Then the response is rejected as empty

      Examples:
        | response     |
        | "   "        |
        | "<think>hmm" |

    Scenario: A response cut off at the length limit is an error
      Given the model server sends a response that ends with "length"
      When the chunk is requested from the model server
      Then the response is rejected as cut off

  Rule: Translation.ParagraphCountCheck
    A chunk whose translation has a different number of paragraphs than its source gets a warning; it is not translated again.

    Scenario Outline: Paragraph counts are compared
      When a source of 3 paragraphs gets a response of <count> paragraphs
      Then the chunk warning is <warning>

      Examples:
        | count | warning               |
        | 3     | (null)                |
        | 2     | "Paragraph count 2/3" |
        | 4     | "Paragraph count 4/3" |

  Rule: Translation.FootnoteMarks
    A translated chunk should hold the same footnote marks as its source, each as many times; the order may change. A missing, extra or doubled mark gives a warning.

    Scenario Outline: Footnote marks are compared
      When the footnote marks of <source> are compared with <translation>
      Then the chunk warning is <warning>

      Examples:
        | source                  | translation          | warning                          |
        | "a[^1] b[^2]"           | "x[^1] y[^2]"        | (null)                           |
        | "a[^1] b[^2]"           | "y[^2] x[^1]"        | (null)                           |
        | "a[^1] b[^2]"           | "x[^1] y"            | "Footnote marks: missing [^2]"   |
        | "a[^1]"                 | "x[^1] y[^1]"        | "Footnote marks: [^1] twice"     |
        | "a"                     | "x[^3]"              | "Footnote marks: extra [^3]"     |
        | "a[^1]\\n\\n[^1] Note." | "x[^1]\\n\\nNote."   | "Footnote marks: missing [^1]"   |
        | "a[^1]"                 | "x[^1] y[^1] z[^1]"  | "Footnote marks: [^1] 3 times"   |
        | "a[^1]"                 | "x[^3]"              | "Footnote marks: missing [^1], extra [^3]" |

    Scenario: Both warnings are shown and the chunk is not requested again
      Given a book with the paragraph "a[^1]"
      And the first model response is "x\n\ny"
      When the book is translated
      Then the run warns "Paragraph count 2/1; Footnote marks: missing [^1]" for chunk 1
      And the model was asked 1 time

  Rule: Translation.PromptStrategy
    For any target language a chat model gets a system and a user message; the system message carries the glossary and, for a Hungarian target only, also the Hungarian dialogue rules.

    Scenario Outline: The Hungarian dialogue rule depends on the target
      When the ChatTranslator prompt is built for the target language <language>
      Then the system message <verb> "en dash"

      Examples:
        | language    | verb             |
        | "Hungarian" | contains         |
        | "German"    | does not contain |

    Scenario: The chat prompt carries the glossary in the system message
      Given the glossary line "Hogwarts = Roxfort"
      When the ChatTranslator prompt is built for the target language "Hungarian"
      Then the message roles are "system", "user"
      And the system message contains "Hogwarts = Roxfort"

  Rule: Translation.Retry
    A failed request is tried up to three times in all; only a failure of the model server waits 10 seconds before the next try, a bad answer is asked again at once. The last error fails the request. A cancelled job is not retried.

    Scenario: Two failures and a success
      Given the model fails with "first"
      And the model fails with "second"
      And the model answers "Szia."
      When the chunk is requested with retries
      Then the result is "Szia." after 2 retries and 20 seconds of waiting

    Scenario: Three failures end with the last message
      Given the model fails with "first"
      And the model fails with "second"
      And the model fails with "third"
      When the chunk is requested with retries
      Then the request fails with "third" after 3 calls
      And 20 seconds were waited between the attempts

    Scenario: A cancellation is not retried
      Given the job is cancelled during the call
      When the chunk is requested with retries
      Then the request is cancelled after 1 call

    Scenario: A bad answer is asked again at once
      Given the model's answer is cut off
      And the model's answer is cut off
      And the model answers "Szia."
      When the chunk is requested with retries
      Then the result is "Szia." after 2 retries and 0 seconds of waiting

    Scenario: Only the server failure is followed by a wait
      Given the model fails with "first"
      And the model's answer is cut off
      And the model answers "Szia."
      When the chunk is requested with retries
      Then the result is "Szia." after 2 retries and 10 seconds of waiting

  Rule: Translation.OutputLimit
    A request allows the model at most one and a half times as many tokens as the text to translate has characters, a Chinese character counting as four, but at least 256; with thinking on it sends no limit.

    Scenario Outline: The limit follows the length of the text
      Then the output limit for a text of <characters> characters is <limit>

      Examples:
        | characters | limit |
        | 6          | 256   |
        | 171        | 256   |
        | 175        | 262   |
        | 2000       | 3000  |

    Scenario Outline: A Chinese character counts as four
      Then the output limit for a text of <latin> Latin and <chinese> Chinese characters is <limit>

      Examples:
        | latin | chinese | limit |
        | 0     | 42      | 256   |
        | 0     | 43      | 258   |
        | 0     | 100     | 600   |
        | 100   | 100     | 750   |

    Scenario: With thinking on there is no limit
      Given the profile has thinking on
      Then there is no output limit for a text of 2000 characters

    Scenario: The limit is sent to the model server
      Given the model server sends a response that ends with "stop"
      When the chunk is requested from the model server with a limit of 300
      Then the request to the model server allows at most 300 tokens

    Scenario: Without a limit none is sent
      Given the model server sends a response that ends with "stop"
      When the chunk is requested from the model server
      Then the request body does not hold "max_tokens"

    # Chunk 2 is 499 characters long; the previous passage in the same request does not count.
    Scenario: A book request is limited by its chunk, not by the context sent with it
      Given a book with chunks of "10", "100" words
      And chunk 1 was translated as "Previous passage."
      When the book is translated
      Then request 1 allows at most 748 tokens

    Scenario: The title request is sent with a limit
      Given a book of 1 chunks
      And the project has no translated title
      And the model translates the title as "A hobbit"
      When the book is translated
      Then request 1 allows at most 256 tokens

    # The batch is sent as 307 characters of numbered lines, then its first string alone as 153.
    Scenario: A string table request is limited by its numbered lines
      Given a string table project with texts of "50", "50" words
      And the next 1 response is cut off
      When the book is translated
      Then request 1 allows at most 460 tokens
      And request 2 allows at most 256 tokens

  Rule: Translation.PreviousContext
    Each request carries the last two paragraphs of the previous chunk's translation as context, also when that chunk was translated earlier. After a bad answer, and after a chunk that kept its source text, the request carries none.

    Scenario: The next chunk gets the last two paragraphs
      Given a book of 2 chunks
      And the first model response is "A\n\nB\n\nC"
      When the book is translated
      Then the request for chunk 1 has no previous passage
      And the request for chunk 2 has the previous passage "B\n\nC"

    Scenario: A cut-off answer is asked again without the previous passage
      Given a book of 2 chunks
      And chunk 1 was translated as "X\n\nY"
      And the model's answer is cut off
      When the book is translated
      Then request 1 holds "PREVIOUS PASSAGE"
      And request 2 does not hold "PREVIOUS PASSAGE"

    Scenario: A server failure keeps the previous passage
      Given a book of 2 chunks
      And chunk 1 was translated as "X\n\nY"
      And the model fails with "down"
      When the book is translated
      Then request 2 holds "PREVIOUS PASSAGE"

    Scenario: An empty answer is asked again without the previous passage
      Given a book of 2 chunks
      And chunk 1 was translated as "X\n\nY"
      And the model answers ""
      When the book is translated
      Then request 1 holds "PREVIOUS PASSAGE"
      And request 2 does not hold "PREVIOUS PASSAGE"

    Scenario: A server failure after a bad answer does not bring the previous passage back
      Given a book of 2 chunks
      And chunk 1 was translated as "X\n\nY"
      And the model's answer is cut off
      And the model fails with "down"
      When the book is translated
      Then request 2 does not hold "PREVIOUS PASSAGE"
      And request 3 does not hold "PREVIOUS PASSAGE"

    Scenario: A chunk read from disk provides the context
      Given a book of 2 chunks
      And chunk 1 was translated as "X\n\nY\n\nZ"
      When the book is translated
      Then the request for chunk 2 has the previous passage "Y\n\nZ"

    Scenario: A chunk that kept its source text gives no context
      Given a book of 2 chunks
      And the model's answer is cut off
      And the model's answer is cut off
      And the model's answer is cut off
      When the book is translated
      Then the request for chunk 2 has no previous passage

    Scenario: A chunk stored as its source text gives no context
      Given a book of 2 chunks
      And chunk 1 was translated as "Source 1."
      When the book is translated
      Then the request for chunk 2 has no previous passage

    Scenario: Translating again after a chunk stored as its source text sends no context
      Given a book of 2 chunks
      And a run was started with these settings
      And chunk 1 was translated as "Source 1."
      And chunk 2 was translated as "old"
      When chunk 2 is translated again
      Then the request for chunk 2 has no previous passage

    Scenario: A chunk translated again gets the previous chunk's end and a new warning
      Given a book of 2 chunks
      And a run was started with these settings
      And chunk 1 was translated as "X\n\nY\n\nZ"
      And chunk 2 was translated as "old"
      And the first model response is "A\n\nB"
      When chunk 2 is translated again
      Then the request for chunk 2 has the previous passage "Y\n\nZ"
      And the run warns "Paragraph count 2/1" for chunk 2

  Rule: Translation.TitleLanguage
    A translated title belongs to the project's language pair: changing the source or target language, by hand or by restoring a run's settings, clears it.

    Scenario Outline: Changing the languages decides what happens to the translated title
      Given the project has the translated title "A hobbit"
      When the languages are set to <from> and <to>
      Then the translated title is <title>

      Examples:
        | from        | to          | title      |
        | "English"   | "German"    | (null)     |
        | "German"    | "Hungarian" | (null)     |
        | " english " | "Hungarian" | "A hobbit" |

    Scenario: Restoring the settings of a run in another language clears the translated title
      Given the project translates from "English" to "German"
      And a run was started with these settings
      And the project translates from "English" to "Hungarian"
      And the project has the translated title "A hobbit"
      When the previous settings are restored
      Then the translated title is (null)

  Rule: Translation.Title
    A run that translates at least one chunk, a trial or the full run, first translates the book's title when the project has none yet; an answer that is not a single line, or is much longer than the original, is dropped. A book whose title is still a placeholder (see `Reading.SourceTitle`) gets no title request; the run's title note says to type the title by hand. Re-translations and runs that translate nothing leave the title alone. Retries of the title request are counted with the chunks' retries.

    Scenario: A full run proposes the title and uses it for the output
      Given a book of 2 chunks
      And the project has no translated title
      And the model translates the title as "A hobbit"
      When the book is translated
      Then the saved translated title is "A hobbit"
      And the output EPUB is named "hu - A hobbit (Book)"
      And the model was asked 3 times

    Scenario: A title the project already has is kept and not asked for
      Given a book of 2 chunks
      And the project has the translated title "A babó"
      When the book is translated
      Then the model was asked 2 times
      And the output EPUB is named "hu - A babó (Book)"

    Scenario: A run that translates nothing does not ask for a title
      Given a book of 2 chunks
      And the project has no translated title
      And the chunks "1", "2" are already translated
      When the book is translated
      Then the model was asked 0 times
      And the saved translated title is (null)

    Scenario: A first chunk that kept its source text does not ask for the title again
      Given a book of 2 chunks
      And the project has no translated title
      And the title request fails with "no title"
      And the model's answer is cut off 3 times
      When the book is translated
      Then the model was asked 7 times
      And the run summary is "2/2 chunks, 1 not translated"

    Scenario: A trial proposes the title and writes no output
      Given a book of 3 chunks
      And the project has no translated title
      And the model translates the title as "A hobbit"
      When a trial of 3 chunks is run
      Then the saved translated title is "A hobbit"
      And the trial folder holds 3 chunks and no output is written

    Scenario: An answer of more than one line is dropped and the run goes on
      Given a book of 2 chunks
      And the project has no translated title
      And the model translates the title as "A hobbit\n\nThis is the Hungarian title."
      When the book is translated
      Then the saved translated title is (null)
      And the title note contains "not a single line"
      And the model was asked 3 times
      And the run summary is "2/2 chunks"

    Scenario Outline: An answer is dropped when it is longer than three times the original, at least 30 characters
      Given a source EPUB titled <title> by the authors (none)
      And the project has no translated title
      And the model translates the title as <answer>
      When the book is translated
      Then the saved translated title is <saved>

      Examples:
        | title                  | answer                                                          | saved                                                          |
        | "Dune"                 | "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"                                | "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"                               |
        | "Dune"                 | "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"                               | (null)                                                         |
        | "Dune"                 | "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"                      | (null)                                                         |
        | "TTTTTTTTTTTTTTTTTTTT" | "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"  | "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" |
        | "TTTTTTTTTTTTTTTTTTTT" | "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" | (null)                                                         |

    Scenario: A placeholder metadata title is replaced by the file name in the title request
      Given the source file is named "Grof.pdf"
      And a source PDF titled "Untitled" by the author (null)
      And the project has no translated title
      When the book is translated
      Then the title request asks for "Grof" in "Hungarian"

    Scenario: A book without a usable title gets no title request
      Given the source file is named "Untitled.pdf"
      And a source PDF titled "Untitled" by the author (null)
      And the project has no translated title
      When the book is translated
      Then the model was asked 1 time
      And the saved translated title is (null)
      And the title note contains "no usable title"
      And the title note contains "Untitled"

    Scenario Outline: Quotes around the answer are removed
      Given a book of 1 chunks
      And the project has no translated title
      And the model translates the title as <answer>
      When the book is translated
      Then the saved translated title is "A hobbit"

      Examples:
        | answer         |
        | ""A hobbit""   |
        | "„A hobbit”"   |
        | "«A hobbit»"   |
        | "“A hobbit”"   |
        | "»A hobbit«"   |

    Scenario: A failed title request does not fail the run
      Given a book of 2 chunks
      And the project has no translated title
      And the title request fails with "no title today"
      When the book is translated
      Then the saved translated title is (null)
      And the title note contains "no title today"
      And the run summary is "2/2 chunks"
      And the output is written

    Scenario: A retry of the title request is counted in the run
      Given a book of 1 chunks
      And the project has no translated title
      And the title request fails once with "connection lost"
      And the model translates the title as "A hobbit"
      When the book is translated
      Then the saved translated title is "A hobbit"
      And the run counts 1 retry

    Scenario: The title is asked before the first chunk that is actually translated
      Given a book of 2 chunks
      And the project has no translated title
      And the chunks "1" are already translated
      And the model translates the title as "A hobbit"
      When the book is translated
      Then the saved translated title is "A hobbit"
      And the model was asked 2 times

    Scenario: A title of only whitespace counts as no title
      Given a book of 2 chunks
      And the project has the translated title "   "
      And the model translates the title as "A hobbit"
      When the book is translated
      Then the saved translated title is "A hobbit"
      And the model was asked 3 times

    Scenario: The title request carries the book's title and the target language
      Given a source EPUB titled "The Hobbit" by the authors (none)
      And the project translates from "English" to "German"
      And the project has no translated title
      When the book is translated
      Then the title request asks for "The Hobbit" in "German"

    Scenario: Translating a chunk again does not ask for a title
      Given a book of 2 chunks
      And the project has no translated title
      And a run was started with these settings
      And chunk 1 was translated as "Egy."
      When chunk 1 is translated again
      Then the model was asked 1 time
      And the saved translated title is (null)

    Scenario: A title the project file already holds is used and not asked for again
      Given a book of 2 chunks
      And the project has no translated title
      And the project file already holds the translated title "A hobbit"
      When the book is translated
      Then the model was asked 2 times
      And the output EPUB is named "hu - A hobbit (Book)"
