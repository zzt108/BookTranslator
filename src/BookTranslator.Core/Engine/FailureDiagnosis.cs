namespace BookTranslator.Core.Engine;

public enum EngineFailureKind { OutOfMemory, PortInUse, ModelFileInvalid, Unknown }

public sealed record EngineFailure(EngineFailureKind Kind, string Message, string? Suggestion);

/// <summary>Reads the end of the server log for the usual reasons llama-server stops.</summary>
public static class FailureDiagnosis
{
    private const int MoeStep = 5;

    private static readonly string[] OutOfMemory =
        ["out of memory", "failed to allocate", "unable to allocate", "ErrorOutOfDeviceMemory"];

    private static readonly string[] PortInUse = ["couldn't bind", "address already in use"];

    private static readonly string[] ModelInvalid = ["failed to load model", "invalid magic", "gguf_init_from_file"];

    public static EngineFailure Diagnose(int? exitCode, IEnumerable<string> logTail, ModelProfile profile)
    {
        var log = logTail.ToList();
        bool Has(string[] patterns) =>
            log.Any(line => patterns.Any(p => line.Contains(p, StringComparison.OrdinalIgnoreCase)));

        // Order matters: running out of memory also ends in "failed to load model".
        if (Has(OutOfMemory))
            return new EngineFailure(EngineFailureKind.OutOfMemory, "The model does not fit into memory.",
                profile.Server.CpuMoeLayers is int moe
                    ? $"Raise --n-cpu-moe to {moe + MoeStep}"
                    : $"Lower the context size: -c {profile.Server.ContextSize / 2}");
        if (Has(PortInUse))
            return PortTaken();
        if (Has(ModelInvalid))
            return new EngineFailure(EngineFailureKind.ModelFileInvalid, "The model file could not be loaded.",
                "Download the model again or choose another .gguf file.");
        return new EngineFailure(EngineFailureKind.Unknown,
            exitCode is int code ? $"llama-server stopped with exit code {code}." : "llama-server failed.",
            "Check the log.");
    }

    public static EngineFailure PortTaken() =>
        new(EngineFailureKind.PortInUse, "The engine port is already in use.",
            "Stop the other llama-server or change the engine port.");
}
