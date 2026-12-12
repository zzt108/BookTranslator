using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Engine;

public interface IProfileStore
{
    IReadOnlyList<ModelProfile> All();
    ModelProfile? Get(string id);
    void Save(ModelProfile profile);
    void Delete(string id);
    ModelProfile Clone(string id);
}

/// <summary>The one "not found" refusal of the profile store, worded like the project store's.</summary>
public static class ProfileStoreGuards
{
    public static ModelProfile Existing(this IProfileStore store, string id) =>
        store.Get(id) ?? throw new InvalidOperationException($"There is no profile {id}.");
}

/// <summary>Built-in profiles from code, user profiles from <c>profiles\&lt;id&gt;.json</c>.</summary>
public sealed class JsonProfileStore(string folder) : IProfileStore
{
    public IReadOnlyList<ModelProfile> All()
    {
        var user = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.json")
                .Select(path => Get(Path.GetFileNameWithoutExtension(path)))
                .OfType<ModelProfile>()
                .Where(p => !p.BuiltIn)
                .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList()
            : [];
        return [.. BuiltInProfiles.All, .. user];
    }

    public ModelProfile? Get(string id)
    {
        if (BuiltInProfiles.All.FirstOrDefault(p => p.Id == id) is { } builtIn) return builtIn;
        if (!ProjectSlug.IsValid(id)) return null;
        var profile = Json.Read<ModelProfile>(PathOf(id));
        return profile is { Model: not null, Server: not null, Request: not null }
            ? profile with { Id = id, BuiltIn = false }
            : null;
    }

    public void Save(ModelProfile profile)
    {
        EnsureEditable(profile.Id);
        Json.Write(PathOf(profile.Id), profile with { BuiltIn = false });
    }

    public void Delete(string id)
    {
        EnsureEditable(id);
        File.Delete(PathOf(id));
    }

    public ModelProfile Clone(string id)
    {
        var source = Get(id) ?? throw new ArgumentException($"There is no profile {id}.", nameof(id));
        var copy = source with
        {
            Id = ProjectSlug.Create(source.Id + "-copy", candidate => Get(candidate) is not null),
            Name = source.Name + " (copy)",
            BuiltIn = false,
        };
        Save(copy);
        return copy;
    }

    private void EnsureEditable(string id)
    {
        if (BuiltInProfiles.All.Any(p => p.Id == id))
            throw new InvalidOperationException("Built-in profiles are read-only.");
        if (!ProjectSlug.IsValid(id))
            throw new ArgumentException($"Invalid profile id: {id}", nameof(id));
    }

    private string PathOf(string id)
    {
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, id + ".json");
    }
}
