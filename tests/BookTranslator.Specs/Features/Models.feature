Feature: Models

  Rule: Models.ResumableDownload
    A download resumes where it stopped, starts over when the server cannot resume, and only a file of the right size and checksum is accepted. A download that does not fit on the disk with 10 % to spare is refused before it starts.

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

    Scenario: A partial file the server cannot continue is fetched again
      Given a remote file of 1000 bytes
      And 100 bytes are already downloaded
      And the server answers 416 to a range request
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

    Scenario: A download that does not fit on the disk is not started
      Given a remote file of 1000 bytes
      And 100 bytes are already downloaded
      And only 999 bytes are free on the disk
      When the file is downloaded
      Then the download is refused and nothing is requested

  Rule: Models.ModelLocation
    A downloaded model lives under `models\<repo>\<file>`; a repository or file name that points outside the models folder is refused.

    Scenario: A repository file has its place under the models folder
      When the model path is resolved for the file "m.gguf" of the repository "a/b"
      Then the model path is "models\a\b\m.gguf"

    Scenario Outline: A name that points outside is refused
      When the model path is resolved for the file <file> of the repository <repo>
      Then the model name is refused

      # A table cell unescapes \\ to one backslash; a step text, as in the scenario above, takes it as written.
      Examples:
        | file             | repo    |
        | "..\\..\\x.gguf" | "a/b"   |
        | "m.gguf"         | "../.." |

  Rule: Models.CatalogListing
    A repository lists one entry per model variant: projector files and other files are left out, and the parts of a split model are one entry.

    Scenario: A repository with a projector and a split model
      Given the recorded file tree "hf-tree-qwen.json"
      When the model files are listed
      Then the model variants are:
        | name                      | parts | bytes       | sha256                                                             |
        | "Qwen3.6-35B-A3B-UD-Q6_K" | 1     | 29308320736 | "4fe53b148b46f9b88830e2a3055c5b15c3a4d1e3ddc9a1384a108d8b9d59f043" |
        | "Qwen3.6-35B-A3B-BF16"    | 2     | 69376638176 | "783c22885003ac7607020cd9c318db7232a0cc206fa7b8dc064fa262e28d4db7" |

    Scenario: A second page of the tree is read
      Given the recorded file tree "hf-tree-qwen.json"
      And a second page with the file "Tiny-Q2_K.gguf" of 5 bytes
      When the model files are listed
      Then the model variants include "Tiny-Q2_K", "Qwen3.6-35B-A3B-UD-Q6_K", "Qwen3.6-35B-A3B-BF16"
