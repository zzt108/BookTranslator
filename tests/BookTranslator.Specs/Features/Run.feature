Feature: Run

  Rule: Run.SettingsDrift
    A run is not resumed with settings that would change the translation without telling the user; resetting a run moves its chunks to the archive. A book's chunk layout is part of the run's settings; a run file written before books had one counts as unchanged. A PDF book's run records the version of the PDF reader; a run from before that was read by the first version. A run read by another version is reported, and its chunks are left alone until the run is reset.

    Scenario: A changed glossary is reported
      Given a run was started with these settings
      When the glossary changes
      And the settings are compared
      Then the changed settings are "GlossarySha256"

    Scenario: A changed temperature is reported
      Given a run was started with these settings
      When the temperature changes to 0.5
      And the settings are compared
      Then the changed settings are "Temperature"

    Scenario: GPU placement does not matter
      Given a run was started with these settings
      When the CPU MoE layers change to 30
      And the settings are compared
      Then the changed settings are (none)

    Scenario: Without a run there is no drift
      When the glossary changes
      And the settings are compared
      Then the changed settings are (none)

    Scenario: Restoring brings back the settings of the run
      Given a run was started with these settings
      When the glossary changes
      And the previous settings are restored
      And the settings are compared
      Then the changed settings are (none)
      And everything could be restored

    Scenario: A drifted run is refused before the first request
      Given a run was started with these settings
      And a book of 2 chunks
      When the temperature changes to 0.5
      And the book is translated
      Then the run is refused because "Temperature" changed
      And the model was asked 0 times

    Scenario: Restoring picks the profile the run used
      Given a run was started with these settings
      And the project switches to a profile with temperature 0.5
      When the previous settings are restored
      Then the project uses a profile with temperature 0.3
      And everything could be restored

    Scenario: A restore without a matching profile says so
      Given a run was started with these settings
      When the temperature changes to 0.5
      And the previous settings are restored
      Then the restore reports "No profile uses model.gguf with temperature 0.3 any more."

    Scenario: A book's run from before the source layout has no drift
      Given a run was started with these settings
      And the run file was written before the source layout was recorded
      When the settings are compared
      Then the changed settings are (none)

    Scenario: A book run with another source layout is reported and its chunks are left alone
      Given a book of 2 chunks
      And the run was started with another source layout
      When the settings are compared
      Then the changed settings are "SourceLayout"
      And rebuilding the output is refused with "reset the run"
      And saving an edit of chunk 1 is refused with "reset the run"

    Scenario: A book run from before the source layout restores without a message
      Given a book of 2 chunks
      And a run was started with these settings
      And the run file was written before the source layout was recorded
      When the previous settings are restored
      Then everything could be restored

    Scenario: A PDF run read by the first PDF reader is reported
      Given a source PDF with the pages:
        | text   |
        | "One." |
      And a run was started with these settings
      And the run was read by the first PDF reader
      When the settings are compared
      Then the changed settings are "PdfReader"

    Scenario: A PDF run of another reader is left alone until it is reset
      Given a source PDF with the pages:
        | text   |
        | "One." |
      And a run was started with these settings
      And the run was read by the first PDF reader
      Then rebuilding the output is refused with "reset the run"
      And saving an edit of chunk 1 is refused with "reset the run"
      When the run is reset at "2026-12-13T10:00:00"
      Then rebuilding the output is not refused

    Scenario: A restore of a run read by the first PDF reader says so once
      Given a source PDF with the pages:
        | text   |
        | "One." |
      And a run was started with these settings
      And the run was read by the first PDF reader
      When the previous settings are restored
      Then the restore reports "The chunks of the source changed (new app version); reset the run."

    Scenario: A PDF run with another layout and reader reports both
      Given a source PDF with the pages:
        | text   |
        | "One." |
      And the run was started with another source layout
      And the run was read by the first PDF reader
      When the settings are compared
      Then the changed settings are "SourceLayout", "PdfReader"

    Scenario: A run of a book that is not a PDF never reports the PDF reader
      Given a source EPUB titled "T" by the authors (none)
      And a run was started with these settings
      And the run was read by the first PDF reader
      When the settings are compared
      Then the changed settings are (none)

    Scenario: A missing book file is no drift
      Given the run was started with another source layout
      When the settings are compared
      Then the changed settings are (none)

    Scenario: A changed batch plan of a string table is refused until reset
      Given a string table project with the texts "Alpha"
      And a run was started with these settings
      And a string table project with the texts "Beta"
      When the settings are compared
      Then the changed settings are "SourceLayout"
      And rebuilding the output is refused with "reset the run"
      When the book is translated
      Then the run is refused because "SourceLayout" changed
      And the model was asked 0 times
      When the run is reset at "2026-12-09T10:00:00"
      Then rebuilding the output is not refused

    Scenario: A restore that cannot bring back the batches says so
      Given a string table project with the texts "Alpha"
      And a run was started with these settings
      And a string table project with the texts "Beta"
      When the previous settings are restored
      Then the restore reports "The chunks of the source changed (new app version); reset the run."

    Scenario: Restoring the chunk size brings back the batches
      Given a string table project with the texts "Alpha", "Beta"
      And a run was started with these settings
      And a chunk holds at most 1 word
      When the previous settings are restored
      And the settings are compared
      Then the changed settings are (none)
      And everything could be restored

    Scenario: A changed batch plan refuses a Review edit
      Given a string table project with the texts "Alpha"
      When the book is translated
      Given a string table project with the texts "Beta"
      When batch 1 is edited to "[1] x"
      Then the edit is refused with "reset the run"
      And batch 1 is stored as "[1] hu Alpha"

    Scenario: A changed batch plan refuses translating a batch again
      Given a string table project with the texts "Alpha"
      When the book is translated
      Given a string table project with the texts "Beta"
      When batch 1 is translated again
      Then translating again is refused with "reset the run"
      And the model was asked 1 time
      And batch 1 is stored as "[1] hu Alpha"

    Scenario: A reset moves the chunks to the archive
      Given a run was started with these settings
      And a chunk file "0001_0001.txt" exists
      When the run is reset at "2026-12-05T21:30:00"
      Then the file "archive/20261205-213000/chunks/0001_0001.txt" exists in the project
      And the file "archive/20261205-213000/run.json" exists in the project
      And the project has no chunks and no run manifest

  Rule: Run.Resume
    A run translates the chunks that are not there yet and those that kept their source text; half-written files are removed; the output is written even when nothing was left to translate.

    Scenario: Existing chunks are not translated again
      Given a book of 5 chunks
      And the chunks "1", "2" are already translated
      When the book is translated
      Then the model was asked for the chunks "3", "4", "5"
      And the output is written

    Scenario: A half-written chunk is translated again
      Given a book of 5 chunks
      And the chunks "1", "2" are already translated
      And a half-written file for chunk 2
      When the book is translated
      Then there is no half-written file for chunk 2
      And the model was asked for the chunks "3", "4", "5"

    Scenario: A complete book only rebuilds the output
      Given a book of 5 chunks
      And the chunks "1", "2", "3", "4", "5" are already translated
      When the book is translated
      Then the model was asked 0 times
      And the output is written

    Scenario: A chunk that kept its source text is asked again
      Given a book of 3 chunks
      And a run was started with these settings
      And the chunks "1", "3" are already translated
      And chunk 2 kept its source text
      When the book is translated
      Then the model was asked for the chunks "2"
      And chunk 2 is stored as "T1"
      And the run summary is "3/3 chunks"
      And the run does not need the model

    Scenario: Only the kept and the missing chunks are asked
      Given a book of 4 chunks
      And a run was started with these settings
      And the chunks "1", "3" are already translated
      And chunk 2 kept its source text
      When the book is translated
      Then the model was asked for the chunks "2", "4"

    Scenario: A kept chunk alone needs the model
      Given a book of 2 chunks
      And a run was started with these settings
      And the chunks "1" are already translated
      And chunk 2 kept its source text
      Then the run needs the model

    Scenario: A source text saved on Review is accepted and not asked again
      Given a book of 2 chunks
      And a run was started with these settings
      And the chunks "1" are already translated
      And chunk 2 kept its source text
      When chunk 2 is edited to "Source 2."
      Then the run does not need the model

  Rule: Run.TrialLimit
    A trial translates the first chunks of the book into a folder of its own, per profile.

    Scenario: A trial stops at its limit
      Given a book of 10 chunks
      When a trial of 3 chunks is run
      Then the trial folder holds 3 chunks and no output is written
      And the run summary is "trial 3/10"

    Scenario: A trial counts the chunks it already has
      Given a book of 10 chunks
      And the trial chunks "1", "2" are already translated
      When a trial of 3 chunks is run
      Then the model was asked 1 time

    Scenario: A trial run again from scratch works in a folder that cannot be removed
      Given a book of 10 chunks
      And the trial chunks "1", "2" are already translated
      And the trial folder is read-only
      When the trial of 2 chunks is run again from scratch
      Then the model was asked for the chunks "1", "2"

    Scenario: Trial progress counts the chunks of the trial, not of the book
      Given a book of 10 chunks
      When a trial of 3 chunks is run
      Then the reported progress is "0/3", "1/3", "2/3", "3/3"

  Rule: Run.RemainingTime
    The remaining time and the finish time of a run are estimated from the time the model calls took per word so far;
    the time before the first request, such as the model load or the title proposal, is not counted. A repair
    estimates from the time per asked line. Nothing is estimated before the first chunk is done.

    Scenario: The remaining time follows the words that are left
      Given a book with chunks of "10", "100" words
      And every request takes 10 seconds
      When a trial of 2 chunks is run
      Then the remaining time after chunk 1 is 100 seconds
      And the finish time after chunk 1 is 100 seconds after the chunk was done

    Scenario: The title proposal does not count
      Given a book with chunks of "10", "10" words
      And the project has no translated title
      And the model translates the title as "Könyv"
      And the title proposal takes 50 seconds
      And every request takes 10 seconds
      When the book is translated
      Then the remaining time after chunk 1 is 10 seconds

    Scenario: A chunk that kept its source text counts in the remaining time
      Given a book with chunks of "10", "100" words
      And a run was started with these settings
      And chunk 2 kept its source text
      And every request takes 10 seconds
      When the book is translated
      Then the remaining time after chunk 1 is 100 seconds

    Scenario: A repair estimates from the asked lines
      Given a string table project with the texts "Das ist ein Test.", "Das ist auch ein Test."
      And a chunk holds at most 1 word
      And every request takes 10 seconds
      When the book is translated
      And batch 1 is edited to "[1] Das ist ein Test."
      And batch 2 is edited to "[1] Das ist auch ein Test."
      And the open lines are translated again
      Then the remaining time after chunk 1 is 10 seconds
      And the finish time after chunk 1 is 10 seconds after the chunk was done

    Scenario: Nothing is estimated before the first chunk is done
      Given a book of 3 chunks
      When the book is translated
      Then the report after chunk 0 has no remaining time and no finish time

    Scenario: A chunk already on disk gives no estimate
      Given a book of 3 chunks
      And the chunks "1" are already translated
      And every request takes 10 seconds
      When the book is translated
      Then the report after chunk 1 has no remaining time and no finish time

  Rule: Run.ScheduledStart
    A run set for a time of day starts at the next occurrence of that time; the current minute starts now.

    Scenario Outline: The next occurrence is chosen
      Given the time zone is "Europe/Budapest"
      When a start at <at> is scheduled at <now>
      Then the run starts on <start>

      Examples:
        | at      | now                | start                     |
        | "23:00" | "2026-12-05 21:30" | "2026-12-05 23:00 +01:00" |
        | "23:00" | "2026-12-05 23:30" | "2026-12-06 23:00 +01:00" |
        | "23:00" | "2026-12-05 23:00" | "2026-12-05 23:00 +01:00" |
        | "23:00" | "2027-03-27 23:30" | "2027-03-28 23:00 +02:00" |

  Rule: Run.RetryLog
    Every retry and every switch to asking strings one by one is reported with the chunk and the reason; the run's retry count counts only the retries.

    Scenario: A retry is reported with its chunk and reason
      Given a book of 1 chunks
      And the next 1 request fails with the HTTP error "first"
      When the book is translated
      Then the notes are "0001_0001: retry 1 (first)"
      And the run counts 1 retry

    Scenario: A retry of the title request is reported with the chunk it comes before
      Given a book of 1 chunks
      And the project has no translated title
      And the title request fails once with "connection lost"
      And the model translates the title as "A hobbit"
      When the book is translated
      Then the notes are "0001_0001: retry 1 (connection lost)"
      And the run counts 1 retry

    Scenario: Broken numbering is reported for each try and for the switch
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 3 times with the lines "[1] x"
      When the book is translated
      Then the notes are "0001_0001: retry 1 (missing 2)", "0001_0001: retry 2 (missing 2)", "0001_0001: asking 2 strings one by one (missing 2)"
      And the model was asked 5 times
      And the run counts 2 retries

    Scenario: A cut-off batch is reported but counts no retry
      Given a string table project with the texts "Alpha", "Beta"
      And the next 1 response is cut off
      When the book is translated
      Then the notes are "0001_0001: asking 2 strings one by one (The model's answer was cut off at the length limit.)"
      And the run counts 0 retries

    Scenario: A string with differing tokens is reported but counts no retry
      Given a string table project with the texts "~1~ Alpha", "Beta"
      And the model then answers 1 time with the lines "[1] x\n[2] y"
      When the book is translated
      Then the notes are "0001_0001: asking 1 string one by one (structural tokens differ)"
      And the run counts 0 retries

    Scenario: Translating a batch again reports its retries too
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 3 times with the lines "[1] x"
      When batch 1 is translated again
      Then the notes are "0001_0001: retry 1 (missing 2)", "0001_0001: retry 2 (missing 2)", "0001_0001: asking 2 strings one by one (missing 2)"

  Rule: Run.BadAnswer
    A book chunk without a usable answer after three tries keeps its source text with a warning, and the run goes on; its summary counts such chunks. Three such chunks in a row fail the job. A failure of the model server still fails the job. Translating one chunk again never replaces its translation with the source.

    Scenario: A chunk cut off three times keeps its source text
      Given a book of 3 chunks
      And the first model response is "A"
      And the model's answer is cut off
      And the model's answer is cut off
      And the model's answer is cut off
      When the book is translated
      Then chunk 2 is stored as "Source 2."
      And the run warns "Not translated, the source text is kept: The model's answer was cut off at the length limit." for chunk 2
      And the model was asked 5 times
      And the run summary is "3/3 chunks, 1 not translated"
      And the output is written

    Scenario: A kept chunk is reported in the notes
      Given a book of 1 chunks
      And the model's answer is cut off 3 times
      When the book is translated
      Then the notes are "0001_0001: retry 1 (The model's answer was cut off at the length limit.)", "0001_0001: retry 2 (The model's answer was cut off at the length limit.)", "0001_0001: not translated, the source text is kept (The model's answer was cut off at the length limit.)"

    Scenario: A chunk answered empty three times keeps its source text
      Given a book of 3 chunks
      And the first model response is "A"
      And the model answers ""
      And the model answers ""
      And the model answers ""
      When the book is translated
      Then chunk 2 is stored as "Source 2."
      And the run warns "Not translated, the source text is kept: The model returned an empty response." for chunk 2
      And the run summary is "3/3 chunks, 1 not translated"

    Scenario: A trial keeps the source text too
      Given a book of 2 chunks
      And the first model response is "A"
      And the model's answer is cut off
      And the model's answer is cut off
      And the model's answer is cut off
      When a trial of 2 chunks is run
      Then the run summary is "trial 2/2, 1 not translated"

    Scenario: A failure of the model server still fails the job
      Given a book of 2 chunks
      And the model fails with "down"
      And the model fails with "down"
      And the model fails with "down"
      When the book is translated and the run fails
      Then the run failed with "down"

    Scenario: Translating again never replaces a translation with the source
      Given a book of 2 chunks
      And the first model response is "A\n\nB"
      When the book is translated
      Given the model's answer is cut off
      And the model's answer is cut off
      And the model's answer is cut off
      When chunk 1 is translated again and it fails
      Then the run failed with "cut off"
      And chunk 1 is stored as "A\n\nB"
      And the run warns "Paragraph count 2/1" for chunk 1

    Scenario: Three chunks in a row without an answer fail the job
      Given a book of 5 chunks
      And the first model response is "A"
      And the model's answer is cut off 9 times
      When the book is translated and the run fails
      Then the run failed with "3 chunks in a row got no usable answer. The model's answer was cut off at the length limit. Finished chunks are kept. Add the book to the queue again"
      And the chunk folder holds 3 chunks and no output is written

    Scenario: A trial with three chunks in a row without an answer suggests another profile
      Given a book of 3 chunks
      And the model's answer is cut off 9 times
      When a trial of 3 chunks is run and fails
      Then the run failed with "Try another profile"

    Scenario: A usable answer starts the count again
      Given a book of 5 chunks
      And the model's answer is cut off 6 times
      And the model answers "Good."
      And the model's answer is cut off 6 times
      When the book is translated
      Then the run summary is "5/5 chunks, 4 not translated"
      And the output is written

    Scenario: A chunk already on disk does not start the count again
      Given a book of 4 chunks
      And the chunks "3" are already translated
      And the model's answer is cut off 9 times
      When the book is translated and the run fails
      Then the run failed with "3 chunks in a row"
      And the model was asked 9 times

    Scenario: Chunks asked again do not count towards the three in a row
      Given a book of 3 chunks
      And a run was started with these settings
      And chunk 1 kept its source text
      And chunk 2 kept its source text
      And the model's answer is cut off 9 times
      When the book is translated
      Then the run summary is "3/3 chunks, 3 not translated"
      And the output is written
