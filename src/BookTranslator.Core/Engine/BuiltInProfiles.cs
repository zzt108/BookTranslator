namespace BookTranslator.Core.Engine;

/// <summary>Read-only profiles (file names verified on Hugging Face, 2026-12-05). "Clone" makes an editable copy.</summary>
public static class BuiltInProfiles
{
    public const string QwenId = "qwen36-35b-a3b-q6k";

    public static IReadOnlyList<ModelProfile> All { get; } =
    [
        new(QwenId, "Qwen3.6 35B A3B (Q6_K, 29 GB)",
            new ModelRef("unsloth/Qwen3.6-35B-A3B-GGUF", "Qwen3.6-35B-A3B-UD-Q6_K.gguf", null),
            new ServerSettings(99, 40, 16384, true, null),
            new RequestSettings(0.3, true, PromptStrategyKind.ChatTranslator), true),
    ];
}
