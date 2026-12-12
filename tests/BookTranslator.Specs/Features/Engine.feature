Feature: Engine

  Rule: Engine.ServerArguments
    llama-server is started with the profile's GPU layers, CPU MoE layers, context size and template switch, on the loopback address, followed by the extra arguments.

    Scenario: The built-in Qwen profile
      When the server arguments are built for the model "C:\m\q.gguf" and port 8080
      Then the server arguments are "-m C:\m\q.gguf -ngl 99 --n-cpu-moe 40 -c 16384 --jinja --host 127.0.0.1 --port 8080"

    Scenario: Without CPU MoE layers the switch is left out
      Given the profile has no CPU MoE layers
      When the server arguments are built for the model "m.gguf" and port 8080
      Then the server arguments are "-m m.gguf -ngl 99 -c 16384 --jinja --host 127.0.0.1 --port 8080"

    Scenario: Extra arguments are appended
      Given the profile has the extra arguments "--flash-attn on"
      When the server arguments are built for the model "m.gguf" and port 8080
      Then the last server arguments are "--flash-attn", "on"

    Scenario: A quoted extra argument stays one argument
      Given the profile has the extra arguments "--chat-template "a b""
      When the server arguments are built for the model "m.gguf" and port 8080
      Then the last server arguments are "--chat-template", "a b"

    Scenario Outline: The extra arguments cannot move the server
      Given the profile has the extra arguments <extra>
      When the server arguments are built for the model "m.gguf" and port 8080
      Then building the arguments is refused

      Examples:
        | extra            |
        | "--host 0.0.0.0" |
        | "--port=9000"    |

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

    Scenario: An unanswered release request ends with the resolution error
      Given the release server does not answer
      When the llama.cpp build is resolved
      Then the resolution fails with "Cannot resolve llama.cpp build: No answer within 30 seconds."
      And 30 seconds were waited for the answer

  Rule: Engine.CudaVariant
    The newest CUDA build that is not newer than the driver is installed; without a fitting one, the CPU build.

    Scenario Outline: The driver decides the variant
      Given the release has no CUDA runtime zip for <no runtime>
      When a variant is chosen for a driver with CUDA <driver> from the CUDA builds "12.4", "13.5"
      Then the chosen variant is <variant>
      And the chosen assets are <assets>

      Examples:
        | driver | no runtime | variant     | assets                                                                           |
        | "13.3" | (none)     | "cuda-12.4" | "llama-b1-bin-win-cuda-12.4-x64.zip", "cudart-llama-bin-win-cuda-12.4-x64.zip" |
        | "13.5" | (none)     | "cuda-13.5" | "llama-b1-bin-win-cuda-13.5-x64.zip", "cudart-llama-bin-win-cuda-13.5-x64.zip" |
        | "13.5" | "13.5"     | "cuda-12.4" | "llama-b1-bin-win-cuda-12.4-x64.zip", "cudart-llama-bin-win-cuda-12.4-x64.zip" |
        | "12.2" | (none)     | "cpu-x64"   | "llama-b1-bin-win-cpu-x64.zip"                                                   |
        | (null) | (none)     | "cpu-x64"   | "llama-b1-bin-win-cpu-x64.zip"                                                   |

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

  Rule: Engine.ServerLog
    The server's output goes to the log view and to one log file a day; a server that has ended writes nothing more.

    Scenario: Output lines go to the log view and to the day's file
      Given the health check answers "200"
      When the engine is started
      And the server writes the line "model loaded"
      Then the log view ends with "model loaded"
      And the day's log file ends with "model loaded"

    Scenario: A line after the stop writes nothing
      Given the health check answers "200"
      When the engine is started
      And the server writes the line "model loaded"
      And the engine is stopped
      And the server writes the line "late line"
      Then the log view ends with "model loaded"
      And the day's log file ends with "model loaded"

  Rule: Engine.HealthStates
    The engine is Starting, then Loading while the server says so, then Ready; a server that exits, does not get ready in time, finds its port taken or is given arguments the app refuses has Failed. A ready engine is restarted only when its model or server settings changed, starts do not overlap, and it is not started while a job runs. A stop ends the starts asked before it, not the ones asked after it, also a start whose server is still being launched: the engine is Stopped only after that server has been killed and has exited, and a launch that fails after the stop leaves it Stopped.

    Scenario: A server loads and becomes ready
      Given the health check answers "503", "200"
      When the engine is started
      Then the engine states were "Starting", "Loading", "Ready"

    Scenario: A ready server that exits has failed
      Given the health check answers "200"
      When the engine is started
      And the server process exits
      Then the engine states were "Starting", "Ready", "Failed"
      And the engine failed with Unknown

    Scenario: A ready engine with the same profile is not restarted
      Given the health check answers "200"
      When the engine is started
      And the engine is started again
      Then the number of launched servers is 1
      And the engine states were "Starting", "Ready"

    Scenario: A ready engine whose profile changed is restarted
      Given the health check answers "200", "200"
      When the engine is started
      And the profile's context size changes to 8192
      And the engine is started again
      Then the number of launched servers is 2
      And the engine states were "Starting", "Ready", "Stopping", "Stopped", "Starting", "Ready"

    Scenario: A ready engine whose temperature changed is not restarted
      Given the health check answers "200"
      When the engine is started
      And the profile's temperature changes to 0.9
      And the engine is started again
      Then the number of launched servers is 1
      And the engine states were "Starting", "Ready"

    Scenario: Two starts at the same time launch one server
      Given the health check answers "503", "200", "200"
      When the engine is started twice at the same time
      Then the number of launched servers is 1
      And the engine states were "Starting", "Loading", "Ready"

    Scenario: A stop ends a server that is still loading
      Given the health check answers "503", "200"
      When the engine is stopped while it loads
      Then the number of launched servers is 1
      And the engine states were "Starting", "Loading", "Stopping", "Stopped"

    Scenario: A start that waits when the engine is stopped launches nothing
      Given the health check answers "503", "200"
      When the engine is stopped while a second start waits
      Then the number of launched servers is 1
      And the engine states were "Starting", "Loading", "Stopping", "Stopped"

    Scenario: A start asked after a stop is not stopped by it
      Given the health check answers "200", "200"
      And the first server process exits late
      When the engine is started
      And the engine is stopped and started again before the old server has exited
      Then the number of launched servers is 2
      And the number of servers launched before the old server had exited is 1
      And the engine was "Stopping" until the old server had exited
      And the engine states were "Starting", "Ready", "Stopping", "Stopped", "Starting", "Ready"

    Scenario: A taken port fails the start without a process
      Given the engine port is taken
      When the engine is started
      Then the engine failed with PortInUse
      And the number of launched servers is 0

    Scenario: A profile that moves the server fails the start without a process
      Given the profile of the started engine has the extra arguments "--port 9000"
      When the engine is started
      Then the engine failed with Unknown
      And the failure says "--port"
      And the failure suggests "Edit the profile."
      And the number of launched servers is 0

    Scenario: A server that is not ready within 10 minutes has failed
      Given the health check always answers "503"
      When the engine is started
      Then the engine states were "Starting", "Loading", "Failed"
      And the engine failed with Unknown
      And 10 minutes were waited for the server

    Scenario: A stop during the launch ends the server that was being launched
      Given the health check answers "200"
      When the engine is stopped while its server is being launched
      Then the number of launched servers is 1
      And no launched server is still running
      And the engine states were "Starting", "Stopping", "Stopped"

    Scenario: A start after a stop during the launch waits for the late server to exit
      Given the health check answers "200"
      And the first server process exits late
      When the engine is stopped while its server is being launched, and started again before the old server has exited
      Then the number of launched servers is 2
      And the number of servers launched before the old server had exited is 1
      And the engine was "Stopping" until the old server had exited
      And the engine states were "Starting", "Stopping", "Stopped", "Starting", "Ready"

    Scenario: A server that cannot be launched has failed
      Given the server cannot be launched
      When the engine is started
      Then the engine states were "Starting", "Failed"
      And the engine failed with Unknown
      And the failure says "did not start"
      And the number of launched servers is 1

    Scenario: A launch that fails after a stop during it leaves the engine stopped
      Given the server cannot be launched
      When the engine is stopped while its server is being launched
      Then the number of launched servers is 1
      And the engine states were "Starting", "Stopping", "Stopped"
      And the log view ends with "llama-server did not start: The file cannot be run."

    Scenario: The engine is not started while a job runs
      Given a job is running
      When the engine is started
      Then the start is refused and no process is launched

  Rule: Engine.Activity
    One engine install or model download runs at a time; the engine is not installed or switched while it runs and not started while a job runs; a test translation needs a ready engine; a cancelled download says that starting it again resumes it.

    Scenario: A second download is refused while one runs
      Given a model download is under way
      When another model download is started
      Then the engine page refuses with "Another download or install is running."

    Scenario: The engine is not installed while it runs
      Given the engine is ready
      When the engine is installed
      Then the engine page refuses with "Stop the engine before installing."

    Scenario: The builds are not switched while the engine runs
      Given the engine is ready
      When the builds are switched
      Then the engine page refuses with "Stop the engine before switching builds."

    Scenario: The page cannot start the engine while a job runs
      Given a job is using the engine
      When the engine is started in the background
      Then the engine page refuses with "The engine cannot be started or switched while a job is running."

    Scenario: A test translation needs a ready engine
      When a test translation is asked
      Then the engine page refuses with "Start the engine first."

    Scenario: A cancelled download says that it resumes
      Given a model download is under way
      When the running download is cancelled
      Then the activity says "Cancelled. Starting it again resumes the download."

