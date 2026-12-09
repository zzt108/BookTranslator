Feature: Files

  Rule: Files.AtomicWrite
    A file is written whole or not at all: a short lock, such as a program reading the file, is waited out, and a lock that outlasts the wait fails the write with the old content and no half-written file left.

    Scenario: A file that does not exist is written
      When "new" is written to the file "run.json"
      Then the file "run.json" holds "new"
      And no half-written file is left

    Scenario: A short lock is waited out
      Given the file "run.json" holds "old"
      And the file "run.json" is open in another program with the share "Read" for 100 ms
      When "new" is written to the file "run.json"
      Then the file "run.json" holds "new"
      And no half-written file is left

    Scenario: A lock that outlasts the wait fails the write and keeps the old content
      Given the file "run.json" holds "old"
      And the file "run.json" is open in another program with the share "Read"
      When "new" is written to the file "run.json"
      Then the write fails with a lock error
      And the file "run.json" holds "old"
      And no half-written file is left

  Rule: Files.SharedRead
    Reading a file the app writes never keeps the app from replacing it for longer than the read takes, and reads it the way the app always has, with or without a UTF-8 BOM.

    Scenario: The app's read lets another program write and rename the file
      Given the file "run.json" holds "old"
      And the app is reading the file "run.json"
      Then another program can write and rename the file "run.json"

    # Guards the retry in the writer. It does not guard the share mode of AtomicFile.OpenRead: MoveFileEx is blocked by
    # any open handle whatever its share mode. That is checked by "The app's read lets another program write and rename the file".
    Scenario: A write waits for the app's read to end
      Given the file "run.json" holds "old"
      And the app is reading the file "run.json" for 100 ms
      When "new" is written to the file "run.json"
      Then the file "run.json" holds "new"

    Scenario: A file with a BOM reads without it
      Given the file "glossary.json" begins with a UTF-8 BOM, then the text "old"
      When the file "glossary.json" is read
      Then the text read is "old"
