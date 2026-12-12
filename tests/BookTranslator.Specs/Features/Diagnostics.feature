Feature: Diagnostics

  Rule: Diagnostics.RejectedAnswerFile
    A rejected answer is saved as one file named after its project, chunk, time and attempt, holding a header, what was asked and the answer as it came; files older than 14 days are deleted at start, and a failed save never stops a run.

    Background:
      Given a rejected answer of chunk 1 batch 1226 attempt 1 with the reason "missing 2", asked "[1] Alpha\n[2] Beta" and answered "<think>x</think>\n[1] x"

    Scenario Outline: The file is named after project, chunk, time and attempt
      When the rejected answer file of <project> is named at "2026-12-10 17:50:57.123", <run>
      Then the file is named <name>

      Examples:
        | project              | run           | name                                                       |
        | "german-translation" | in a full run | "german-translation-0001_1226-20261210-175057123-a1.txt"       |
        | "german-translation" | in a trial    | "german-translation-trial-0001_1226-20261210-175057123-a1.txt" |

    Scenario: The file holds a header, what was asked and the answer as it came
      When the rejected answer of "german-translation" is saved at "2026-12-10 17:50:57.123"
      Then the saved file holds "project: german-translation\ntrial: no\nchunk: 0001_1226\nattempt: 1 of 3\nreason: missing 2\ntime: 2026-12-10 17:50:57\n----- asked -----\n[1] Alpha\n[2] Beta\n----- answer -----\n<think>x</think>\n[1] x"

    Scenario: A rejected answer of a job is saved in the rejected answers folder
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 1 time with the lines "[1] x"
      When "book" is queued
      Then the full run of "book" succeeds and its entry is done
      And the rejected answers folder holds "book-0001_0001-20261207-120000000-a1.txt"

    Scenario: A save that fails returns no file name
      Given the rejected answers folder is a file
      When the rejected answer of "german-translation" is saved at "2026-12-10 17:50:57.123"
      Then no file name is returned

    Scenario: A save that fails does not stop a run
      Given a string table project with the texts "Alpha", "Beta"
      And the model then answers 3 times with the lines "[1] x"
      And handing over a rejected answer fails
      When the book is translated
      Then the model was asked 5 times
      And batch 1 is stored as "[1] hu Alpha\n[2] hu Beta"
      And batch 1 has the warning (null)
      And the run counts 2 retries

    Scenario: Files older than 14 days are deleted at start
      Given the rejected answers folder holds "old.txt" written on "2026-12-09", "kept.txt" written on "2026-12-10" and "old.log" written on "2026-12-09"
      When the rejected answers are pruned on "2026-12-24"
      Then the rejected answers folder holds "kept.txt", "old.log"

    Scenario: Pruning a missing folder does nothing
      When the rejected answers are pruned on "2026-12-24"
      Then there is no rejected answers folder
