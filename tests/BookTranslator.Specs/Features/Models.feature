Feature: Models

  Rule: Models.ResumableDownload
    A download resumes where it stopped, starts over when the server cannot resume, and only a file of the right size and checksum is accepted.

    Scenario: An interrupted download is resumed
      Given a remote file of 1000 bytes
      And 100 bytes are already downloaded
      When the file is downloaded
      Then the request asked for the range "bytes=100-"
      And the downloaded file is complete

    Scenario: A server that cannot resume sends the file from the start
      Given a remote file of 1000 bytes
      And 100 bytes are already downloaded
      And the server ignores range requests
      When the file is downloaded
      Then the downloaded file is complete

    Scenario: A short download is kept for the next try
      Given a remote file of 1000 bytes
      And the server sends only 999 bytes
      When the file is downloaded
      Then the download fails and the partial file is kept

    Scenario: A wrong checksum discards the file
      Given a remote file of 1000 bytes
      And the expected checksum is wrong
      When the file is downloaded
      Then the download fails and the partial file is deleted

  Rule: Models.CatalogListing
    A repository lists one entry per model variant: projector files and other files are left out, and the parts of a split model are one entry.

    Scenario: A repository with a projector and a split model
      Given the recorded file tree "hf-tree-qwen.json"
      When the model files are listed
      Then the model variants are:
        | name                            | parts | bytes       |
        | "Qwen3.6-35B-A3B-UD-Q6_K"       | 1     | 29308320736 |
        | "Qwen3.6-35B-A3B-BF16"          | 2     | 69376638176 |
