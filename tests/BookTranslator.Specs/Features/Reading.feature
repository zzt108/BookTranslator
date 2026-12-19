Feature: Reading

  Rule: Reading.EpubParagraphs
    Block elements of an EPUB page become paragraphs; head, style and script are dropped, line breaks become spaces and entities are decoded.

    Scenario Outline: XHTML is split into paragraphs
      When the XHTML <html> is split into paragraphs
      Then the paragraphs are <paragraphs>

      Examples:
        | html                         | paragraphs    |
        | "<p>a</p><p>b</p>"           | "a", "b"      |
        | "<p>x<br/>y</p>"             | "x y"         |
        | "<p>Tom &amp; Jerry</p>"     | "Tom & Jerry" |
        | "<style>p{}</style><p>a</p>" | "a"           |
        | "<p> </p>"                   | (none)        |
        | "<p>a&nbsp;b</p>"            | "a b"         |
        | "<p><b>a</b> <i>b</i></p>"   | "a b"         |
        | "<div>a<p>b</p>c</div>"      | "ab", "c"     |
        | "<p/><p>a</p>"               | "a"           |
        | "<p>x<sup><a href='#n'>1</a></sup></p>" | "x1" |
        | "<table><tr><td>a</td><td>b</td></tr></table>" | "ab" |

    Scenario: A page that is not well-formed XML is split all the same
      When the non-XML page "<p>a<br></p><p>b</p>" is split into paragraphs
      Then the paragraphs are "a", "b"

  Rule: Reading.SpineOrder
    Chapters follow the reading order of the EPUB spine; a spine entry without a manifest item is skipped; a href may be URL-encoded and carry a fragment.

    Scenario: Chapters follow the spine, not the manifest
      Given an EPUB with the manifest items:
        | id   | href       | file       | text  |
        | "c1" | "c1.xhtml" | "c1.xhtml" | "one" |
        | "c2" | "c2.xhtml" | "c2.xhtml" | "two" |
      And the EPUB spine is "c2", "c1"
      When the EPUB is read
      Then the chapters are "two", "one"

    Scenario: A spine entry without a manifest item is skipped
      Given an EPUB with the manifest items:
        | id   | href       | file       | text  |
        | "c1" | "c1.xhtml" | "c1.xhtml" | "one" |
      And the EPUB spine is "missing", "c1"
      When the EPUB is read
      Then the chapters are "one"

    Scenario: An encoded href with a fragment finds its file
      Given an EPUB with the manifest items:
        | id   | href                   | file              | text  |
        | "c1" | "text/ch%201.xhtml#p3" | "text/ch 1.xhtml" | "one" |
      And the EPUB spine is "c1"
      When the EPUB is read
      Then the chapters are "one"

  Rule: Reading.PdfParagraphs
    PDF text is rebuilt into paragraphs: bare page numbers and the OceanofPDF.com watermark are dropped, hyphenated words are joined, and a clearly short line that ends a sentence ends the paragraph. In Chinese text the Chinese sentence ends count, any line may start a paragraph, and lines are joined without a space. Where the lines of a page share a steady left edge, a clearly indented line starts a paragraph when the line before it ends a sentence and the line after it is back at the edge. On a page with a ragged left edge only the other rules apply.

    Scenario: A bare page number is dropped
      Given a PDF page with the lines:
        | line         |
        | "42"         |
        | "Some text." |
      When the page is split into paragraphs
      Then the paragraphs are "Some text."

    Scenario: A hyphenated word is joined
      Given a PDF page with the lines:
        | line     |
        | "trans-" |
        | "lation" |
      When the page is split into paragraphs
      Then the paragraphs are "translation"

    Scenario: A short line that ends a sentence ends the paragraph
      Given a PDF page with the lines:
        | line                                                |
        | "This line is long and fills the whole page width"  |
        | "Short end."                                        |
        | "The next paragraph fills the page width once more" |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width Short end.", "The next paragraph fills the page width once more"

    Scenario: A full-width line that ends a sentence continues the paragraph
      Given a PDF page with the lines:
        | line                                                |
        | "This line is long and fills the whole page width." |
        | "The next sentence also fills the page width fully" |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width. The next sentence also fills the page width fully"

    Scenario: Plain text on two geometry pages reads as paragraphs
      Given a source PDF with the lines:
        | page | line                |
        | 1    | "First page text."  |
        | 2    | "Second page text." |
      When the source book is read
      Then the chapters are "First page text.\nSecond page text."

    Scenario Outline: The watermark is removed from a line
      Given a PDF page with the lines:
        | line        |
        | <watermark> |
      When the page is split into paragraphs
      Then the paragraphs are "Some text"

      Examples:
        | watermark                  |
        | "Some text OceanofPDF.com" |
        | "Some text oceanofpdf.com" |

    Scenario: A watermark line does not break a sentence
      Given a PDF page with the lines:
        | line                          |
        | "First half of the sentence"  |
        | "OceanofPDF.com"              |
        | "second half of the sentence." |
      When the page is split into paragraphs
      Then the paragraphs are "First half of the sentence second half of the sentence."

    Scenario: A soft hyphen joins a word
      # the first line ends in U+00AD (soft hyphen)
      Given a PDF page with the lines:
        | line    |
        | "blei­" |
        | "ben"   |
      When the page is split into paragraphs
      Then the paragraphs are "bleiben"

    Scenario: A short Chinese line that ends a sentence ends the paragraph
      Given the project translates from "Chinese" to "Hungarian"
      And a PDF page with the lines:
        | line                   |
        | "这是一本关于心灵和意识的很长的书里的第一行" |
        | "它在这里结束。"               |
        | "然后下一个段落开始了并且又是很长的一行文字" |
      When the page is split into paragraphs
      Then the paragraphs are "这是一本关于心灵和意识的很长的书里的第一行它在这里结束。", "然后下一个段落开始了并且又是很长的一行文字"

    Scenario Outline: A quote mark or a dash starts a paragraph
      Given a PDF page with the lines:
        | line                                               |
        | "This line is long and fills the whole page width" |
        | "Short end."                                       |
        | <next>                                             |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width Short end.", <read>

      Examples:
        | next                                                 | read |
        | "“The next paragraph fills the page width once more" | "“The next paragraph fills the page width once more" |
        | "‘The next paragraph fills the page width once more" | "‘The next paragraph fills the page width once more" |
        | "'The next paragraph fills the page width once more" | "'The next paragraph fills the page width once more" |
        | ""The next paragraph fills the page width once more" | "\u0022The next paragraph fills the page width once more" |
        | "- the next paragraph fills the page width once more" | "- the next paragraph fills the page width once more" |
        | "– the next paragraph fills the page width once more" | "– the next paragraph fills the page width once more" |
        | "— the next paragraph fills the page width once more" | "— the next paragraph fills the page width once more" |

    Scenario: An indented line after a sentence end starts a paragraph on a steady page
      Given a source PDF with the lines:
        | page | line                                                 | x   |
        | 1    | "The old house stood at the end of the quiet lane."  | 60  |
        | 1    | "Nobody had lived there for twenty years or more."   | 60  |
        | 1    | "Then the winter came and the shutters were closed," | 71  |
        | 1    | "and the snow piled up against the heavy old door,"  | 60  |
        | 1    | "until the spring brought a new family to the house," | 60  |
        | 1    | "who painted the walls and planted a little garden." | 60  |
      When the source book is read
      Then the paragraphs are "The old house stood at the end of the quiet lane. Nobody had lived there for twenty years or more.", "Then the winter came and the shutters were closed, and the snow piled up against the heavy old door, until the spring brought a new family to the house, who painted the walls and planted a little garden."

    Scenario: An indented line after a line without a sentence end continues the paragraph
      Given a source PDF with the lines:
        | page | line                                                 | x   |
        | 1    | "The old house stood at the end of the quiet lane."  | 60  |
        | 1    | "Nobody had lived there for twenty years or more,"   | 60  |
        | 1    | "then the winter came and the shutters were closed," | 71  |
        | 1    | "and the snow piled up against the heavy old door,"  | 60  |
        | 1    | "until the spring brought a new family to the house," | 60  |
        | 1    | "who painted the walls and planted a little garden." | 60  |
      When the source book is read
      Then the paragraphs are "The old house stood at the end of the quiet lane. Nobody had lived there for twenty years or more, then the winter came and the shutters were closed, and the snow piled up against the heavy old door, until the spring brought a new family to the house, who painted the walls and planted a little garden."

    Scenario: A block quote is not one paragraph per line
      Given a source PDF with the lines:
        | page | line                                                 | x   |
        | 1    | "The old house stood at the end of the quiet lane."  | 60  |
        | 1    | "Nobody had lived there for twenty years or more."   | 60  |
        | 1    | "“It is a place where the wind never rests and"      | 71  |
        | 1    | "the shutters speak all night long, he said.”"       | 71  |
        | 1    | "The agent said that and then he left the keys,"     | 60  |
        | 1    | "and the new owners never asked him any more,"       | 60  |
        | 1    | "because they liked the quiet of the old place,"     | 60  |
        | 1    | "and the garden grew wild around the old door,"      | 60  |
        | 1    | "until the summer came and the roses bloomed again." | 60  |
        | 1    | "Nobody in the village spoke of the house again."    | 60  |
      When the source book is read
      Then the paragraphs are "The old house stood at the end of the quiet lane. Nobody had lived there for twenty years or more. “It is a place where the wind never rests and the shutters speak all night long, he said.” The agent said that and then he left the keys, and the new owners never asked him any more, because they liked the quiet of the old place, and the garden grew wild around the old door, until the summer came and the roses bloomed again. Nobody in the village spoke of the house again."

    Scenario: A ragged left edge ignores the indent
      Given a source PDF with the lines:
        | page | line                                                 | x   |
        | 1    | "The old house stood at the end of the quiet lane."  | 58  |
        | 1    | "Nobody had lived there for twenty years or more."   | 71  |
        | 1    | "The old house was sold in the spring of that year." | 58  |
        | 1    | "Nobody in the village spoke of the house again."    | 77  |
        | 1    | "The roses bloomed again in the following summer."   | 64  |
      When the source book is read
      Then the paragraphs are "The old house stood at the end of the quiet lane. Nobody had lived there for twenty years or more. The old house was sold in the spring of that year. Nobody in the village spoke of the house again. The roses bloomed again in the following summer."

    Scenario: The lines beside a drop cap are no paragraph starts
      Given a source PDF with the lines:
        | page | line                                                | size | gap   | x   |
        | 1    | "M"                                                 | 31   | 0     | 60  |
        | 1    | "it diesem Buch beginnt die lange Reise heute."     | 12   | -21.4 | 95  |
        | 1    | "Des Lesers in ein fernes Land und noch weiter,"    | 12   | 0     | 95  |
        | 1    | "dort wartet eine grosse Stadt am Meer, voller"      | 12   | 0     | 60  |
        | 1    | "alter Haeuser und enger Gassen, in denen man"       | 12   | 0     | 60  |
        | 1    | "sich verlaufen kann, wenn man nicht aufpasst,"     | 12   | 0     | 60  |
        | 1    | "und wo am Abend die Lichter angehen, eines"        | 12   | 0     | 60  |
        | 1    | "nach dem anderen, bis der Hafen glaenzt wie"        | 12   | 0     | 60  |
        | 1    | "ein Teppich aus Gold, auf dem die Schiffe"         | 12   | 0     | 60  |
        | 1    | "langsam hinaus fahren in die weite dunkle See,"    | 12   | 0     | 60  |
        | 1    | "bis nur noch das Licht des Turmes bleibt."         | 12   | 0     | 60  |
      When the source book is read
      Then the paragraphs are "Mit diesem Buch beginnt die lange Reise heute. Des Lesers in ein fernes Land und noch weiter, dort wartet eine grosse Stadt am Meer, voller alter Haeuser und enger Gassen, in denen man sich verlaufen kann, wenn man nicht aufpasst, und wo am Abend die Lichter angehen, eines nach dem anderen, bis der Hafen glaenzt wie ein Teppich aus Gold, auf dem die Schiffe langsam hinaus fahren in die weite dunkle See, bis nur noch das Licht des Turmes bleibt."

  Rule: Reading.PdfRunningHeaders
    The zones above and below a page's body are set apart by a clear gap. A zone line whose text, digits ignored, stands in the same zone and in about the same size (within the book's own size wobble) on a page up to two pages before or after it is a running header or footer and is dropped from both pages; a chapter title above a smaller running header of the same words stays. A zone line of digits only is a page number and is dropped; a number outside the zones is the job of Reading.PdfPageNumbers. Position decides, not the line's place in the extracted text. Where the page has no such gap, its first and last line count as the zones.

    Scenario: A header on two pages is dropped from both
      Given a PDF page with the lines:
        | page | line |
        | 1    | "THE TWO PARADIGMS"                                  |
        | 1    | "This line is long and fills the whole page width"   |
        | 1    | "This line is long and fills the whole page width."  |
        | 2    | "THE TWO PARADIGMS"                                  |
        | 2    | "The second page ends with another line as long."    |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width This line is long and fills the whole page width.", "The second page ends with another line as long."

    Scenario: A header that differs only in its page number is dropped
      Given a PDF page with the lines:
        | page | line |
        | 1    | "Introduction 137"                                   |
        | 1    | "there were"                                         |
        | 2    | "Introduction 138"                                   |
        | 2    | "times that I felt."                                 |
      When the page is split into paragraphs
      Then the paragraphs are "there were times that I felt."

    Scenario: Chapter openers far apart are kept
      Given a PDF page with the lines:
        | page | line |
        | 1    | "Chapter 1"                                          |
        | 1    | "First text."                                        |
        | 2    | "Second page."                                       |
        | 3    | "Third page."                                        |
        | 4    | "Fourth page."                                       |
        | 5    | "Chapter 2"                                          |
        | 5    | "Fifth text."                                        |
      When the page is split into paragraphs
      Then the paragraphs are "Chapter 1 First text.", "Second page.", "Third page.", "Fourth page.", "Chapter 2 Fifth text."

    Scenario: A header on every other page is dropped
      Given a PDF page with the lines:
        | page | line |
        | 1    | "THE TWO PARADIGMS"                                  |
        | 1    | "First text."                                        |
        | 2    | "Second page."                                       |
        | 3    | "THE TWO PARADIGMS"                                  |
        | 3    | "Third text."                                        |
      When the page is split into paragraphs
      Then the paragraphs are "First text.", "Second page.", "Third text."

    Scenario: A footer on two pages is dropped from both
      Given a PDF page with the lines:
        | page | line |
        | 1    | "there were"                                         |
        | 1    | "THE TWO PARADIGMS 12"                               |
        | 2    | "times that I felt."                                 |
        | 2    | "THE TWO PARADIGMS 13"                               |
      When the page is split into paragraphs
      Then the paragraphs are "there were times that I felt."

    Scenario: A page of only a running header is emptied once
      Given a PDF page with the lines:
        | page | line |
        | 1    | "THE TWO PARADIGMS"                                  |
        | 2    | "THE TWO PARADIGMS"                                  |
        | 3    | "Text."                                              |
      When the page is split into paragraphs
      Then the paragraphs are "Text."

    Scenario: A small header above a gap on two pages is dropped from both
      Given a source PDF with the lines:
        | page | line                         | size | gap |
        | 1    | "CRISIS AND TRANSFORMATION"  | 10   | 0   |
        | 1    | "The first page holds text"  | 12   | 20  |
        | 1    | "that ends here."            | 12   | 0   |
        | 2    | "CRISIS AND TRANSFORMATION"  | 10   | 0   |
        | 2    | "The second page holds text" | 12   | 20  |
        | 2    | "that ends there."           | 12   | 0   |
      When the source book is read
      Then the chapters are "The first page holds text that ends here.\nThe second page holds text that ends there."

    Scenario: A page number below the last body line is dropped and the sentence joins the next page
      Given a source PDF with the lines:
        | page | line                          | gap |
        | 1    | "He wrote a long and careful" | 0   |
        | 1    | "Discourse on the"            | 0   |
        | 1    | "58"                          | 20  |
        | 2    | "Method of the mind."         | 0   |
      When the source book is read
      Then the chapters are "He wrote a long and careful Discourse on the Method of the mind."

    Scenario: A year at the end of the last body line stays
      Given a source PDF with the lines:
        | page | line                                 |
        | 1    | "The two men met for the first time" |
        | 1    | "in 1912."                           |
      When the source book is read
      Then the chapters are "The two men met for the first time in 1912."

    Scenario: A chapter heading on top of a page that is not repeated stays
      Given a source PDF with the lines:
        | page | line                         | gap |
        | 1    | "Chapter One"                | 0   |
        | 1    | "The first page holds text"  | 20  |
        | 1    | "that ends here."            | 0   |
        | 2    | "The second page holds text" | 0   |
        | 2    | "that ends there."           | 0   |
      When the source book is read
      Then the chapters are "Chapter One\nThe first page holds text that ends here.\nThe second page holds text that ends there."

    Scenario: A chapter title above smaller running headers of the same words stays
      Given a source PDF with the lines:
        | page | line                         | size | gap |
        | 1    | "PREFACE"                    | 16   | 0   |
        | 1    | "The first page holds text"  | 12   | 20  |
        | 1    | "that ends here."            | 12   | 0   |
        | 2    | "PREFACE"                    | 10   | 0   |
        | 2    | "The second page holds text" | 12   | 20  |
        | 2    | "that ends there."           | 12   | 0   |
        | 3    | "PREFACE"                    | 10   | 0   |
        | 3    | "The third page holds text"  | 12   | 20  |
        | 3    | "that ends as well."         | 12   | 0   |
      When the source book is read
      Then the chapters are "PREFACE\nThe first page holds text that ends here.\nThe second page holds text that ends there.\nThe third page holds text that ends as well."

    Scenario: A roman numeral on top of a page is no page number
      Given a source PDF with the lines:
        | page | line                        | gap |
        | 1    | "XX"                        | 0   |
        | 1    | "The first page holds text" | 20  |
        | 1    | "that ends here."           | 0   |
      When the source book is read
      Then the chapters are "XX\nThe first page holds text that ends here."

    Scenario: A page number at normal pitch without a gap is dropped
      Given a source PDF with the lines:
        | page | line                 |
        | 1    | "there were"         |
        | 1    | "58"                 |
        | 2    | "times that I felt." |
      When the source book is read
      Then the chapters are "there were times that I felt."

    Scenario: A line of digits in the middle of a page stays
      Given a source PDF with the lines:
        | page | line             |
        | 1    | "Count up to"    |
        | 1    | "1984"           |
        | 1    | "and then stop." |
      When the source book is read
      Then the chapters are "Count up to 1984 and then stop."

  Rule: Reading.PdfPageNumbers
    A bare number of one to four digits in one of the first or last two lines of a page is a page number, and is dropped, when another page up to two pages before or after it has a number in an edge line (alone, or at the start or end of a longer line) that continues the same sequence: the number minus the page's place in the book is the same. A page loses at most one such number, and none when the zone rule already dropped a page number on it; with two candidates the one nearer the top goes. An isolated number, a number whose neighbours do not continue it and a number outside the two edge lines on each side stay.

    Scenario: A tight head with a bare number second is dropped
      Given a source PDF with the lines:
        | page | line                                  | gap |
        | 1    | "THE BEGINNING STAGES"                | 0   |
        | 1    | "11"                                  | 0   |
        | 1    | "The first page holds a sentence"     | 6   |
        | 1    | "that runs over the end of the page"  | 0   |
        | 2    | "THE BEGINNING STAGES"                | 0   |
        | 2    | "12"                                  | 0   |
        | 2    | "and carries on to its end."          | 6   |
        | 2    | "The second page ends here."          | 0   |
        | 3    | "THE BEGINNING STAGES"                | 0   |
        | 3    | "13"                                  | 0   |
        | 3    | "The third page holds more text."     | 6   |
        | 3    | "It ends there."                      | 0   |
      When the source book is read
      Then the chapters are "The first page holds a sentence that runs over the end of the page and carries on to its end. The second page ends here.\nThe third page holds more text. It ends there."

    Scenario: A number above a repeated footer stamp is dropped with the stamp
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "The first page holds some text" | 0  |
        | 1    | "and the page ends here." | 0  |
        | 1    | "21" | 0  |
        | 1    | "Downloaded by a reader" | 40 |
        | 2    | "The second page holds some text" | 0  |
        | 2    | "and the page ends there." | 0  |
        | 2    | "22" | 0  |
        | 2    | "Downloaded by a reader" | 40 |
        | 3    | "The third page holds some text" | 0  |
        | 3    | "and the page ends again." | 0  |
        | 3    | "23" | 0  |
        | 3    | "Downloaded by a reader" | 40 |
      When the source book is read
      Then the chapters are "The first page holds some text and the page ends here.\nThe second page holds some text and the page ends there.\nThe third page holds some text and the page ends again."

    Scenario: A lone number whose neighbours do not continue it stays
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "First page text." | 0 |
        | 2    | "Count up to" | 0 |
        | 2    | "12" | 0 |
        | 2    | "and then stop." | 0 |
        | 3    | "Third page text." | 0 |
      When the source book is read
      Then the chapters are "First page text.\nCount up to 12 and then stop.\nThird page text."

    Scenario: A bare number next to a TOC entry of another sequence stays
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "First page text." | 0 |
        | 2    | "Contents" | 0 |
        | 2    | "Introduction 7" | 0 |
        | 2    | "Chapter One 125" | 0 |
        | 3    | "The book goes on" | 0 |
        | 3    | "125" | 0 |
        | 3    | "and then it stops." | 0 |
      When the source book is read
      Then the chapters are "First page text.\nContents Introduction 7 Chapter One 125 The book goes on 125 and then it stops."

    Scenario: A number whose neighbour is off by one stays
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "Page one starts here" | 0 |
        | 1    | "11" | 0 |
        | 1    | "and goes on." | 0 |
        | 2    | "Page two starts here" | 0 |
        | 2    | "13" | 0 |
        | 2    | "and ends there." | 0 |
        | 3    | "Page three has no number." | 0 |
      When the source book is read
      Then the chapters are "Page one starts here 11 and goes on.\nPage two starts here 13 and ends there.\nPage three has no number."

    Scenario: A verse number next to a real page number stays
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "Sit and breathe." | 0 |
        | 1    | "1" | 0 |
        | 1    | "Let go of all." | 0 |
        | 1    | "31" | 0 |
        | 2    | "Rest in the quiet." | 0 |
        | 2    | "2" | 0 |
        | 2    | "Watch the thoughts pass." | 0 |
        | 2    | "32" | 0 |
        | 3    | "Notice the sound." | 0 |
        | 3    | "3" | 0 |
        | 3    | "Return to the breath." | 0 |
        | 3    | "33" | 0 |
      When the source book is read
      Then the chapters are "Sit and breathe. 1 Let go of all.\nRest in the quiet. 2 Watch the thoughts pass.\nNotice the sound. 3 Return to the breath."

    Scenario: Two numbers on a page: the one nearer the top goes
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "First top." | 0 |
        | 1    | "4" | 0 |
        | 1    | "First middle." | 0 |
        | 1    | "8" | 0 |
        | 1    | "First end." | 0 |
        | 2    | "Second top." | 0 |
        | 2    | "5" | 0 |
        | 2    | "Second middle." | 0 |
        | 2    | "9" | 0 |
        | 2    | "Second end." | 0 |
        | 3    | "Third top." | 0 |
        | 3    | "6" | 0 |
        | 3    | "Third middle." | 0 |
        | 3    | "10" | 0 |
        | 3    | "Third end." | 0 |
      When the source book is read
      Then the chapters are "First top. First middle. 8 First end.\nSecond top. Second middle. 9 Second end.\nThird top. Third middle. 10 Third end."

    Scenario: The middle line of a page of three lines is dropped when it continues the numbering
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "First top." | 0 |
        | 1    | "4" | 0 |
        | 1    | "First bottom." | 0 |
        | 2    | "Second top." | 0 |
        | 2    | "5" | 0 |
        | 2    | "Second bottom." | 0 |
        | 3    | "Third top." | 0 |
        | 3    | "6" | 0 |
        | 3    | "Third bottom." | 0 |
      When the source book is read
      Then the chapters are "First top. First bottom.\nSecond top. Second bottom.\nThird top. Third bottom."

    Scenario: A page of two lines loses its first-line number to the zone rule, not to the sequence
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "4" | 0 |
        | 1    | "First text." | 0 |
        | 2    | "5" | 0 |
        | 2    | "Second text." | 0 |
        | 3    | "6" | 0 |
        | 3    | "Third text." | 0 |
      When the source book is read
      Then the chapters are "First text.\nSecond text.\nThird text."

    Scenario: A head with a number gives the sequence for a bare number on the next page
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "Introduction 137" | 0 |
        | 1    | "Body one text." | 0 |
        | 1    | "Body one end." | 0 |
        | 2    | "Body two start." | 0 |
        | 2    | "138" | 0 |
        | 2    | "Body two end." | 0 |
      When the source book is read
      Then the chapters are "Introduction 137 Body one text. Body one end.\nBody two start. Body two end."

    Scenario: Numbers on odd pages only are dropped
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "First top." | 0 |
        | 1    | "11" | 0 |
        | 1    | "First bottom." | 0 |
        | 2    | "Second top." | 0 |
        | 2    | "Second bottom." | 0 |
        | 3    | "Third top." | 0 |
        | 3    | "13" | 0 |
        | 3    | "Third bottom." | 0 |
        | 4    | "Fourth top." | 0 |
        | 4    | "Fourth bottom." | 0 |
        | 5    | "Fifth top." | 0 |
        | 5    | "15" | 0 |
        | 5    | "Fifth bottom." | 0 |
      When the source book is read
      Then the chapters are "First top. First bottom.\nSecond top. Second bottom.\nThird top. Third bottom.\nFourth top. Fourth bottom.\nFifth top. Fifth bottom."

    Scenario: A numbering jump keeps the numbers across it out of the sequence
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "First top." | 0 |
        | 1    | "10" | 0 |
        | 1    | "First bottom." | 0 |
        | 2    | "Second top." | 0 |
        | 2    | "11" | 0 |
        | 2    | "Second bottom." | 0 |
        | 3    | "Plate three." | 0 |
        | 4    | "Fourth top." | 0 |
        | 4    | "30" | 0 |
        | 4    | "Fourth bottom." | 0 |
      When the source book is read
      Then the chapters are "First top. First bottom.\nSecond top. Second bottom.\nPlate three.\nFourth top. 30 Fourth bottom."

    Scenario: The page's own numbers never confirm each other
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "Chapter 5" | 0 |
        | 1    | "5" | 0 |
        | 1    | "Only page." | 0 |
      When the source book is read
      Then the chapters are "Chapter 5 5 Only page."

    Scenario: A full-width number in an edge line is read without error and stays
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "First top." | 0 |
        | 1    | "１２" | 0 |
        | 1    | "First bottom." | 0 |
        | 2    | "Second top." | 0 |
        | 2    | "１３" | 0 |
        | 2    | "Second bottom." | 0 |
      When the source book is read
      Then the chapters are "First top. １２ First bottom.\nSecond top. １３ Second bottom."

    Scenario: An empty page between numbered pages keeps its place in the numbering
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "First top." | 0 |
        | 1    | "11" | 0 |
        | 1    | "First bottom." | 0 |
        | 3    | "Third top." | 0 |
        | 3    | "13" | 0 |
        | 3    | "Third bottom." | 0 |
      When the source book is read
      Then the chapters are "First top. First bottom.\nThird top. Third bottom."

    Scenario: A number at the start of a head line gives the sequence for a bare number on the next page
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "137 Introduction" | 0 |
        | 1    | "Body one text." | 0 |
        | 1    | "Body one end." | 0 |
        | 2    | "Body two start." | 0 |
        | 2    | "138" | 0 |
        | 2    | "Body two end." | 0 |
      When the source book is read
      Then the chapters are "137 Introduction Body one text. Body one end.\nBody two start. Body two end."

    Scenario: A number of five digits is no page number
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "First top." | 0 |
        | 1    | "10001" | 0 |
        | 1    | "First bottom." | 0 |
        | 2    | "Second top." | 0 |
        | 2    | "10002" | 0 |
        | 2    | "Second bottom." | 0 |
        | 3    | "Third top." | 0 |
        | 3    | "10003" | 0 |
        | 3    | "Third bottom." | 0 |
      When the source book is read
      Then the chapters are "First top. 10001 First bottom.\nSecond top. 10002 Second bottom.\nThird top. 10003 Third bottom."

    Scenario: A number outside the two edge lines on each side stays
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "First top." | 0 |
        | 1    | "First second." | 0 |
        | 1    | "21" | 0 |
        | 1    | "First fourth." | 0 |
        | 1    | "First fifth." | 0 |
        | 1    | "First last." | 0 |
        | 2    | "Second top." | 0 |
        | 2    | "Second second." | 0 |
        | 2    | "22" | 0 |
        | 2    | "Second fourth." | 0 |
        | 2    | "Second fifth." | 0 |
        | 2    | "Second last." | 0 |
        | 3    | "Third top." | 0 |
        | 3    | "Third second." | 0 |
        | 3    | "23" | 0 |
        | 3    | "Third fourth." | 0 |
        | 3    | "Third fifth." | 0 |
        | 3    | "Third last." | 0 |
      When the source book is read
      Then the chapters are "First top. First second. 21 First fourth. First fifth. First last.\nSecond top. Second second. 22 Second fourth. Second fifth. Second last.\nThird top. Third second. 23 Third fourth. Third fifth. Third last."

    Scenario: A bare number in a table of contents page of another sequence stays
      Given a source PDF with the lines:
        | page | line | gap |
        | 1    | "First top." | 0 |
        | 1    | "11" | 0 |
        | 1    | "First bottom." | 0 |
        | 2    | "Contents" | 0 |
        | 2    | "125" | 0 |
        | 2    | "Chapter One." | 0 |
        | 3    | "Third top." | 0 |
        | 3    | "13" | 0 |
        | 3    | "Third bottom." | 0 |
      When the source book is read
      Then the chapters are "First top. First bottom.\nContents 125 Chapter One.\nThird top. Third bottom."

  Rule: Reading.PdfHeadings
    A line clearly larger than the book's body text is a heading: a paragraph of its own, never joined; consecutive heading lines of one size are one heading. Its level follows its size: the largest size found on at least two pages is level 1, the next level 2; sizes that differ by no more than the book's own size wobble (at least a tenth of the body size) are one level. A size found on one page only is a heading of the lowest level; where no size is found on two pages, the sizes are levels from the largest down. A drop cap (one or two large letters at the start of a paragraph) is no heading: it is joined to the first word beside it without a space. The lines of a heading printed over several rows are read from the top row down, each row from left to right. A single short line without a sentence end that starts a paragraph, does not itself start in lower case and is not followed by a line starting in lower case is a heading: it is a paragraph of its own and is never joined with the text after it or across a page. Where the book has larger lines, such a short line is also a level below theirs, but only when it stands like a heading: it is not smaller than the body text by more than the book's own size wobble, no other line stands beside it in its row, and the lines right above and below it are no such short lines. The short lines of a table or a list, small print and an attribution beside a quote are no level.

    Scenario: A heading after an empty line
      Given a PDF page with the lines:
        | line                                               |
        | "This line is long and fills the whole page width." |
        | ""                                                 |
        | "A New Section"                                    |
        | "This line is long and fills the whole page width." |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width.", "A New Section", "This line is long and fills the whole page width."

    Scenario: Runs of spaces in a heading become one space
      Given a PDF page with the lines:
        | line                                               |
        | "A   New   Section"                                |
        | "This line is long and fills the whole page width." |
      When the page is split into paragraphs
      Then the paragraphs are "A New Section", "This line is long and fills the whole page width."

    Scenario: A heading at the start of a page
      Given a PDF page with the lines:
        | line                                               |
        | "A New Section"                                    |
        | "This line is long and fills the whole page width." |
      When the page is split into paragraphs
      Then the paragraphs are "A New Section", "This line is long and fills the whole page width."

    Scenario: A heading after a short line that ends a sentence
      Given a PDF page with the lines:
        | line                                               |
        | "This line is long and fills the whole page width." |
        | "Short end."                                       |
        | "A New Section"                                    |
        | "This line is long and fills the whole page width." |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width. Short end.", "A New Section", "This line is long and fills the whole page width."

    Scenario: A short line ending in a hyphen is not a heading
      Given a PDF page with the lines:
        | line                                               |
        | "This line is long and fills the whole page width." |
        | ""                                                 |
        | "A short-"                                         |
        | "Lived thought, and then a long enough line here." |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width.", "A short- Lived thought, and then a long enough line here."

    Scenario: A short line followed by a lower-case line is not a heading
      Given a PDF page with the lines:
        | line |
        | "It is the"                                          |
        | "extensions that matter, as this long line shows."   |
      When the page is split into paragraphs
      Then the paragraphs are "It is the extensions that matter, as this long line shows."

    Scenario: A short line that continues in lower case on the next page is not a heading
      Given a PDF page with the lines:
        | page | line |
        | 1    | "This line is long and fills the whole page width."  |
        | 1    | "Short end."                                         |
        | 1    | "In psychiatry"                                      |
        | 2    | "some of the extensions were pointed out early."     |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width. Short end.", "In psychiatry some of the extensions were pointed out early."

    Scenario: A short line that starts in lower case is not a heading
      Given a PDF page with the lines:
        | line |
        | "This line is long and fills the whole page width." |
        | "" |
        | "the young Sigmund" |
        | "Freud in Vienna." |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width.", "the young Sigmund Freud in Vienna."

    Scenario: A page of one short line is one paragraph
      Given a PDF page with the lines:
        | line            |
        | "A New Section" |
      When the page is split into paragraphs
      Then the paragraphs are "A New Section"

    Scenario: A heading followed by an empty line
      Given a PDF page with the lines:
        | line                                               |
        | "A New Section"                                    |
        | ""                                                 |
        | "This line is long and fills the whole page width." |
      When the page is split into paragraphs
      Then the paragraphs are "A New Section", "This line is long and fills the whole page width."

    Scenario: A line larger than the body text is a heading paragraph
      Given a source PDF with the lines:
        | page | line                              | size |
        | 1    | "Chapter One"                     | 18   |
        | 1    | "The first line of the body text" | 12   |
        | 1    | "goes on and ends here."          | 12   |
      When the source book is read
      Then the paragraphs are "Chapter One", "The first line of the body text goes on and ends here."

    Scenario: Consecutive heading lines of one size are one heading
      Given a source PDF with the lines:
        | page | line                              | size |
        | 1    | "THE TURNING"                     | 18   |
        | 1    | "POINT"                           | 18   |
        | 1    | "The first line of the body text" | 12   |
        | 1    | "goes on and ends here."          | 12   |
      When the source book is read
      Then the paragraphs are "THE TURNING POINT", "The first line of the body text goes on and ends here."

    Scenario: A chapter title printed over three lines is one heading
      Given a source PDF with the lines:
        | page | line                              | size |
        | 1    | "CRISIS"                          | 18   |
        | 1    | "AND"                             | 18   |
        | 1    | "TRANSFORMATION"                  | 18   |
        | 1    | "The first line of the body text" | 12   |
        | 1    | "goes on and ends here."          | 12   |
      When the source book is read
      Then the paragraphs are "CRISIS AND TRANSFORMATION", "The first line of the body text goes on and ends here."

    Scenario: A heading is not joined with the text of the next page
      Given a source PDF with the lines:
        | page | line                              | size |
        | 1    | "The first line of the body text" | 12   |
        | 1    | "Chapter Two"                     | 18   |
        | 2    | "continues here and ends."        | 12   |
      When the source book is read
      Then the paragraphs are "The first line of the body text", "Chapter Two", "continues here and ends."

    Scenario: A drop cap is joined to the word beside it
      Given a source PDF with the lines:
        | page | line                               | size | gap  |
        | 1    | "M"                                | 31   | 0    |
        | 1    | "it diesem Buch beginnt die Reise" | 12   | -7.4 |
        | 1    | "des Lesers in ein fernes Land."   | 12   | 0    |
      When the source book is read
      Then the paragraphs are "Mit diesem Buch beginnt die Reise des Lesers in ein fernes Land."

    Scenario: The largest size on two pages is level 1, the next size level 2
      Given a source PDF with the lines:
        | page | line               | size |
        | 1    | "Part One"         | 22   |
        | 1    | "Body of page one." | 12   |
        | 2    | "Chapter A"        | 16   |
        | 2    | "Body of page two." | 12   |
        | 3    | "Chapter B"        | 16   |
        | 3    | "Body of page three." | 12 |
        | 4    | "Part Two"         | 22   |
        | 4    | "Body of page four." | 12  |
      When the source book is read
      Then the table of contents is:
        | label       | level | chapter | paragraph |
        | "Part One"  | 1     | 1       | 1         |
        | "Chapter A" | 2     | 1       | 3         |
        | "Chapter B" | 2     | 1       | 5         |
        | "Part Two"  | 1     | 2       | 1         |

    Scenario: Heading sizes within a tenth of the body size are one level
      Given a source PDF with the lines:
        | page | line                | size |
        | 1    | "Chapter One"       | 18   |
        | 1    | "Body of page one." | 12   |
        | 2    | "Chapter Two"       | 17   |
        | 2    | "Body of page two." | 12   |
      When the source book is read
      Then the table of contents is:
        | label         | level | chapter | paragraph |
        | "Chapter One" | 1     | 1       | 1         |
        | "Chapter Two" | 1     | 2       | 1         |

    Scenario: A size found on one page only is the lowest level
      Given a source PDF with the lines:
        | page | line                | size |
        | 1    | "THE TITLE"         | 59   |
        | 2    | "Chapter One"       | 18   |
        | 2    | "Body of page two." | 12   |
        | 3    | "Chapter Two"       | 18   |
        | 3    | "Body of page three." | 12 |
      When the source book is read
      Then the table of contents is:
        | label         | level | chapter | paragraph |
        | "THE TITLE"   | 2     | 1       | 1         |
        | "Chapter One" | 1     | 2       | 1         |
        | "Chapter Two" | 1     | 3       | 1         |

    Scenario: Without a size on two pages the sizes are levels from the largest down
      Given a source PDF with the lines:
        | page | line                | size |
        | 1    | "Big Heading"       | 22   |
        | 1    | "Body of page one." | 12   |
        | 2    | "Small Heading"     | 16   |
        | 2    | "Body of page two." | 12   |
      When the source book is read
      Then the table of contents is:
        | label           | level | chapter | paragraph |
        | "Big Heading"   | 1     | 1       | 1         |
        | "Small Heading" | 2     | 1       | 3         |

    Scenario: A size on two pages is above a size on one page
      Given a source PDF with the lines:
        | page | line                  | size |
        | 1    | "Big Heading"         | 22   |
        | 1    | "Body of page one."   | 12   |
        | 2    | "Small Heading"       | 16   |
        | 2    | "Body of page two."   | 12   |
        | 3    | "Other Heading"       | 16   |
        | 3    | "Body of page three." | 12   |
      When the source book is read
      Then the table of contents is:
        | label           | level | chapter | paragraph |
        | "Big Heading"   | 2     | 1       | 1         |
        | "Small Heading" | 1     | 2       | 1         |
        | "Other Heading" | 1     | 3       | 1         |

    Scenario: A short line is a heading below the size headings
      Given a source PDF with the lines:
        | page | line                                           | size |
        | 1    | "Chapter One"                                  | 18   |
        | 1    | "This line is long and fills the whole page width." | 12 |
        | 1    | "Short end."                                   | 12   |
        | 1    | "A New Section"                                | 12   |
        | 1    | "This line is long and fills the whole page width." | 12 |
        | 2    | "Chapter Two"                                  | 18   |
        | 2    | "This line is long and fills the whole page width." | 12 |
      When the source book is read
      Then the table of contents is:
        | label           | level | chapter | paragraph |
        | "Chapter One"   | 1     | 1       | 1         |
        | "A New Section" | 2     | 1       | 3         |
        | "Chapter Two"   | 1     | 2       | 1         |

    Scenario: The short lines of a table are no headings
      Given a source PDF with the lines:
        | page | line                                                | size |
        | 1    | "Chapter One"                                       | 18   |
        | 1    | "This line is long and fills the whole page width." | 12   |
        | 1    | "Short end."                                        | 12   |
        | 1    | "YIN"                                               | 12   |
        | 1    | "FEMININE"                                          | 12   |
        | 1    | "CONTRACTIVE"                                       | 12   |
        | 1    | "This line is long and fills the whole page width." | 12   |
        | 2    | "Chapter Two"                                       | 18   |
        | 2    | "The second page holds a line that is just as long." | 12  |
      When the source book is read
      Then the table of contents is:
        | label         | level | chapter | paragraph |
        | "Chapter One" | 1     | 1       | 1         |
        | "Chapter Two" | 1     | 2       | 1         |

    Scenario: Small print and a line beside another line are no headings
      Given a source PDF with the lines:
        | page | line                                                | size | gap   | x   |
        | 1    | "Chapter One"                                       | 18   | 0     | 25  |
        | 1    | "This line is long and fills the whole page width." | 12   | 0     | 25  |
        | 1    | "Short end."                                        | 12   | 0     | 25  |
        | 1    | "Carl Rogers"                                       | 12   | -14.4 | 300 |
        | 1    | "This line is long and fills the whole page width." | 12   | 10    | 25  |
        | 1    | "Short end."                                        | 12   | 0     | 25  |
        | 1    | "Q175.C246"                                         | 7    | 0     | 25  |
        | 1    | "This line is long and fills the whole page width." | 12   | 0     | 25  |
      When the source book is read
      Then the table of contents is:
        | label         | level | chapter | paragraph |
        | "Chapter One" | 1     | 1       | 1         |

  Rule: Reading.PdfChapters
    A PDF whose headings have levels starts a new chapter at the top level it uses, as in `Reading.HeadingChapters`; text before the first such heading is a chapter of its own. A PDF without such headings has a chapter every N pages (the "PDF pages per chapter" setting).

    Scenario: A heading starts a chapter
      Given a source PDF with the lines:
        | page | line                  | size |
        | 1    | "Chapter One"         | 18   |
        | 1    | "Body of page one."   | 12   |
        | 2    | "Body of page two."   | 12   |
        | 3    | "Chapter Two"         | 18   |
        | 3    | "Body of page three." | 12   |
      When the source book is read
      Then the chapters are "Chapter One\nBody of page one.\nBody of page two.", "Chapter Two\nBody of page three."

    Scenario: Text before the first heading is a chapter of its own
      Given a source PDF with the lines:
        | page | line                | size |
        | 1    | "Body of page one." | 12   |
        | 2    | "Chapter One"       | 18   |
        | 2    | "Body of page two." | 12   |
      When the source book is read
      Then the chapters are "Body of page one.", "Chapter One\nBody of page two."

    Scenario: A PDF without headings has a chapter every N pages
      Given a source PDF with the lines:
        | page | line                  | size |
        | 1    | "Body of page one."   | 12   |
        | 2    | "Body of page two."   | 12   |
        | 3    | "Body of page three." | 12   |
      When the source book is read with 2 pages per chapter
      Then the chapters are "Body of page one.\nBody of page two.", "Body of page three."

  Rule: Reading.PdfPageJoin
    A paragraph that runs over a page end stays one paragraph: the last paragraph of a page is joined with the first of the next page with text when it does not end a sentence and neither is a heading. A joined paragraph belongs to the page and chapter where it starts. Footnotes do not count: the join steps over them.

    Scenario: A sentence that runs over a page end is one paragraph
      Given a PDF page with the lines:
        | page | line |
        | 1    | "there were"                                         |
        | 2    | "times that I felt."                                 |
      When the page is split into paragraphs
      Then the paragraphs are "there were times that I felt."

    Scenario: A page that ends a sentence ends the paragraph
      Given a PDF page with the lines:
        | page | line |
        | 1    | "This line is long and fills the whole page width."  |
        | 2    | "Next one."                                          |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width.", "Next one."

    Scenario Outline: Every sentence end mark ends the paragraph at a page end
      Given the project translates from <language> to "Hungarian"
      And a PDF page with the lines:
        | page | line    |
        | 1    | <end>   |
        | 2    | "Next." |
      When the page is split into paragraphs
      Then the paragraphs are <read>, "Next."

      Examples:
        | language  | end             | read |
        | "English" | "It ended."     | "It ended." |
        | "English" | "Did it end?"   | "Did it end?" |
        | "English" | "It ended!"     | "It ended!" |
        | "English" | "And then…"     | "And then…" |
        | "English" | "As follows:"   | "As follows:" |
        | "English" | "He said “yes”" | "He said “yes”" |
        | "English" | "He said "yes"" | "He said \u0022yes\u0022" |
        | "English" | "He said ‘yes’" | "He said ‘yes’" |
        | "English" | "(see above)"   | "(see above)" |
        | "English" | "[see above]"   | "[see above]" |
        | "English" | "«Ja»"          | "«Ja»" |
        | "English" | "‹Ja›"          | "‹Ja›" |
        | "Chinese" | "他说。"           | "他说。" |

    Scenario: A capital letter can continue a sentence
      Given a PDF page with the lines:
        | page | line |
        | 1    | "said to"                                            |
        | 2    | "Freud that it was."                                 |
      When the page is split into paragraphs
      Then the paragraphs are "said to Freud that it was."

    Scenario: A word hyphenated over a page end is joined
      Given a PDF page with the lines:
        | page | line |
        | 1    | "trans-"                                             |
        | 2    | "lation."                                            |
      When the page is split into paragraphs
      Then the paragraphs are "translation."

    Scenario: A heading at a page end is not joined
      Given a PDF page with the lines:
        | page | line |
        | 1    | "This line is long and fills the whole page width."  |
        | 1    | "Short end."                                         |
        | 1    | "The State of Ecstasy"                               |
        | 2    | "The second page ends with another line as long."    |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width. Short end.", "The State of Ecstasy", "The second page ends with another line as long."

    Scenario: An empty page does not end the paragraph
      Given a PDF page with the lines:
        | page | line |
        | 1    | "there were"                                         |
        | 3    | "times that I felt."                                 |
      When the page is split into paragraphs
      Then the paragraphs are "there were times that I felt."

    Scenario: Chinese pages are joined without a space
      Given the project translates from "Chinese" to "Hungarian"
      And a PDF page with the lines:
        | page | line |
        | 1    | "他说"                                                 |
        | 2    | "了一句话。"                                              |
      When the page is split into paragraphs
      Then the paragraphs are "他说了一句话。"

    Scenario: A short lower-case line at the top of a page continues the sentence
      Given a PDF page with the lines:
        | page | line |
        | 1    | "This line is long and fills the whole page width." |
        | 1    | "This line is long and fills the whole page width." |
        | 1    | "This line is long and fills the whole page width." |
        | 1    | "This line is long and fills the whole page width." |
        | 1    | "and the theory was developed further by" |
        | 2    | "the young Sigmund" |
        | 2    | "Freud in Vienna." |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width. This line is long and fills the whole page width. This line is long and fills the whole page width. This line is long and fills the whole page width. and the theory was developed further by the young Sigmund Freud in Vienna."

    Scenario: A sparse page is measured by the width of the full pages
      Given a PDF page with the lines:
        | page | line |
        | 1    | "This line is long and fills the whole page width"   |
        | 1    | "This line is long and fills the whole page width"   |
        | 1    | "This line is long and fills the whole page width"   |
        | 1    | "This line is long and fills the whole page width"   |
        | 1    | "This line is long and fills the whole page width."  |
        | 2    | "A New Section"                                      |
        | 2    | "Tail of it."                                        |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width This line is long and fills the whole page width This line is long and fills the whole page width This line is long and fills the whole page width This line is long and fills the whole page width.", "A New Section", "Tail of it."

    Scenario: A joined paragraph belongs to the chapter where it starts
      Given a source PDF with the pages:
        | text    |
        | "Runs"  |
        | "on."   |
        | "Next." |
      When the source book is read with 1 page per chapter
      Then the chapters are "Runs on.", "Next."

    Scenario: The page join steps over a footnote
      Given a source PDF with the lines:
        | page | line                 | size | gap |
        | 1    | "And so it was that" | 12   | 0   |
        | 1    | "there were"         | 12   | 0   |
        | 1    | "1. A note."         | 8    | 20  |
        | 2    | "times."             | 12   | 0   |
      When the source book is read
      Then the paragraphs are "And so it was that there were times.", "[^1] A note."

  Rule: Reading.PdfFootnotes
    A footnote of a PDF page leaves the running text: the lines at the bottom of the page that are clearly smaller than the book's body text, stand below a clear gap and start with a note label (`*`, `†`, a number with or without a point). Each label line starts a note; a note of several lines is joined. The note becomes one paragraph `[^n] text` at the end of the chapter, as in `Reading.Footnotes`. A small block below the gap without a label continues the last note of the page before, when that page ended with a note that is not yet a complete sentence. A block also needs a line of body-size text above it on its page, unless it continues an open note from the page before. A block that fails any of these tests stays in the running text. A note that no mark refers to is still written, at the end of the chapter, without a link.

    Scenario: A sentence runs over a page end past its footnote
      Given a source PDF with the lines:
        | page | line                 | size | gap |
        | 1    | "In his old age"     | 12   | 0   |
        | 1    | "Jung wrote{1} that" | 12   | 0   |
        | 1    | "1. Letter."         | 8    | 20  |
        | 2    | "it was late."       | 12   | 0   |
      When the source book is read
      Then the paragraphs are "In his old age Jung wrote[^1] that it was late.", "[^1] Letter."

    Scenario: A Chinese sentence runs over a page end past its footnote
      Given the project translates from "Chinese" to "Hungarian"
      And a source PDF with the lines:
        | page | line               | size | gap |
        | 1    | "他在晚年给朋友"          | 12   | 0   |
        | 1    | "写了一封信{1}说"        | 12   | 0   |
        | 1    | "1. 这封信。"           | 8    | 20  |
        | 2    | "天色已晚。"             | 12   | 0   |
      When the source book is read
      Then the paragraphs are "他在晚年给朋友写了一封信[^1]说天色已晚。", "[^1] 这封信。"

    Scenario: The lines of a note are joined
      Given a source PDF with the lines:
        | page | line                    | size | gap |
        | 1    | "The prophet saw it"    | 12   | 0   |
        | 1    | "in a vision."          | 12   | 0   |
        | 1    | "1. Sach. 4,"           | 8    | 20  |
        | 1    | "10."                   | 8    | 0   |
      When the source book is read
      Then the paragraphs are "The prophet saw it in a vision.", "[^1] Sach. 4, 10."

    Scenario: A small table above the gap stays text, the note below it leaves
      Given a source PDF with the lines:
        | page | line                    | size | gap |
        | 1    | "The figures were these:" | 12 | 0   |
        | 1    | "the second line of text" | 12 | 0   |
        | 1    | "Year 1912 and 1913"    | 9    | 0   |
        | 1    | "Cases 4 and 5"         | 9    | 0   |
        | 1    | "* The term"            | 9    | 20  |
      When the source book is read
      Then the paragraphs are "The figures were these: the second line of text Year 1912 and 1913 Cases 4 and 5", "[^1] The term"

    Scenario: A small block below the gap without a label stays text
      Given a source PDF with the lines:
        | page | line                     | size | gap |
        | 1    | "The old house stood"    | 12   | 0   |
        | 1    | "on the hill."           | 12   | 0   |
        | 1    | "Fig. 3 The old house."  | 8    | 20  |
      When the source book is read
      Then the paragraphs are "The old house stood on the hill.", "Fig. 3 The old house."

    Scenario: A page of small print with no body text above it is not taken as page footnotes
      Given a source PDF with the lines:
        | page | line                     | size | gap |
        | 1    | "The old house stood"    | 12   | 0   |
        | 1    | "on the hill above the town"  | 12   | 0   |
        | 1    | "and nobody went near it"     | 12   | 0   |
        | 1    | "after the long winter."      | 12   | 0   |
        | 2    | "1. The first note."     | 8    | 0   |
        | 2    | "2. The second note."    | 8    | 20  |
      When the source book is read
      Then the paragraphs are "The old house stood on the hill above the town and nobody went near it after the long winter.", "1. The first note. 2. The second note."

    Scenario: An unlabelled block continues the unfinished note of the page before
      Given a source PDF with the lines:
        | page | line                     | size | gap |
        | 1    | "The whole is made"      | 12   | 0   |
        | 1    | "of its parts."          | 12   | 0   |
        | 1    | "* The term"             | 8    | 20  |
        | 2    | "The parts make"         | 12   | 0   |
        | 2    | "the whole."             | 12   | 0   |
        | 2    | "of smaller units."      | 8    | 20  |
      When the source book is read
      Then the paragraphs are "The whole is made of its parts.", "The parts make the whole.", "[^1] The term of smaller units."

    Scenario: A small quote in the middle of a page stays text
      Given a source PDF with the lines:
        | page | line                       | size | gap |
        | 1    | "He opened the book"       | 12   | 0   |
        | 1    | "and read:"                | 12   | 0   |
        | 1    | "1. Know yourself."        | 9    | 20  |
        | 1    | "Then he closed the book"  | 12   | 20  |
        | 1    | "again."                   | 12   | 0   |
      When the source book is read
      Then the paragraphs are "He opened the book and read: 1. Know yourself.", "Then he closed the book again."

    Scenario: A note without a mark is written at the chapter end, unlinked
      Given a source PDF with the lines:
        | page | line                     | size | gap |
        | 1    | "The whole is made"      | 12   | 0   |
        | 1    | "of its parts."          | 12   | 0   |
        | 1    | "1. A note."             | 8    | 20  |
      When the source book is read
      Then the paragraphs are "The whole is made of its parts.", "[^1] A note."

    Scenario: A small block after a complete note stays text
      Given a source PDF with the lines:
        | page | line                     | size | gap |
        | 1    | "The prophet saw it"     | 12   | 0   |
        | 1    | "in a vision."           | 12   | 0   |
        | 1    | "1. Sach. 4, 10."        | 8    | 20  |
        | 2    | "The old house stood"    | 12   | 0   |
        | 2    | "on the hill."           | 12   | 0   |
        | 2    | "Fig. 3"                 | 8    | 20  |
      When the source book is read
      Then the paragraphs are "The prophet saw it in a vision.", "The old house stood on the hill.", "Fig. 3", "[^1] Sach. 4, 10."

    # The Turning Point p40: the wide spaces and the tight pitch make the layout analysis read the two note lines as
    # one line, word by word interleaved. This guards the whole read through a real PDF; the baseline split itself is
    # checked with hand-made words in PdfLayoutReaderTests.
    Scenario: Two tight note lines read as one line are told apart by their baselines
      Given a source PDF with the lines:
        | page | line                                              | size | gap  | x  |
        | 1    | "Intuitive knowledge is based on a direct"        | 12   | 0    | 25 |
        | 1    | "experience. It tends to be synthesizing,"        | 12   | 0    | 25 |
        | 1    | "holistic,* and nonlinear."                       | 12   | 0    | 25 |
        | 1    | "*    The    term    from    the    Greek"       | 9    | 20   | 35 |
        | 1    | "of    reality    in    terms    of    wholes"   | 9    | -5.6 | 25 |
      When the source book is read
      Then the paragraphs are "Intuitive knowledge is based on a direct experience. It tends to be synthesizing, holistic,[^1] and nonlinear.", "[^1] The term from the Greek of reality in terms of wholes"

  Rule: Reading.PdfFootnoteMarks
    A footnote reference in the body of a PDF page — a clearly smaller digit (raised, or on the baseline in a scan), or a `*` or `†` right after a word — becomes the mark `[^n]` when a note with that label belongs to it: a page footnote of the same page, or an endnote of the book's endnote list paired by number (`Reading.PdfEndnotes`); the k-th mark of a label goes with the k-th page note of that label. The numbers run through the book. A mark without a note stays as printed.

    Scenario: A star after a word becomes a mark
      Given a source PDF with the lines:
        | page | line                     | size | gap |
        | 1    | "It was a holistic,* and" | 12  | 0   |
        | 1    | "whole view."            | 12   | 0   |
        | 1    | "* The term"             | 8    | 20  |
      When the source book is read
      Then the paragraphs are "It was a holistic,[^1] and whole view.", "[^1] The term"

    Scenario: Two star marks go with two star notes in order
      Given a source PDF with the lines:
        | page | line                | size | gap |
        | 1    | "The first* and"    | 12   | 0   |
        | 1    | "the second* idea." | 12   | 0   |
        | 1    | "* One."            | 8    | 20  |
        | 1    | "* Two."            | 8    | 0   |
      When the source book is read
      Then the paragraphs are "The first[^1] and the second[^2] idea.", "[^1] One.", "[^2] Two."

    Scenario: A star without a star note stays
      Given a source PDF with the lines:
        | page | line                  | size | gap |
        | 1    | "Note the star* here" | 12   | 0   |
        | 1    | "and there."          | 12   | 0   |
        | 1    | "1. Other."           | 8    | 20  |
      When the source book is read
      Then the paragraphs are "Note the star* here and there.", "[^1] Other."

    Scenario: A raised digit on a line of its own is a mark, not a page number
      Given a source PDF with the lines:
        | page | line                  | size | gap |
        | 1    | "The second{2} point" | 12   | 0   |
        | 1    | "is made."            | 12   | 0   |
        | 1    | "2. Two."             | 8    | 20  |
      When the source book is read
      Then the paragraphs are "The second[^1] point is made.", "[^1] Two."

    Scenario: The mark numbers run through the book
      Given a source PDF with the lines:
        | page | line                 | size | gap |
        | 1    | "Jung wrote{1} that" | 12   | 0   |
        | 1    | "it was late."       | 12   | 0   |
        | 1    | "1. Letter."         | 8    | 20  |
        | 2    | "Freud said{1} so"   | 12   | 0   |
        | 2    | "too."               | 12   | 0   |
        | 2    | "1. Talk."           | 8    | 20  |
      When the source book is read
      Then the paragraphs are "Jung wrote[^1] that it was late.", "Freud said[^2] so too.", "[^1] Letter.", "[^2] Talk."

    Scenario: A second mark of a label with one note stays as printed
      Given a source PDF with the lines:
        | page | line                   | size | gap |
        | 1    | "Jung{1} and Freud{1}" | 12   | 0   |
        | 1    | "wrote it."            | 12   | 0   |
        | 1    | "1. Letter."           | 8    | 20  |
      When the source book is read
      Then the paragraphs are "Jung[^1] and Freud1 wrote it.", "[^1] Letter."

    Scenario: A mark after a hyphen at a line end is kept once
      Given a source PDF with the lines:
        | page | line              | size | gap |
        | 1    | "The trans-{1}"   | 12   | 0   |
        | 1    | "lation is done." | 12   | 0   |
        | 1    | "1. From German." | 8    | 20  |
      When the source book is read
      Then the paragraphs are "The trans[^1]lation is done.", "[^1] From German."

    Scenario: The read note counts the notes and the linked ones
      Given a source PDF with the lines:
        | page | line                | size | gap |
        | 1    | "Jung wrote{1} that" | 12   | 0   |
        | 1    | "it was late."      | 12   | 0   |
        | 1    | "1. Letter."        | 8    | 20  |
        | 1    | "2. Other."         | 8    | 0   |
      When the source book is read
      Then the read note is "PDF footnotes: 2 notes, 1 linked"

    Scenario: A book that is not a PDF has no read note
      Given a source EPUB titled "The Hobbit" by the authors (none)
      When the source book is read
      Then the book has no read note

  Rule: Reading.PdfEndnotes
    Endnotes of a PDF — a notes list at the end of the book, labelled `1`, `2`, `3` … — are linked to their marks by the numbers alone. The digit marks of the body, in reading order, form groups (a group starts where the numbering restarts); each group is paired, in order, with the nearest following list of notes whose labels count up from 1. A pair is accepted only when at least 80% of the group's numbers find a note and at least 80% of the list's notes find a mark; a pair of fewer than 5 marks or notes is accepted only next to a larger accepted pair. An accepted note leaves its page and becomes the paragraph `[^n] text` at the end of the chapter, as in `Reading.PdfFootnotes`; its mark becomes `[^n]`. A list that fails any test stays in the running text, marks and all.

    Scenario: Endnotes at the end of the book are linked to their marks
      Given a source PDF with the lines:
        | page | line                                         | size | gap |
        | 1    | "Jung wrote{1} that it was late and Freud"   | 12   | 0   |
        | 1    | "said{2} so too, as the whole world{3} knew,"| 12   | 0   |
        | 1    | "and the rest{4} of the old letters{5} were" | 12   | 0   |
        | 1    | "never found anywhere."                      | 12   | 0   |
        | 2    | "1. First note."                             | 9    | 0   |
        | 2    | "2. Second note."                            | 9    | 0   |
        | 2    | "3. Third note."                             | 9    | 0   |
        | 2    | "4. Fourth note."                            | 9    | 0   |
        | 2    | "5. Fifth note."                             | 9    | 0   |
      When the source book is read
      Then the paragraphs are "Jung wrote[^1] that it was late and Freud said[^2] so too, as the whole world[^3] knew, and the rest[^4] of the old letters[^5] were never found anywhere.", "[^1] First note.", "[^2] Second note.", "[^3] Third note.", "[^4] Fourth note.", "[^5] Fifth note."

    Scenario: A numbered list in the middle of the book is not taken for the notes
      Given a source PDF with the lines:
        | page | line                                         | size | gap |
        | 1    | "Jung wrote{1} that it was late and Freud"   | 12   | 0   |
        | 1    | "said{2} so too, as the whole world{3} knew,"| 12   | 0   |
        | 1    | "and the rest{4} of the old letters{5} were" | 12   | 0   |
        | 1    | "never found anywhere."                      | 12   | 0   |
        | 2    | "1. Wake up early in the morning."           | 12   | 0   |
        | 2    | "2. Wash and dress with some care."          | 12   | 0   |
        | 2    | "3. Read the letters of the old masters."    | 12   | 0   |
        | 3    | "1. First note."                             | 9    | 0   |
        | 3    | "2. Second note."                            | 9    | 0   |
        | 3    | "3. Third note."                             | 9    | 0   |
        | 3    | "4. Fourth note."                            | 9    | 0   |
        | 3    | "5. Fifth note."                             | 9    | 0   |
      When the source book is read
      Then the paragraphs are "Jung wrote[^1] that it was late and Freud said[^2] so too, as the whole world[^3] knew, and the rest[^4] of the old letters[^5] were never found anywhere.", "1. Wake up early in the morning. 2. Wash and dress with some care. 3. Read the letters of the old masters.", "[^1] First note.", "[^2] Second note.", "[^3] Third note.", "[^4] Fourth note.", "[^5] Fifth note."

    Scenario: The read note counts the endnotes
      Given a source PDF with the lines:
        | page | line                                         | size | gap |
        | 1    | "Jung wrote{1} that it was late and Freud"   | 12   | 0   |
        | 1    | "said{2} so too, as the whole world{3} knew,"| 12   | 0   |
        | 1    | "and the rest{4} of the old letters{5} were" | 12   | 0   |
        | 1    | "never found anywhere."                      | 12   | 0   |
        | 2    | "1. First note."                             | 9    | 0   |
        | 2    | "2. Second note."                            | 9    | 0   |
        | 2    | "3. Third note."                             | 9    | 0   |
        | 2    | "4. Fourth note."                            | 9    | 0   |
        | 2    | "5. Fifth note."                             | 9    | 0   |
      When the source book is read
      Then the read note is "PDF footnotes: 0 notes, 0 linked; endnotes: 5 notes, 5 linked, 0 pairs rejected"

    Scenario: A list that does not fit its marks is rejected and stays text
      Given a source PDF with the lines:
        | page | line                                         | size | gap |
        | 1    | "Jung wrote{1} that it was late and Freud"   | 12   | 0   |
        | 1    | "said{2} so too, as the whole world{3} knew,"| 12   | 0   |
        | 1    | "and the rest{4} of the old letters{5} were" | 12   | 0   |
        | 1    | "never found anywhere."                      | 12   | 0   |
        | 2    | "1. First note."                             | 9    | 0   |
        | 2    | "2. Second note."                            | 9    | 0   |
        | 2    | "3. Third note."                             | 9    | 0   |
      When the source book is read
      Then the read note is "PDF footnotes: 0 notes, 0 linked; endnotes: 0 notes, 0 linked, 1 pairs rejected (rejected 60%/100%)"

    Scenario: Two chapters with their own numbering are linked each to its own notes
      Given a source PDF with the lines:
        | page | line                                         | size | gap |
        | 1    | "Jung wrote{1} that it was late and Freud"   | 12   | 0   |
        | 1    | "said{2} so too, as the whole world{3} knew,"| 12   | 0   |
        | 1    | "and the rest{4} of the old letters{5} were" | 12   | 0   |
        | 1    | "never found anywhere."                      | 12   | 0   |
        | 2    | "Adler wrote{1} that it was early and Klein" | 12   | 0   |
        | 2    | "said{2} so too, as the whole town{3} knew," | 12   | 0   |
        | 2    | "and the rest{4} of the new letters{5} were" | 12   | 0   |
        | 2    | "always found somewhere."                    | 12   | 0   |
        | 3    | "NOTES ONE"                                  | 18   | 0   |
        | 3    | "1. First note of Jung."                     | 9    | 0   |
        | 3    | "2. Second note of Jung."                    | 9    | 0   |
        | 3    | "3. Third note of Jung."                     | 9    | 0   |
        | 3    | "4. Fourth note of Jung."                    | 9    | 0   |
        | 3    | "5. Fifth note of Jung."                     | 9    | 0   |
        | 4    | "NOTES TWO"                                  | 18   | 0   |
        | 4    | "1. First note of Adler."                    | 9    | 0   |
        | 4    | "2. Second note of Adler."                   | 9    | 0   |
        | 4    | "3. Third note of Adler."                    | 9    | 0   |
        | 4    | "4. Fourth note of Adler."                   | 9    | 0   |
        | 4    | "5. Fifth note of Adler."                    | 9    | 0   |
      When the source book is read
      Then the paragraphs are "Jung wrote[^1] that it was late and Freud said[^2] so too, as the whole world[^3] knew, and the rest[^4] of the old letters[^5] were never found anywhere.", "Adler wrote[^6] that it was early and Klein said[^7] so too, as the whole town[^8] knew, and the rest[^9] of the new letters[^10] were always found somewhere.", "[^1] First note of Jung.", "[^2] Second note of Jung.", "[^3] Third note of Jung.", "[^4] Fourth note of Jung.", "[^5] Fifth note of Jung.", "[^6] First note of Adler.", "[^7] Second note of Adler.", "[^8] Third note of Adler.", "[^9] Fourth note of Adler.", "[^10] Fifth note of Adler."

    Scenario: An indented paragraph inside a note stays part of that note
      Given a source PDF with the lines:
        | page | line                                         | size | gap | x  |
        | 1    | "Jung wrote{1} that it was late and Freud"   | 12   | 0   | 25 |
        | 1    | "said{2} so too, as the whole world{3} knew,"| 12   | 0   | 25 |
        | 1    | "and the rest{4} of the old letters{5} were" | 12   | 0   | 25 |
        | 1    | "never found anywhere."                      | 12   | 0   | 25 |
        | 2    | "1. First note."                             | 9    | 0   | 25 |
        | 2    | "2. Second note, which goes on"              | 9    | 0   | 25 |
        | 2    | "A second paragraph of the same note"        | 9    | 0   | 40 |
        | 2    | "and ends here."                             | 9    | 0   | 25 |
        | 2    | "3. Third note."                             | 9    | 0   | 25 |
        | 2    | "4. Fourth note."                            | 9    | 0   | 25 |
        | 2    | "5. Fifth note."                             | 9    | 0   | 25 |
      When the source book is read
      Then the paragraphs are "Jung wrote[^1] that it was late and Freud said[^2] so too, as the whole world[^3] knew, and the rest[^4] of the old letters[^5] were never found anywhere.", "[^1] First note.", "[^2] Second note, which goes on A second paragraph of the same note and ends here.", "[^3] Third note.", "[^4] Fourth note.", "[^5] Fifth note."

  Rule: Reading.PdfEndnoteEnd
    The heading lines right above the first note of an accepted list (no other text between) belong to the notes section: they are dropped when every note of the list is linked to a mark, and stay in the text otherwise.

    Scenario: The heading of a fully linked notes section is dropped
      Given a source PDF with the lines:
        | page | line                                         | size | gap |
        | 1    | "Jung wrote{1} that it was late and Freud"   | 12   | 0   |
        | 1    | "said{2} so too, as the whole world{3} knew,"| 12   | 0   |
        | 1    | "and the rest{4} of the old letters{5} were" | 12   | 0   |
        | 1    | "never found anywhere."                      | 12   | 0   |
        | 2    | "NOTES"                                      | 18   | 0   |
        | 2    | "1. First note."                             | 9    | 0   |
        | 2    | "2. Second note."                            | 9    | 0   |
        | 2    | "3. Third note."                             | 9    | 0   |
        | 2    | "4. Fourth note."                            | 9    | 0   |
        | 2    | "5. Fifth note."                             | 9    | 0   |
      When the source book is read
      Then the paragraphs are "Jung wrote[^1] that it was late and Freud said[^2] so too, as the whole world[^3] knew, and the rest[^4] of the old letters[^5] were never found anywhere.", "[^1] First note.", "[^2] Second note.", "[^3] Third note.", "[^4] Fourth note.", "[^5] Fifth note."

    Scenario: The heading stays when one note of the section is not linked
      Given a source PDF with the lines:
        | page | line                                         | size | gap |
        | 1    | "Jung wrote{1} that it was late and Freud"   | 12   | 0   |
        | 1    | "said{2} so too, as the whole world{3} knew,"| 12   | 0   |
        | 1    | "and the rest{4} of the old letters{5} were"  | 12   | 0   |
        | 1    | "never found anywhere."                      | 12   | 0   |
        | 2    | "NOTES"                                      | 18   | 0   |
        | 2    | "1. First note."                             | 9    | 0   |
        | 2    | "2. Second note."                            | 9    | 0   |
        | 2    | "3. Third note."                             | 9    | 0   |
        | 2    | "4. Fourth note."                            | 9    | 0   |
        | 2    | "5. Fifth note."                             | 9    | 0   |
        | 2    | "6. Sixth note."                             | 9    | 0   |
      When the source book is read
      Then the paragraphs are "Jung wrote[^1] that it was late and Freud said[^2] so too, as the whole world[^3] knew, and the rest[^4] of the old letters[^5] were never found anywhere.", "[^1] First note.", "[^2] Second note.", "[^3] Third note.", "[^4] Fourth note.", "[^5] Fifth note.", "NOTES", "6. Sixth note."

  Rule: Reading.SourceTitle

    The book's title is the title in the source metadata (EPUB `dc:title`, PDF document title, DOCX `dc:title`, Markdown front matter `title`). A plain text source, and a Markdown source without a front matter title, has the file name as its title. An empty or placeholder title (Untitled with or without a number, Unknown, No title, Title, Document) gives the source file name instead, and a catalogue string joined by ` -- ` keeps only its first part; a placeholder left after the cut also gives the file name. Two more stand-ins give the file name too: a title that starts with the tool name "Microsoft Word - " (any case), and a title of 80 or more characters (text elements) that has no separator (a colon, a dash with a space on both sides, an opening bracket), which is a sentence in the title field, not a title.

    Scenario Outline: The title of an EPUB source
      Given the source file is named <file>
      And a source EPUB titled <metadata> by the authors (none)
      When the source book is read
      Then the book title is <title>

      Examples:
        | metadata                                       | file        | title                 |
        | "The Hobbit"                                   | "book.epub" | "The Hobbit"          |
        | "Unknown"                                      | "book.epub" | "book"                |
        | ""                                             | "book.epub" | "book"                |
        | "Untitled Love Story"                          | "book.epub" | "Untitled Love Story" |
        | "Antwort auf Hiob -- Carl Gustav Jung -- 1967" | "book.epub" | "Antwort auf Hiob"    |
        | "Dune--Messiah"                                | "book.epub" | "Dune--Messiah"       |
        | "Untitled Document"                            | "book.epub" | "book"                |
        | "No title"                                     | "book.epub" | "book"                |
        | "Title"                                        | "book.epub" | "book"                |
        | "Document"                                     | "book.epub" | "book"                |
        | "The   Hobbit"                                 | "book.epub" | "The Hobbit"          |
        | "Unknown"                                      | "Hiob.epub" | "Hiob"                |
        | "We would like to dedicate this book to the memory of master teachers Khyentse Rinpoche, Dudjom Rinpoche and Lama Gompo Tseden" | "Dream Yoga.epub" | "Dream Yoga" |

    Scenario Outline: The title of a PDF source
      Given the source file is named <file>
      And a source PDF titled <metadata> by the author (null)
      When the source book is read
      Then the book title is <title>

      Examples:
        | metadata                     | file                                                | title                 |
        | "Untitled"                   | "Grof.pdf"                                          | "Grof"                |
        | " untitled "                 | "Grof.pdf"                                          | "Grof"                |
        | "Untitled-1"                 | "Grof.pdf"                                          | "Grof"                |
        | "Untitled 23"                | "Grof.pdf"                                          | "Grof"                |
        | (null)                       | "Grof.pdf"                                          | "Grof"                |
        | "Untitled"                   | "Untitled.pdf"                                      | "Untitled"            |
        | "Untitled"                   | "The Holotropic Mind -- Stanislaw Grof -- 2011.pdf" | "The Holotropic Mind" |
        | "Untitled -- Stanislaw Grof" | "Grof.pdf"                                          | "Grof"                |
        | "Untitled -- Stanislaw Grof" | "The Holotropic Mind -- Stanislaw Grof.pdf"         | "The Holotropic Mind" |
        | (null)                       | " -- .pdf"                                          | " -- "                |
        | "We would like to dedicate this book to the memory of master teachers Khyentse Rinpoche, Dudjom Rinpoche and Lama Gompo Tseden" | "Dream Yoga.pdf" | "Dream Yoga" |
        | "How Zen Became Zen: The Dispute over Enlightenment and the Formation of Chan Buddhism in Song-Dynasty China [Studies in East Asian Buddhism]" | "x.pdf" | "How Zen Became Zen: The Dispute over Enlightenment and the Formation of Chan Buddhism in Song-Dynasty China [Studies in East Asian Buddhism]" |
        | "We would like to dedicate this book to the memory of master teachers Khyentse Rinpoche, Dudjom Rinpoche and Lama Gompo Tseden -- Author" | "Dream Yoga.pdf" | "Dream Yoga" |
        | "The quick brown fox jumps over the lazy dogs while the old cat naps by the fire"  | "x.pdf" | "The quick brown fox jumps over the lazy dogs while the old cat naps by the fire" |
        | "The quick brown fox jumps over the lazy dogs while the old cat naps by the fires" | "x.pdf" | "x" |
        | "中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名：副标题" | "x.pdf" | "中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名中文书名：副标题" |
        | "Microsoft Word - Joe Hill - A szív alakú doboz" | "A szív alakú doboz -- Joe Hill.pdf" | "A szív alakú doboz" |
        | "microsoft word - Memo"      | "Memo.pdf"                                          | "Memo"                |
        | "Microsoft Word is a program" | "x.pdf"                                            | "Microsoft Word is a program" |
        | "Café Café Café Café Café Café Café Café Café Café Café Café Café Café" | "x.pdf" | "Café Café Café Café Café Café Café Café Café Café Café Café Café Café" |

    Scenario Outline: The title of a DOCX source
      Given a source DOCX titled <metadata> by the author (null)
      When the source book is read
      Then the book title is <title>

      Examples:
        | metadata     | title        |
        | "The Hobbit" | "The Hobbit" |
        | "Untitled"   | "book"       |

    Scenario: A DOCX without core properties has the file name as its title
      Given a source DOCX with the body "<w:p><w:r><w:t>x</w:t></w:r></w:p>"
      When the source book is read
      Then the book title is "book"

    Scenario: The title of a plain text source is its file name
      Given the source file is named "Hiob.txt"
      And a source TXT holding "Some text."
      When the source book is read
      Then the book title is "Hiob"

    Scenario Outline: The title of a Markdown source
      Given a source Markdown holding <text>
      When the source book is read
      Then the book title is <title>

      Examples:
        | text                          | title  |
        | "---\\ntitle: Dune\\n---\\nx"   | "Dune" |
        | "---\\ntitle: 'Dune'\\n---\\nx" | "Dune" |
        | "# Chapter 1\\nx"              | "book" |

  Rule: Reading.PlainTextParagraphs
    Plain text is split into paragraphs at blank lines; the lines of one paragraph are joined by a space and trimmed. A line holding only whitespace is blank. A text with no blank line at all has one paragraph per line. The whole file is one chapter.

    Scenario Outline: Plain text is split into paragraphs
      Given a source TXT holding <text>
      When the source book is read
      Then the paragraphs are <paragraphs>

      Examples:
        | text              | paragraphs    |
        | "a\\nb\\n\\nc"        | "a b", "c"    |
        | "a\\nb\\nc"          | "a", "b", "c" |
        | "a\r\\n\r\\nb"      | "a", "b"      |
        | "a\\n   \\nb"       | "a", "b"      |
        | "  a  \\n\\n\\n\\n b " | "a", "b"      |
        | "a\\nb\\n"          | "a", "b"      |
        | "a\rb\r\rc"         | "a b", "c"    |
        | "   "             | (none)        |

    Scenario: The whole file is one chapter
      Given a source TXT holding "a\n\nb"
      When the source book is read
      Then the chapters are "a\nb"

  Rule: Reading.SourceAuthors
    The source's authors: EPUB `dc:creator` entries, the PDF author, DOCX `dc:creator`, the Markdown front matter `author` (one name or a list). A plain text source names none.

    Scenario Outline: The author of a DOCX source
      Given a source DOCX titled "T" by the author <creator>
      When the source book is read
      Then the book authors are <authors>

      Examples:
        | creator   | authors   |
        | "Tolkien" | "Tolkien" |
        | (null)    | (none)    |

    Scenario: A plain text source names no author
      Given a source TXT holding "Some text."
      When the source book is read
      Then the book authors are (none)

    Scenario Outline: The authors in a Markdown front matter
      Given a source Markdown holding <text>
      When the source book is read
      Then the book authors are <authors>

      Examples:
        | text                                       | authors     |
        | "---\\nauthor: C. G. Jung\\n---\\nx"          | "C. G. Jung" |
        | "---\\nauthor:\\n  - A\\n  - B\\n---\\nx"        | "A", "B"    |
        | "---\\nauthor: "A, B"\\n---\\nx"             | "A, B"      |
        | "---\\ntitle: T\\n---\\nx"                     | (none)      |

  Rule: Reading.MarkdownParagraphs
    Markdown becomes plain paragraphs: emphasis, link, list and quote marks are dropped and their text kept; images, code blocks, thematic breaks, HTML tags and the front matter (a leading `---` block of YAML-like lines) are left out; a line break inside a paragraph becomes a space.

    Scenario Outline: Markdown is split into paragraphs
      Given a source Markdown holding <text>
      When the source book is read
      Then the paragraphs are <paragraphs>

      Examples:
        | text                          | paragraphs     |
        | "**bold** and _it_"           | "bold and it"  |
        | "see [docs](http://x)"        | "see docs"     |
        | "![cover](c.png)"             | (none)         |
        | "- one\\n- two"                | "one", "two"   |
        | "> quoted"                    | "quoted"       |
        | "a\\nb"                        | "a b"          |
        | "x <i>y</i>"                  | "x y"          |
        | "snake_case_name"             | "snake_case_name" |
        | "\*not bold\*"                | "*not bold*"   |
        | "use `x` &amp; y"             | "use x & y"    |
        | "```\\ncode\\n```"               | (none)         |
        | "<div>\\nz\\n</div>"             | (none)         |
        | "a\\n\\n---\\n\\nb"                | "a", "b"       |
        | "---\\ntitle: T\\n---\\nx"        | "x"            |
        | "---\\nintro\\n\\ntext\\n---\\nmore" | "intro", "text", "more" |

  Rule: Reading.DocxParagraphs
    Every DOCX body paragraph with text is a paragraph; its text runs are joined, tabs and line breaks become spaces. Table cells are read in document order. Deleted tracked changes are left out, inserted ones kept. Word's own table of contents is left out. Headers, footers and comments are not read; footnotes follow `Reading.Footnotes`.

    Scenario Outline: A DOCX body is split into paragraphs
      Given a source DOCX with the body <body>
      When the source book is read
      Then the paragraphs are <paragraphs>

      Examples:
        | body | paragraphs |
        | "<w:p><w:r><w:t>Hel</w:t></w:r><w:r><w:t>lo</w:t></w:r></w:p>" | "Hello" |
        | "<w:p><w:r><w:t>a</w:t><w:br/><w:t>b</w:t></w:r></w:p>" | "a b" |
        | "<w:p><w:r><w:t>a</w:t><w:tab/><w:t>b</w:t></w:r></w:p>" | "a b" |
        | "<w:p/>" | (none) |
        | "<w:p><w:del><w:r><w:delText>old</w:delText></w:r></w:del><w:ins><w:r><w:t>new</w:t></w:r></w:ins></w:p>" | "new" |
        | "<w:tbl><w:tr><w:tc><w:p><w:r><w:t>x</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>y</w:t></w:r></w:p></w:tc></w:tr></w:tbl>" | "x", "y" |
        | "<w:p><w:hyperlink><w:r><w:t>link</w:t></w:r></w:hyperlink><w:r><w:instrText>PAGE</w:instrText></w:r><w:fldSimple><w:r><w:t>7</w:t></w:r></w:fldSimple></w:p>" | "link7" |
        | "<w:sdt><w:sdtPr><w:docPartObj><w:docPartGallery w:val='Table of Contents'/></w:docPartObj></w:sdtPr><w:sdtContent><w:p><w:r><w:t>Contents</w:t></w:r></w:p></w:sdtContent></w:sdt><w:p><w:r><w:t>x</w:t></w:r></w:p>" | "x" |
        | "<w:sdt><w:sdtContent><w:p><w:r><w:t>kept</w:t></w:r></w:p></w:sdtContent></w:sdt>" | "kept" |
        | "<w:p><w:r><w:t>o</w:t></w:r><w:r><mc:AlternateContent><mc:Choice><w:txbxContent><w:p><w:r><w:t>box</w:t></w:r></w:p></w:txbxContent></mc:Choice><mc:Fallback><w:txbxContent><w:p><w:r><w:t>box</w:t></w:r></w:p></w:txbxContent></mc:Fallback></mc:AlternateContent></w:r></w:p>" | "o", "box" |

    Scenario: A paragraph of Word's table of contents is left out
      Given a source DOCX with the body "<w:p><w:pPr><w:pStyle w:val='TJ1'/></w:pPr><w:r><w:t>Chapter 1</w:t></w:r></w:p><w:p><w:r><w:t>x</w:t></w:r></w:p>"
      And a DOCX style "TJ1" named "toc 1"
      When the source book is read
      Then the paragraphs are "x"

  Rule: Reading.Footnotes
    A footnote or endnote reference in an EPUB, DOCX or Markdown source becomes the mark `[^n]` in its paragraph, numbered from 1 through the book in reading order. The note's text becomes one paragraph `[^n] text` at the end of the chapter that refers to it; a note of several paragraphs is joined by spaces, and its back link is dropped. A chapter left empty by moving its notes away is dropped.

    Scenario: A DOCX footnote becomes a mark and a note
      Given a source DOCX with the body "<w:p><w:r><w:t xml:space='preserve'>Jung </w:t></w:r><w:r><w:footnoteReference w:id='2'/></w:r><w:r><w:t xml:space='preserve'> wrote.</w:t></w:r></w:p>"
      And the DOCX footnotes "<w:footnote w:id='2'><w:p><w:r><w:t xml:space='preserve'>Letter.</w:t></w:r></w:p></w:footnote>"
      When the source book is read
      Then the paragraphs are "Jung[^1] wrote.", "[^1] Letter."

    Scenario: A DOCX endnote becomes a mark and a note
      Given a source DOCX with the body "<w:p><w:r><w:t xml:space='preserve'>x</w:t></w:r><w:r><w:endnoteReference w:id='1'/></w:r></w:p>"
      And the DOCX endnotes "<w:endnote w:id='1'><w:p><w:r><w:t xml:space='preserve'>End.</w:t></w:r></w:p></w:endnote>"
      When the source book is read
      Then the paragraphs are "x[^1]", "[^1] End."

    Scenario: The separator notes of Word are left out
      Given a source DOCX with the body "<w:p><w:r><w:t xml:space='preserve'>x</w:t></w:r></w:p>"
      And the DOCX footnotes "<w:footnote w:type='separator' w:id='-1'><w:p><w:r><w:t xml:space='preserve'>line</w:t></w:r></w:p></w:footnote><w:footnote w:type='continuationSeparator' w:id='0'><w:p><w:r><w:t xml:space='preserve'>line</w:t></w:r></w:p></w:footnote>"
      When the source book is read
      Then the paragraphs are "x"

    Scenario: A DOCX note no one refers to is dropped
      Given a source DOCX with the body "<w:p><w:r><w:t xml:space='preserve'>x</w:t></w:r></w:p>"
      And the DOCX footnotes "<w:footnote w:id='5'><w:p><w:r><w:t xml:space='preserve'>Lost.</w:t></w:r></w:p></w:footnote>"
      When the source book is read
      Then the paragraphs are "x"

    Scenario: A note of several paragraphs is joined
      Given a source DOCX with the body "<w:p><w:r><w:t xml:space='preserve'>x</w:t></w:r><w:r><w:footnoteReference w:id='1'/></w:r></w:p>"
      And the DOCX footnotes "<w:footnote w:id='1'><w:p><w:r><w:t xml:space='preserve'>A</w:t></w:r></w:p><w:p><w:r><w:t xml:space='preserve'>B</w:t></w:r></w:p></w:footnote>"
      When the source book is read
      Then the paragraphs are "x[^1]", "[^1] A B"

    Scenario: A note referred to twice gets two numbers
      Given a source DOCX with the body "<w:p><w:r><w:t xml:space='preserve'>x</w:t></w:r><w:r><w:footnoteReference w:id='1'/></w:r><w:r><w:t xml:space='preserve'> y</w:t></w:r><w:r><w:footnoteReference w:id='1'/></w:r></w:p>"
      And the DOCX footnotes "<w:footnote w:id='1'><w:p><w:r><w:t xml:space='preserve'>N</w:t></w:r></w:p></w:footnote>"
      When the source book is read
      Then the paragraphs are "x[^1] y[^2]", "[^1] N", "[^2] N"

    Scenario: The numbers run through the book and each note ends its chapter
      Given a source DOCX with the body "<w:p><w:pPr><w:pStyle w:val='H'/></w:pPr><w:r><w:t xml:space='preserve'>A</w:t></w:r><w:r><w:footnoteReference w:id='1'/></w:r></w:p><w:p><w:r><w:t xml:space='preserve'>x</w:t></w:r></w:p><w:p><w:pPr><w:pStyle w:val='H'/></w:pPr><w:r><w:t xml:space='preserve'>B</w:t></w:r></w:p><w:p><w:r><w:t xml:space='preserve'>y</w:t></w:r><w:r><w:footnoteReference w:id='2'/></w:r></w:p>"
      And the DOCX footnotes "<w:footnote w:id='1'><w:p><w:r><w:t xml:space='preserve'>one</w:t></w:r></w:p></w:footnote><w:footnote w:id='2'><w:p><w:r><w:t xml:space='preserve'>two</w:t></w:r></w:p></w:footnote>"
      And a DOCX style "H" named "heading 1"
      When the source book is read
      Then the chapters are "A[^1]\nx\n[^1] one", "B\ny[^2]\n[^2] two"
      And the table of contents is:
        | label | level | chapter | paragraph |
        | "A"   | 1     | 1       | 1         |
        | "B"   | 1     | 2       | 1         |

    Scenario: A Markdown footnote becomes a mark and a note
      Given a source Markdown holding "x[^a]\n\n[^a]: Note."
      When the source book is read
      Then the paragraphs are "x[^1]", "[^1] Note."

    Scenario: An EPUB noteref and footnote become a mark and a note
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<p>Jung<a epub:type='noteref' href='#n1'>1</a> wrote.</p><aside epub:type='footnote' id='n1'><p>Letter.</p></aside>" |
      When the source book is read
      Then the paragraphs are "Jung[^1] wrote.", "[^1] Letter."

    Scenario: A note in a notes file moves to the referring chapter
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<p>Jung<sup><a href='notes.xhtml#n1'>1</a></sup> wrote.</p>" |
        | "notes.xhtml" | "<p id='n1'><a href='c1.xhtml'>1</a>. Letter.</p>" |
      When the source book is read
      Then the chapters are "Jung[^1] wrote.\n[^1] Letter."

    Scenario: The heading of a notes file stays as a chapter
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<p>Jung<sup><a href='notes.xhtml#n1'>1</a></sup> wrote.</p>" |
        | "notes.xhtml" | "<h1>Notes</h1><p id='n1'><a href='c1.xhtml'>1</a>. Letter.</p>" |
      When the source book is read
      Then the chapters are "Jung[^1] wrote.\n[^1] Letter.", "Notes"

    Scenario: A page with named entities keeps its notes
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<p>Jung<a role='doc-noteref' href='#n1'>*</a>&nbsp;wrote.</p><aside epub:type='footnote' id='n1'><p>Letter.</p></aside>" |
      When the source book is read
      Then the paragraphs are "Jung[^1] wrote.", "[^1] Letter."

    Scenario: An EPUB note referred to twice gets two numbers
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<p>x<a epub:type='noteref' href='#n1'>1</a> y<a epub:type='noteref' href='#n1'>1</a></p><aside epub:type='footnote' id='n1'><p>N</p></aside>" |
      When the source book is read
      Then the paragraphs are "x[^1] y[^2]", "[^1] N", "[^2] N"

    Scenario: An EPUB note no one refers to stays in place
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<p>x</p><aside epub:type='footnote' id='n1'><p>Alone.</p></aside><p>y</p>" |
      When the source book is read
      Then the paragraphs are "x", "Alone.", "y"

    Scenario: A numbered link that is not raised is no note
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<p>see <a href='#t'>2</a></p><p id='t'>Two.</p>" |
      When the source book is read
      Then the paragraphs are "see 2", "Two."

  Rule: Reading.HeadingChapters
    In a DOCX or Markdown source the top-most heading level the document uses starts a new chapter; the heading's text stays the chapter's first paragraph. Text before the first such heading is a chapter of its own. A document without headings is one chapter. A DOCX heading is known by its style's built-in name or outline level (own, or inherited from the style it is based on) or by an outline level on the paragraph itself, not by its style ID.

    Scenario Outline: Markdown headings start chapters
      Given a source Markdown holding <text>
      When the source book is read
      Then the chapters are <chapters>

      Examples:
        | text                      | chapters            |
        | "# A\\nx\\n# B\\ny"           | "A\\nx", "B\\ny"       |
        | "## A\\nx\\n## B\\ny"         | "A\\nx", "B\\ny"       |
        | "# A\\n## A1\\nx\\n# B"        | "A\\nA1\\nx", "B"      |
        | "intro\\n# A\\nx"            | "intro", "A\\nx"      |
        | "x\\n\\ny"                    | "x\\ny"               |
        | "Title\\n=====\\nx"           | "Title\\nx"           |
        | "x\\n\\n> # Quoted\\n\\ny"      | "x\\nQuoted\\ny"        |

    Scenario: A localized heading style starts a chapter
      Given a source DOCX with the body "<w:p><w:pPr><w:pStyle w:val='Cmsor1'/></w:pPr><w:r><w:t>A</w:t></w:r></w:p><w:p><w:r><w:t>x</w:t></w:r></w:p><w:p><w:pPr><w:pStyle w:val='Cmsor1'/></w:pPr><w:r><w:t>B</w:t></w:r></w:p><w:p><w:r><w:t>y</w:t></w:r></w:p>"
      And a DOCX style "Cmsor1" named "heading 1"
      When the source book is read
      Then the chapters are "A\nx", "B\ny"
      And the table of contents is:
        | label | level | chapter | paragraph |
        | "A"   | 1     | 1       | 1         |
        | "B"   | 1     | 2       | 1         |

    Scenario: A style with an outline level starts a chapter
      Given a source DOCX with the body "<w:p><w:pPr><w:pStyle w:val='Mine'/></w:pPr><w:r><w:t>A</w:t></w:r></w:p><w:p><w:r><w:t>x</w:t></w:r></w:p><w:p><w:pPr><w:pStyle w:val='Mine'/></w:pPr><w:r><w:t>B</w:t></w:r></w:p><w:p><w:r><w:t>y</w:t></w:r></w:p>"
      And a DOCX style "Mine" with outline level 0
      When the source book is read
      Then the chapters are "A\nx", "B\ny"

    Scenario: A style based on a heading style starts a chapter
      Given a source DOCX with the body "<w:p><w:pPr><w:pStyle w:val='Chapter'/></w:pPr><w:r><w:t>A</w:t></w:r></w:p><w:p><w:r><w:t>x</w:t></w:r></w:p><w:p><w:pPr><w:pStyle w:val='Chapter'/></w:pPr><w:r><w:t>B</w:t></w:r></w:p><w:p><w:r><w:t>y</w:t></w:r></w:p>"
      And a DOCX style "Heading1" named "heading 1"
      And a DOCX style "Chapter" based on "Heading1"
      When the source book is read
      Then the chapters are "A\nx", "B\ny"

    Scenario: A chain of styles based on a heading style starts a chapter
      Given a source DOCX with the body "<w:p><w:pPr><w:pStyle w:val='Deep'/></w:pPr><w:r><w:t>A</w:t></w:r></w:p><w:p><w:r><w:t>x</w:t></w:r></w:p><w:p><w:pPr><w:pStyle w:val='Deep'/></w:pPr><w:r><w:t>B</w:t></w:r></w:p><w:p><w:r><w:t>y</w:t></w:r></w:p>"
      And a DOCX style "Heading1" named "heading 1"
      And a DOCX style "Chapter" based on "Heading1"
      And a DOCX style "Deep" based on "Chapter"
      When the source book is read
      Then the chapters are "A\nx", "B\ny"

    Scenario: Styles based on each other in a circle are not headings
      Given a source DOCX with the body "<w:p><w:pPr><w:pStyle w:val='One'/></w:pPr><w:r><w:t>A</w:t></w:r></w:p><w:p><w:r><w:t>x</w:t></w:r></w:p><w:p><w:pPr><w:pStyle w:val='One'/></w:pPr><w:r><w:t>B</w:t></w:r></w:p><w:p><w:r><w:t>y</w:t></w:r></w:p>"
      And a DOCX style "One" based on "Two"
      And a DOCX style "Two" based on "One"
      When the source book is read
      Then the chapters are "A\nx\nB\ny"

    Scenario: An outline level on the paragraph itself starts a chapter
      Given a source DOCX with the body "<w:p><w:pPr><w:outlineLvl w:val='0'/></w:pPr><w:r><w:t>A</w:t></w:r></w:p><w:p><w:r><w:t>x</w:t></w:r></w:p><w:p><w:pPr><w:outlineLvl w:val='0'/></w:pPr><w:r><w:t>B</w:t></w:r></w:p><w:p><w:r><w:t>y</w:t></w:r></w:p>"
      When the source book is read
      Then the chapters are "A\nx", "B\ny"

    Scenario: The Title style is not a heading
      Given a source DOCX with the body "<w:p><w:pPr><w:pStyle w:val='Cim'/></w:pPr><w:r><w:t>A</w:t></w:r></w:p><w:p><w:r><w:t>x</w:t></w:r></w:p><w:p><w:pPr><w:pStyle w:val='Cim'/></w:pPr><w:r><w:t>B</w:t></w:r></w:p><w:p><w:r><w:t>y</w:t></w:r></w:p>"
      And a DOCX style "Cim" named "Title"
      When the source book is read
      Then the chapters are "A\nx\nB\ny"

  Rule: Reading.Toc
    The source's table of contents: EPUB `nav`, else `toc.ncx`; every DOCX and Markdown heading; PDF bookmarks, or the PDF's headings when it has no bookmarks. Each entry has a label, a level and a target paragraph. A link into a file targets the paragraph holding that id (an id around several paragraphs: the first; an id between paragraphs: the next), a link to a file its first paragraph. An entry whose target is not in the book is dropped, its children kept one level up. A plain text source has none.

    Scenario: Every Markdown heading is an entry
      Given a source Markdown holding "# A\nx\n## B\ny"
      When the source book is read
      Then the table of contents is:
        | label | level | chapter | paragraph |
        | "A"   | 1     | 1       | 1         |
        | "B"   | 2     | 1       | 3         |

    Scenario: An empty heading does not shift the targets
      Given a source Markdown holding "#\n\n# A\n![i](i.png)\n\n## B"
      When the source book is read
      Then the table of contents is:
        | label | level | chapter | paragraph |
        | "A"   | 1     | 1       | 1         |
        | "B"   | 2     | 1       | 2         |

    Scenario: Without bookmarks the headings of a PDF are the entries
      Given a source PDF with the lines:
        | page | line                | size |
        | 1    | "Part One"          | 22   |
        | 1    | "Chapter A"         | 16   |
        | 1    | "Body of page one." | 12   |
        | 2    | "Part Two"          | 22   |
        | 2    | "Chapter B"         | 16   |
        | 2    | "Body of page two." | 12   |
      When the source book is read
      Then the table of contents is:
        | label       | level | chapter | paragraph |
        | "Part One"  | 1     | 1       | 1         |
        | "Chapter A" | 2     | 1       | 2         |
        | "Part Two"  | 1     | 2       | 1         |
        | "Chapter B" | 2     | 2       | 2         |

    Scenario: The bookmarks of a PDF win over its headings
      Given a source PDF with the lines:
        | page | line                | size |
        | 1    | "Chapter One"       | 18   |
        | 1    | "Body of page one." | 12   |
        | 2    | "Chapter Two"       | 18   |
        | 2    | "Body of page two." | 12   |
      And the PDF bookmarks:
        | title    | page | level |
        | "Second" | 2    | 1     |
      When the source book is read
      Then the chapters are "Chapter One\nBody of page one.", "Chapter Two\nBody of page two."
      And the table of contents is:
        | label    | level | chapter | paragraph |
        | "Second" | 1     | 2       | 1         |

    Scenario: A plain text source has no table of contents
      Given a source TXT holding "a\n\nb"
      When the source book is read
      Then the table of contents is empty

    Scenario: The nav gives the entries with their hierarchy
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<h1>Part I</h1>" |
        | "c2.xhtml" | "<h2>Ch 1</h2><p>b</p><p id='s2'>c</p>" |
      And the EPUB nav list "<li><a href='c1.xhtml'>Part I</a><ol><li><a href='c2.xhtml'>Ch 1</a></li></ol></li>"
      When the source book is read
      Then the table of contents is:
        | label | level | chapter | paragraph |
        | "Part I" | 1 | 1 | 1 |
        | "Ch 1" | 2 | 2 | 1 |

    Scenario: A link into a file targets the paragraph holding the id
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<h1>Part I</h1>" |
        | "c2.xhtml" | "<h2>Ch 1</h2><p>b</p><p id='s2'>c</p>" |
      And the EPUB nav list "<li><a href='c2.xhtml#s2'>S</a></li>"
      When the source book is read
      Then the table of contents is:
        | label | level | chapter | paragraph |
        | "S" | 1 | 2 | 3 |

    Scenario: An id inside a paragraph targets that paragraph
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<p>a</p>" |
        | "c2.xhtml" | "<p>a</p><p>b</p><p>c <span id='s2'>x</span></p>" |
      And the EPUB nav list "<li><a href='c2.xhtml#s2'>S</a></li>"
      When the source book is read
      Then the table of contents is:
        | label | level | chapter | paragraph |
        | "S" | 1 | 2 | 3 |

    Scenario: An id around several paragraphs targets the first
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<p>a</p>" |
        | "c2.xhtml" | "<section id='ch2'><p>b</p><p>c</p><p>d</p></section>" |
      And the EPUB nav list "<li><a href='c2.xhtml#ch2'>C</a></li>"
      When the source book is read
      Then the table of contents is:
        | label | level | chapter | paragraph |
        | "C" | 1 | 2 | 1 |

    Scenario: An id between paragraphs targets the next
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<p>a</p>" |
        | "c2.xhtml" | "<p>b</p><p>c</p><a id='pg12'/><p>d</p>" |
      And the EPUB nav list "<li><a href='c2.xhtml#pg12'>P</a></li>"
      When the source book is read
      Then the table of contents is:
        | label | level | chapter | paragraph |
        | "P" | 1 | 2 | 3 |

    Scenario: Without a nav the NCX gives the entries
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<h1>Part I</h1>" |
        | "c2.xhtml" | "<h2>Ch 1</h2><p>b</p><p id='s2'>c</p>" |
      And the EPUB NCX map "<navPoint><navLabel><text>One</text></navLabel><content src='c1.xhtml'/><navPoint><navLabel><text>Two</text></navLabel><content src='c2.xhtml#s2'/></navPoint></navPoint>"
      When the source book is read
      Then the table of contents is:
        | label | level | chapter | paragraph |
        | "One" | 1 | 1 | 1 |
        | "Two" | 2 | 2 | 3 |

    Scenario: An entry without a target in the book gives its place to its children
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<h1>Part I</h1>" |
        | "c2.xhtml" | "<h2>Ch 1</h2><p>b</p><p id='s2'>c</p>" |
      And the EPUB nav list "<li><a href='gone.xhtml'>Gone</a><ol><li><a href='c2.xhtml'>Ch 1</a></li></ol></li>"
      When the source book is read
      Then the table of contents is:
        | label | level | chapter | paragraph |
        | "Ch 1" | 1 | 2 | 1 |

    Scenario: An entry on a moved note is dropped
      Given an EPUB source with the pages:
        | file | body |
        | "c1.xhtml" | "<p>a<a epub:type='noteref' href='#n1'>1</a></p><aside epub:type='footnote' id='n1'><p>N</p></aside>" |
      And the EPUB nav list "<li><a href='c1.xhtml'>A</a></li><li><a href='c1.xhtml#n1'>N</a></li>"
      When the source book is read
      Then the table of contents is:
        | label | level | chapter | paragraph |
        | "A" | 1 | 1 | 1 |

    Scenario: A PDF bookmark targets the first paragraph of its page
      Given a source PDF with the pages:
        | text     |
        | "One."   |
        | "Two."   |
        | "Three." |
        | "Four."  |
        | "Five."  |
      And the PDF bookmarks:
        | title | page | level |
        | "A"   | 1    | 1     |
        | "B"   | 5    | 2     |
      When the source book is read with 1 page per chapter
      Then the table of contents is:
        | label | level | chapter | paragraph |
        | "A"   | 1     | 1       | 1         |
        | "B"   | 2     | 5       | 1         |

    Scenario: A bookmark on a page without text targets the next paragraph
      Given a source PDF with the pages:
        | text   |
        | "One." |
        | ""     |
        | "Two." |
        | ""     |
      And the PDF bookmarks:
        | title  | page | level |
        | "Part" | 2    | 1     |
        | "End"  | 4    | 1     |
      When the source book is read with 15 pages per chapter
      Then the table of contents is:
        | label  | level | chapter | paragraph |
        | "Part" | 1     | 1       | 2         |

    Scenario: A bookmark on a page that only continues a paragraph targets the next one
      Given a source PDF with the pages:
        | text    |
        | "Runs"  |
        | "on."   |
        | "Next." |
      And the PDF bookmarks:
        | title  | page | level |
        | "Part" | 2    | 1     |
      When the source book is read with 15 pages per chapter
      Then the table of contents is:
        | label  | level | chapter | paragraph |
        | "Part" | 1     | 1       | 2         |
