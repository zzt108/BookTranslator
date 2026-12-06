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
    A failed request is tried three times, 10 seconds apart; the last error fails the job. A cancelled job is not retried.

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

  Rule: Translation.PreviousContext
    Each request carries the last two paragraphs of the previous chunk's translation as context, also when that chunk was translated earlier.

    Scenario: The next chunk gets the last two paragraphs
      Given a book of 2 chunks
      And the first model response is "A\n\nB\n\nC"
      When the book is translated
      Then the request for chunk 1 has no previous passage
      And the request for chunk 2 has the previous passage "B\n\nC"

    Scenario: A chunk read from disk provides the context
      Given a book of 2 chunks
      And chunk 1 was translated as "X\n\nY\n\nZ"
      When the book is translated
      Then the request for chunk 2 has the previous passage "Y\n\nZ"

    Scenario: A chunk translated again gets the previous chunk's end and a new warning
      Given a book of 2 chunks
      And a run was started with these settings
      And chunk 1 was translated as "X\n\nY\n\nZ"
      And chunk 2 was translated as "old"
      And the first model response is "A\n\nB"
      When chunk 2 is translated again
      Then the request for chunk 2 has the previous passage "Y\n\nZ"
      And the run warns "Paragraph count 2/1" for chunk 2
