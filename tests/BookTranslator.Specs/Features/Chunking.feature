Feature: Chunking

  Rule: Chunking.ParagraphBoundaries
    A chapter is cut into chunks of at most the chosen number of words, on paragraph boundaries.

    Scenario Outline: Paragraphs are grouped up to the limit
      Given paragraphs of <paragraphs> words
      When the chapter is chunked with at most 800 words
      Then the chunks are <chunks>
      And the oversized chunks are (none)

      Examples:
        | paragraphs          | chunks            |
        | "300", "300", "300" | [300, 300], [300] |
        | "800"               | [800]             |
        | (none)              | (none)            |

  Rule: Chunking.LongParagraph
    A paragraph longer than the limit is split after sentence ends; a single sentence longer than the limit stays whole and its chunk is marked oversized.

    Scenario: A long paragraph is split after a sentence end
      Given one paragraph of 10 sentences of 100 words
      When the chapter is chunked with at most 800 words
      Then the chunks are [800], [200]
      And every chunk ends with a sentence end
      And the oversized chunks are (none)

    Scenario: A sentence longer than the limit stays whole
      Given paragraphs of "900" words
      When the chapter is chunked with at most 800 words
      Then the chunks are [900]
      And the oversized chunks are "1"
