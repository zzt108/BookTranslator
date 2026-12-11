using System.Text.Json;
using System.Text.Json.Serialization;

namespace BookTranslator.Core.Languages;

/// <summary>
/// Reads the profile on its own: a value that cannot be read or is refused by <see cref="UserLanguages.Validate"/>
/// gives <see cref="UserLanguages.Empty"/>, so a hand-edited profile does not reset the other settings.
/// </summary>
public sealed class UserLanguagesJsonConverter : JsonConverter<UserLanguages>
{
    public override bool HandleNull => true;

    public override UserLanguages Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // reads the whole value first, so the reader is left in the right place whatever it holds
        using var document = JsonDocument.ParseValue(ref reader);
        try
        {
            return document.RootElement.Deserialize<UserLanguages>(options) is { } read
                ? UserLanguages.Validate(read.Native, read.Others ?? [])
                : UserLanguages.Empty;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return UserLanguages.Empty;
        }
    }

    public override void Write(Utf8JsonWriter writer, UserLanguages value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, options);
}
