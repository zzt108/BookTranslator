Feature: Chunking

  Rule: Chunking.WordCount
    In Chinese text every Chinese character is one word, a run of other characters with a letter or a digit is one word, and punctuation is none. In every other language words are separated by white space.

    Scenario Outline: Words are counted by the rules of the language
      Then the <language> text <text> has <words> words

      Examples:
        | language    | text                       | words |
        | "Chinese"   | "道可道，非常道。"         | 6     |
        | "German"    | "道可道，非常道。"         | 1     |
        | " chinese " | "道可道"                   | 3     |
        | "Chinese"   | "他读 Tao Te Ching 三遍。" | 7     |
        | "Chinese"   | "——……"                     | 0     |
        | "Chinese"   | "𠀀𠀁"                     | 2     |
        | "German"    | "Der Weg."                 | 2     |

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
    A paragraph longer than the limit is split after sentence ends, in Chinese also after `。！？…` without a space; a single sentence longer than the limit stays whole and its chunk is marked oversized.

    Scenario: A long paragraph is split after a sentence end
      Given one paragraph of 4 sentences of 300 words
      When the chapter is chunked with at most 800 words
      Then the chunks are [600], [600]
      And every chunk ends with a sentence end
      And the oversized chunks are (none)

    Scenario: A sentence longer than the limit stays whole
      Given paragraphs of "900" words
      When the chapter is chunked with at most 800 words
      Then the chunks are [900]
      And the oversized chunks are "1"

    Scenario Outline: A Chinese paragraph is split after a Chinese sentence end
      Given the "Chinese" paragraph <paragraph>
      When the chapter is chunked with at most 5 words
      Then the chunk texts are <chunks>
      And the oversized chunks are <oversized>

      Examples:
        | paragraph                          | chunks                               | oversized |
        | "上善若水。水善利万物。"           | "上善若水。", "水善利万物。"         | (none)    |
        | "曰：「道可道。」又曰：「名可名。」" | "曰：「道可道。」", "又曰：「名可名。」" | (none)    |
        | "天地玄黄宇宙洪荒"                 | "天地玄黄宇宙洪荒"                   | "1"       |

    Scenario: A Chinese book is chunked by its characters
      Given a book with the paragraph "上善若水。水善利万物。道可道。"
      And the project is translated from "Chinese"
      And a chunk holds at most 5 words
      When the book is translated
      Then the model was asked 3 times
