Feature: Queue

  Rule: Queue.Order
    Waiting books start one at a time in list order; ↑ and ↓ swap a book with its neighbour; a book is in the queue at most once.

    Scenario: The first book added starts first
      Given an empty queue
      When "dune" is added to the queue
      And "hobbit" is added to the queue
      Then the next step starts "dune"

    Scenario: The next book starts when one has succeeded
      Given a queue with "dune", "hobbit"
      And the queue has started "dune"
      When "dune" succeeds
      Then the next step starts "hobbit"
      When "hobbit" succeeds
      Then the next step is idle
      And the queue lists (none)

    Scenario: A book moved up swaps with its neighbour
      Given a queue with "dune", "hobbit", "emma"
      When "emma" is moved up
      Then the queue lists "dune", "emma", "hobbit"

    Scenario: The first book cannot move further up
      Given a queue with "dune", "hobbit"
      When "dune" is moved up
      Then the queue lists "dune", "hobbit"

    Scenario: A book is queued only once
      Given a queue with "dune"
      When "dune" is added to the queue
      Then the add result is AlreadyQueued
      And the queue lists "dune"

    Scenario: Only one book runs at a time
      Given a queue with "dune", "hobbit"
      And the queue has started "dune"
      Then the next step is idle

  Rule: Queue.Failure
    A book that fails stays in the list as failed with its message and is skipped; Retry, or adding it again, makes it waiting again where it stands.

    Scenario: A failed book is skipped
      Given a queue with "dune", "hobbit"
      And the queue has started "dune"
      When "dune" fails with "The engine did not start."
      Then "dune" is Failed with "The engine did not start."
      And the next step starts "hobbit"

    Scenario: A retried book waits again in its place
      Given a queue with "dune", "hobbit"
      And "dune" has failed
      When "dune" is retried
      Then the queue lists "dune", "hobbit"
      And "dune" is Waiting with (null)
      And the next step starts "dune"

    Scenario: A retried book in the middle keeps its slot
      Given a queue with "dune", "hobbit", "emma"
      And "hobbit" has failed
      When "hobbit" is retried
      Then the queue lists "dune", "hobbit", "emma"
      And "hobbit" is Waiting with (null)

    Scenario: A retried book in a paused queue keeps its slot
      Given a queue with "dune", "hobbit"
      And "dune" has failed
      And the queue is paused
      When "dune" is retried
      Then the queue lists "dune", "hobbit"
      And "dune" is Waiting with (null)
      And the queue is paused

    Scenario: Adding a failed book again retries it in its place
      Given a queue with "dune", "hobbit"
      And "dune" has failed
      When "dune" is added to the queue
      Then the add result is Retried
      And the queue lists "dune", "hobbit"
      And "dune" is Waiting with (null)

    Scenario: Retrying a waiting book changes nothing
      Given a queue with "dune", "hobbit"
      When "dune" is retried
      Then the queue lists "dune", "hobbit"
      And "dune" is Waiting with (null)

    Scenario: Retrying a running book changes nothing
      Given a queue with "dune", "hobbit"
      And the queue has started "dune"
      When "dune" is retried
      Then the queue lists "dune", "hobbit"
      And "dune" is Running with (null)

    Scenario: A queue of failed books has nothing to start
      Given a queue with "dune"
      And "dune" has failed
      Then the next step is idle
      And the queue is not paused

  Rule: Queue.Pause
    Pausing the running book puts it back at the head and pauses the queue until it is resumed; removing the running book goes on with the next one; a queue without waiting books is never paused.

    Scenario: A paused book waits at the head
      Given a queue with "dune", "hobbit"
      And the queue has started "dune"
      When "dune" is paused
      Then the queue lists "dune", "hobbit"
      And "dune" is Waiting with (null)
      And the queue is paused
      And the next step is idle

    Scenario: A resumed queue starts the book that was paused
      Given a queue with "dune", "hobbit"
      And the queue is paused
      When the queue is resumed
      Then the next step starts "dune"

    Scenario: Removing the running book goes on with the next one
      Given a queue with "dune", "hobbit"
      And the queue has started "dune"
      When "dune" is removed from the queue
      Then the queue is not paused
      And the next step starts "hobbit"

    Scenario: A queue emptied while paused is not paused any more
      Given a queue with "dune"
      And the queue is paused
      When "dune" is removed from the queue
      Then the queue is not paused
      When "emma" is added to the queue
      Then the next step starts "emma"

  Rule: Queue.Schedule
    A queue with a start time starts its first waiting book at that time; a new time replaces the old one, and setting a time ends a pause.

    Scenario: Before the start time the queue waits
      Given a queue with "dune"
      And the queue is scheduled for "2026-12-07 23:00"
      And the time is "2026-12-07 21:30"
      Then the next step waits until "2026-12-07 23:00"

    Scenario: At the start time the first book starts
      Given a queue with "dune"
      And the queue is scheduled for "2026-12-07 23:00"
      And the time is "2026-12-07 23:00"
      Then the next step starts "dune"
      And no start time is left

    Scenario: A new start time replaces the old one
      Given a queue with "dune"
      And the queue is scheduled for "2026-12-07 23:00"
      When the queue is scheduled for "2026-12-08 01:00"
      Then the next step waits until "2026-12-08 01:00"

    Scenario: A start time ends a pause
      Given a queue with "dune"
      And the queue is paused
      When the queue is scheduled for "2026-12-07 23:00"
      Then the queue is not paused
      And the next step waits until "2026-12-07 23:00"

  Rule: Queue.Restore
    A saved queue is loaded paused if it was running, even when its book had stepped aside for a trial or a retranslation, or if the user paused it; it keeps a start time that is still ahead, pauses when its start time passed while the app was off, and keeps failed books failed.

    Scenario: A queue that was running is loaded paused
      Given a queue with "dune", "hobbit"
      And the queue has started "dune"
      When the queue is saved and loaded
      Then the queue lists "dune", "hobbit"
      And "dune" is Waiting with (null)
      And "hobbit" is Waiting with (null)
      And the queue is paused

    Scenario: A queue whose book stepped aside is loaded paused
      Given a queue with "dune", "hobbit"
      And the queue has started "dune"
      When "dune" is interrupted by a yield
      And the queue is saved and loaded
      Then the queue lists "dune", "hobbit"
      And "dune" is Waiting with (null)
      And "hobbit" is Waiting with (null)
      And the queue is paused

    Scenario: A queue paused by the user is loaded paused
      Given a queue with "dune"
      And the queue is paused
      When the queue is saved and loaded
      Then the queue is paused

    Scenario: A start time still ahead is kept
      Given a queue with "dune"
      And the queue is scheduled for "2026-12-07 23:00"
      And the time is "2026-12-07 20:00"
      When the queue is saved and loaded
      Then the queue is not paused
      And the next step waits until "2026-12-07 23:00"

    Scenario: A start time that passed pauses the queue
      Given a queue with "dune"
      And the queue is scheduled for "2026-12-07 23:00"
      And the time is "2026-12-08 08:00"
      When the queue is saved and loaded
      Then no start time is left
      And the queue is paused

    Scenario: A failed book stays failed
      Given a queue with "dune"
      And "dune" has failed with "No profile x."
      When the queue is saved and loaded
      Then "dune" is Failed with "No profile x."

    Scenario: Without a file the queue is empty
      When the queue file is loaded
      Then the queue lists (none)
      And there is no load note

    Scenario: An unreadable file is kept aside
      Given the queue file holds "not a queue"
      When the queue file is loaded
      Then the queue lists (none)
      And the file "queue.json.bad" holds "not a queue"
      And the load note contains "queue.json.bad"

  Rule: Queue.Yield
    A full run asked to step aside stops before its next untranslated chunk, keeping every finished chunk and writing no output, and its book is the next to continue, without pausing the queue.

    Scenario: The run stops after the chunk in progress
      Given a book of 3 chunks
      When the book is translated and a yield is asked during request 2
      Then the run stepped aside
      And the model was asked 2 times
      And the chunk folder holds 2 chunks and no output is written

    Scenario: A yield asked before the run sends nothing
      Given a book of 3 chunks
      When the book is translated and a yield is asked before the run
      Then the run stepped aside
      And the model was asked 0 times

    Scenario: The book that stepped aside is the next to continue
      Given a queue with "dune", "hobbit"
      And the queue has started "dune"
      When "dune" is interrupted by a yield
      Then the queue is not paused
      And the next step starts "dune"
