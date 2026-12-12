namespace BookTranslator.Core.Projects;

/// <summary>The one "not found" refusal of the project store, so every caller words it the same way.</summary>
public static class StoreGuards
{
    public static TranslationProject Existing(this IProjectStore store, string slug) =>
        store.Load(slug) ?? throw new InvalidOperationException($"Project not found: {slug}");
}
