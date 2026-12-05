Feature: Engine

  Rule: Engine.ServerArguments
    llama-server is started with the profile's GPU layers, CPU MoE layers, context size and template switch, on the loopback address, followed by the extra arguments.

    Scenario: The built-in Qwen profile
      When the server arguments are built for the model "C:\m\q.gguf" and port 8080
      Then the server arguments are "-m C:\m\q.gguf -ngl 99 --n-cpu-moe 40 -c 16384 --jinja --host 127.0.0.1 --port 8080"

    Scenario: Without CPU MoE layers the switch is left out
      Given the profile has no CPU MoE layers
      When the server arguments are built for the model "m.gguf" and port 8080
      Then the server arguments do not contain "--n-cpu-moe"

    Scenario: Extra arguments are appended
      Given the profile has the extra arguments "--flash-attn on"
      When the server arguments are built for the model "m.gguf" and port 8080
      Then the last server arguments are "--flash-attn", "on"

  Rule: Engine.ReleaseResolution
    The installed build is the one the latest stable llama.cpp release names; when it names none, setup says so instead of guessing.

    Scenario: The stable release names a build
      Given the latest release "v1.1.1" names the build "b12977"
      When the llama.cpp build is resolved
      Then the build is "b12977" with the asset "llama-b12977-bin-win-cpu-x64.zip"

    Scenario: A release without a build tag file
      Given the latest release "v1.1.1" has no build tag file
      When the llama.cpp build is resolved
      Then the resolution fails with "Cannot resolve llama.cpp build"

  Rule: Engine.CudaVariant
    The newest CUDA build that is not newer than the driver is installed; without a fitting one, the CPU build.

    Scenario Outline: The driver decides the variant
      When a variant is chosen for a driver with CUDA <driver> from the CUDA builds "12.4", "13.5"
      Then the chosen variant is <variant>

      Examples:
        | driver | variant     |
        | "13.3" | "cuda-12.4" |
        | "13.5" | "cuda-13.5" |
        | "12.2" | "cpu-x64"   |
        | (null) | "cpu-x64"   |

  Rule: Engine.FailureDiagnosis
    When llama-server stops, its log is read for the usual causes, each with a suggestion.

    Scenario Outline: A log line names the cause
      When a server with <moe> CPU MoE layers and context 16384 stops with the log <log>
      Then the failure is <kind> with the suggestion <suggestion>

      Examples:
        | moe    | log                               | kind             | suggestion                                                |
        | "40"   | "cudaMalloc failed: out of memory"  | OutOfMemory      | "Raise --n-cpu-moe to 45"                                 |
        | (null) | "cudaMalloc failed: out of memory"  | OutOfMemory      | "Lower the context size: -c 8192"                         |
        | "40"   | "couldn't bind HTTP server socket"  | PortInUse        | "Stop the other llama-server or change the engine port."  |
        | "40"   | "failed to load model"              | ModelFileInvalid | "Download the model again or choose another .gguf file."  |

  Rule: Engine.HealthStates
    The engine is Starting, then Loading while the server says so, then Ready; a server that exits has Failed. It is not started while a job runs.

    Scenario: A server loads and becomes ready
      Given the health check answers "503", "200"
      When the engine is started
      Then the engine states were "Starting", "Loading", "Ready"

    Scenario: A ready server that exits has failed
      Given the health check answers "200"
      When the engine is started
      And the server process exits
      Then the engine states were "Starting", "Ready", "Failed"

    Scenario: The engine is not started while a job runs
      Given a job is running
      When the engine is started
      Then the start is refused and no process is launched
