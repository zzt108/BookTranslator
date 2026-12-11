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

  Rule: Chunking.TocLabels
    The table of contents labels that differ from their target paragraph (footnote marks ignored; a label cut with an ellipsis matches the paragraph it begins) form an extra chapter after the last one, one label per paragraph, chunked like any chapter. When every label matches, there is no extra chapter. The extra chapter is never written into the body.

    Scenario: Labels that match their paragraph need no extra chapter
      Given an EPUB source with the pages:
        | file       | body |
        | "c1.xhtml" | "<h1>Chapter  1</h1><p>x</p>" |
      And the EPUB nav list "<li><a href='c1.xhtml'>Chapter 1</a></li>"
      When the book is cut into chunks
      Then the label chunks are (none)

    Scenario: Differing labels form one more chapter
      Given an EPUB source with the pages:
        | file       | body |
        | "c1.xhtml" | "<h1>I.</h1><p>x</p>" |
      And the EPUB nav list "<li><a href='c1.xhtml'>Chapter One</a></li><li><a href='c1.xhtml'>Notes</a></li>"
      When the book is cut into chunks
      Then the label chunks are "Chapter One\n\nNotes"

    Scenario: Many labels are cut into chunks like a chapter
      Given an EPUB source with the pages:
        | file       | body |
        | "c1.xhtml" | "<p>I.</p>" |
      And the EPUB nav list "<li><a href='c1.xhtml'>Chapter One</a></li><li><a href='c1.xhtml'>Notes now</a></li>"
      And a chunk holds at most 2 words
      When the book is cut into chunks
      Then the label chunks are "Chapter One", "Notes now"

    Scenario: A cut label matches the paragraph it begins
      Given an EPUB source with the pages:
        | file       | body |
        | "c1.xhtml" | "<p>Word word word word</p>" |
      And the EPUB nav list "<li><a href='c1.xhtml'>Word word…</a></li>"
      When the book is cut into chunks
      Then the label chunks are (none)

    Scenario: A footnote mark in the paragraph does not count
      Given an EPUB source with the pages:
        | file       | body |
        | "c1.xhtml" | "<h1>Introduction<a epub:type='noteref' href='#n1'>1</a></h1><aside epub:type='footnote' id='n1'><p>N</p></aside>" |
      And the EPUB nav list "<li><a href='c1.xhtml'>Introduction</a></li>"
      When the book is cut into chunks
      Then the label chunks are (none)
