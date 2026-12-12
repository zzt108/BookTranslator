namespace BookTranslator.Core.Engine;

/// <summary>What <see cref="EngineService"/> needs from the host's configuration.</summary>
public sealed record EngineOptions(Func<string> ModelsRoot);
