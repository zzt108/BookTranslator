Feature: Jobs

  Rule: Jobs.Settle
    When a full run ends, its queue entry follows how it ended: done when it succeeded, failed with its message when it failed, waiting at the head with the queue paused when it was paused or the app exited, and gone when it was removed; the queue then goes on with the next book unless it is paused.

    Scenario: A full run that succeeds leaves its entry done
      Given a book of 3 chunks
      When "book" is queued
      Then the full run of "book" succeeds and its entry is done
      And the model was asked 3 times

    Scenario: A full run that fails leaves its entry failed and the queue goes on
      Given a book of 3 chunks
      And a second book of 2 chunks
      And the next request fails with "boom"
      When "book" is queued
      And "second" is queued
      Then the job of "book" leaves its entry failed with "boom"
      And the full run of "second" succeeds and its entry is done

    Scenario Outline: A stop while translating leaves the entry waiting at the head and the queue paused
      Given a book of 3 chunks
      And the model holds request 2 until it is released
      When "book" is queued
      And request 2 is under way
      And <stop>
      And the held request is released
      Then the job of "book" ends with "Paused."
      And the job of "book" leaves its entry waiting at the head and the job queue paused

      Examples:
        | stop                          |
        | the user pauses the job queue |
        | the app exits                 |

    Scenario: A pause while the engine starts leaves the entry waiting at the head and the queue paused
      Given a book of 3 chunks
      And the first engine start waits until it is cancelled
      When "book" is queued
      And the engine is starting
      And the user pauses the job queue
      Then the job of "book" ends with "Paused."
      And the job of "book" leaves its entry waiting at the head and the job queue paused

    Scenario: A pause while the output is written lets the run succeed and pauses the queue
      Given a book of 3 chunks
      And a second book of 2 chunks
      When the user pauses the job queue as the last chunk is done
      And "book" is queued
      And "second" is queued
      Then the full run of "book" succeeds and its entry is done
      And the job queue is paused
      And the model was asked 3 times

    Scenario: A removed book leaves the queue and the next book starts
      Given a book of 3 chunks
      And a second book of 2 chunks
      And the model holds request 2 until it is released
      When "book" is queued
      And "second" is queued
      And request 2 is under way
      And the user removes "book" from the job queue
      And the held request is released
      Then the job of "book" ends with "Removed from the queue."
      And the job queue has no entry of "book"
      And the full run of "second" succeeds and its entry is done

  Rule: Jobs.StepAside
    A trial, a retranslation or a repair is not queued: a running full run steps aside for it and continues afterwards. Only one of them runs or waits at a time, none starts while the app exits, and stopping one does not stop the queue.

    Scenario: A full run steps aside for a trial and continues afterwards
      Given a book of 3 chunks
      And the model holds request 2 until it is released
      When "book" is queued
      And request 2 is under way
      And a trial of 1 chunk of "book" is asked
      And the held request is released
      Then the trial of "book" ends with "Done: trial 1/3."
      And the full run of "book" succeeds and its entry is done
      And the model was asked 4 times

    Scenario: A full run steps aside for a retranslation and continues afterwards
      Given a book of 3 chunks
      And the model holds request 2 until it is released
      When "book" is queued
      And request 2 is under way
      And a retranslation of chunk 1 of "book" is asked
      And the held request is released
      Then the retranslation of "book" ends with "Chunk 0001_0001 translated again."
      And the full run of "book" succeeds and its entry is done
      And the model was asked 4 times

    Scenario: A trial asked while the engine starts drops the start and goes first
      Given a book of 3 chunks
      And the first engine start waits until it is cancelled
      When "book" is queued
      And the engine is starting
      And a trial of 1 chunk of "book" is asked
      Then the trial of "book" ends with "Done: trial 1/3."
      And the full run of "book" succeeds and its entry is done
      And the engine was started 2 times
      And the model was asked 4 times

    Scenario: A repair with nothing open ends at once and does not start the engine
      Given a string table project with the texts "Alpha"
      When a repair of "book" is asked
      Then the repair of "book" ends with "Nothing to fix."
      And the engine was started 0 times

    Scenario: A repair with a line left unchanged asks it again and starts the engine
      Given a string table project with the texts "Das ist ein Test."
      And batch 1 is stored as "[1] Das ist ein Test."
      When a repair of "book" is asked
      Then the repair of "book" ends with "Fixed 1 chunk: 1 line handled again, 0 still not translated."
      And the engine was started 1 time

    Scenario: A second trial is refused while one waits
      Given a book of 3 chunks
      And the model holds request 2 until it is released
      When "book" is queued
      And request 2 is under way
      And a trial of 1 chunk of "book" is asked
      And a trial of 1 chunk of "book" is asked
      Then the request is refused with "A trial, retranslation or repair is already running."

    Scenario: A trial is refused while the app exits
      Given a book of 3 chunks
      And the model holds request 2 until it is released
      When "book" is queued
      And request 2 is under way
      And the app exits
      And a trial of 1 chunk of "book" is asked
      Then the request is refused with "The app is exiting."

    Scenario: Stopping a trial does not stop the queue
      Given a book of 3 chunks
      And a second book of 2 chunks
      And the model holds request 1 until it is released
      When a trial of 1 chunk of "book" is asked
      And request 1 is under way
      And "second" is queued
      And the user stops the trial
      And the held request is released
      Then the trial of "book" ends with "Stopped."
      And the full run of "second" succeeds and its entry is done

  Rule: Jobs.Refusals
    A full run, a retranslation or a repair with changed settings is refused at the button; a project's run settings are not restored or reset while its job runs; a missing project or profile is refused with its name.

    Scenario Outline: A request for a book with a changed glossary is refused
      Given a book of 3 chunks
      And a run was started with these settings
      When the glossary changes
      And <request>
      Then the request is refused for the changed settings "GlossarySha256"

      Examples:
        | request                                       |
        | "book" is queued                              |
        | a retranslation of chunk 1 of "book" is asked |

    Scenario: A repair with a changed glossary is refused
      Given a string table project with the texts "Alpha"
      And a run was started with these settings
      When the glossary changes
      And a repair of "book" is asked
      Then the request is refused for the changed settings "GlossarySha256"

    Scenario Outline: The run settings stay while the job of the project runs
      Given a book of 3 chunks
      And the model holds request 2 until it is released
      When "book" is queued
      And request 2 is under way
      And <change>
      Then the request is refused with "A job is running for this project."

      Examples:
        | change                                         |
        | the settings of the run of "book" are restored |
        | the run of "book" is reset                     |

    Scenario: A trial with a missing profile is refused with its name
      Given a book of 3 chunks
      When a trial of 1 chunk of "book" is asked with the profile "nope"
      Then the request is refused with "There is no profile nope."

    Scenario: A retranslation in a missing project is refused with its name
      When a retranslation of chunk 1 of "gone" is asked
      Then the request is refused with "Project not found: gone"

  Rule: Jobs.EngineRestart
    An engine that fails in the middle of a job is restarted once and the run continues from its chunk files; a second failure fails the job, and an engine that never got ready is not started again.

    Scenario: An engine that fails once is restarted and the job is done
      Given a book of 3 chunks
      And the engine fails at request 2
      When "book" is queued
      Then the job of "book" ends with "Done: 3/3 chunks."
      And the engine was started 2 times

    Scenario: An engine that fails again after the restart fails the job
      Given a book of 3 chunks
      And the engine fails at request 2
      And the engine fails at request 5
      When "book" is queued
      Then the job of "book" leaves its entry failed with "The engine went away."
      And the engine was started 2 times

    Scenario: An engine that never gets ready is not started again
      Given a book of 3 chunks
      And the engine never gets ready
      When "book" is queued
      Then the job of "book" leaves its entry failed with "The engine did not start. The server stopped. Look at the log."
      And the engine was started 1 time

  Rule: Jobs.ExitQuestion
    An exit asks first while a job runs or waits, or while the queue waits for its start time with a waiting book; otherwise it asks nothing.

    Scenario: A running job is asked about
      Given a book of 3 chunks
      And the model holds request 2 until it is released
      When "book" is queued
      And request 2 is under way
      Then the exit question is "A translation job is running. Stop it and exit?"

    Scenario: A waiting trial is asked about
      Given a book of 3 chunks
      And the model holds request 2 until it is released
      When "book" is queued
      And request 2 is under way
      And a trial of 1 chunk of "book" is asked
      Then the exit question is "A translation job is running. Stop it and exit?"

    Scenario: A start time with a waiting book is asked about
      Given a book of 3 chunks
      When the user schedules "book" for "2026-12-07 14:00"
      Then the exit question is "The queue waits to start at Mon 14:00. Exit anyway?"

    Scenario: A start time without a waiting book asks nothing
      Given a book of 3 chunks
      When the user schedules "book" for "2026-12-07 14:00"
      And the user removes "book" from the job queue
      Then the exit question is (null)

    Scenario: Nothing to interrupt asks nothing
      Given a book of 3 chunks
      When "book" is queued
      Then the full run of "book" succeeds and its entry is done
      And the exit question is (null)

