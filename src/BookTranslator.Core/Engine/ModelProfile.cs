namespace BookTranslator.Core.Engine;

public enum PromptStrategyKind { ChatTranslator }

/// <summary>Either a Hugging Face file (repo + file) or a local .gguf path.</summary>
public sealed record ModelRef(string? Repo, string? File, string? LocalPath);

public sealed record ServerSettings(int GpuLayers, int? CpuMoeLayers, int ContextSize, bool Jinja, string? ExtraArgs);

public sealed record RequestSettings(double Temperature, bool DisableThinking, PromptStrategyKind Prompt);

public sealed record ModelProfile(string Id, string Name, ModelRef Model, ServerSettings Server,
                                  RequestSettings Request, bool BuiltIn);
