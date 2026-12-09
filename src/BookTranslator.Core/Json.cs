using System.Text.Json;
using System.Text.Json.Serialization;

namespace BookTranslator.Core;

/// <summary>One JSON format for every settings, project, profile and manifest file.</summary>
public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>The file's content, or null when it does not exist or is not valid JSON.</summary>
    public static T? Read<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        try { return JsonSerializer.Deserialize<T>(AtomicFile.ReadAllText(path), Options); }
        catch (JsonException) { return null; }
    }

    public static void Write<T>(string path, T value) =>
        AtomicFile.WriteAllText(path, JsonSerializer.Serialize(value, Options));
}
