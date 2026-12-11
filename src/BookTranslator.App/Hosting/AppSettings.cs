using System.Text.Json.Serialization;
using BookTranslator.Core;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Languages;

namespace BookTranslator.App.Hosting;

/// <summary>The app's data folders. <c>BOOKTRANSLATOR_DATA</c> moves them, for trying things out.</summary>
public sealed class AppPaths
{
    public const string RootVariable = "BOOKTRANSLATOR_DATA";

    public string Root { get; } =
        Environment.GetEnvironmentVariable(RootVariable) is { Length: > 0 } custom
            ? Path.GetFullPath(custom)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BookTranslator");

    public string SettingsJson => Path.Combine(Root, "settings.json");
    public string Engine => Path.Combine(Root, "engine");
    public string Models => Path.Combine(Root, "models");
    public string Profiles => Path.Combine(Root, "profiles");
    public string Logs => Path.Combine(Root, "logs");
    public string RejectedAnswers => Path.Combine(Logs, "rejected");
    public string QueueJson => Path.Combine(Root, "queue.json");
}

public sealed record AppSettings
{
    public int AppPort { get; init; } = 5170;
    public int EnginePort { get; init; } = 8080;
    public string? ActiveBuild { get; init; }
    public string? PreviousBuild { get; init; }
    public string? ExternalServerPath { get; init; }
    public string? ProjectsRoot { get; init; }
    public bool OpenBrowser { get; init; } = true;

    /// <summary>Debug only: translate with a stand-in that needs no engine and no model.</summary>
    public bool FakeModel { get; init; }

    /// <summary>The user's native and other languages; an unreadable value reads as empty.</summary>
    [JsonConverter(typeof(UserLanguagesJsonConverter))]
    public UserLanguages Languages { get; init; } = UserLanguages.Empty;
}

public sealed class SettingsStore : IEngineSelection
{
    private readonly Lock _lock = new();
    private readonly string _path;
    private AppSettings _current;

    public SettingsStore(AppPaths paths)
    {
        _path = paths.SettingsJson;
        var existing = Json.Read<AppSettings>(_path);
        _current = existing ?? new AppSettings();
        if (existing is not null) return;
        // An unreadable file is overwritten with the defaults; a copy is kept as .invalid for the user to repair.
        if (File.Exists(_path)) File.Copy(_path, _path + ".invalid", overwrite: true);
        Json.Write(_path, _current);
    }

    public string FilePath => _path;

    public AppSettings Current
    {
        get { lock (_lock) return _current; }
    }

    public string ProjectsRoot => Current.ProjectsRoot is { Length: > 0 } root
        ? root
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "BookTranslator");

    public string Url => $"http://127.0.0.1:{Current.AppPort}";

    public void Update(Func<AppSettings, AppSettings> change)
    {
        lock (_lock)
        {
            _current = change(_current);
            Json.Write(_path, _current);
        }
    }

    string? IEngineSelection.ActiveBuild => Current.ActiveBuild;
    string? IEngineSelection.PreviousBuild => Current.PreviousBuild;
    string? IEngineSelection.ExternalServerPath => Current.ExternalServerPath;

    public void SetBuilds(string? active, string? previous) =>
        Update(s => s with { ActiveBuild = active, PreviousBuild = previous });

    public void SetExternalServer(string? path) => Update(s => s with { ExternalServerPath = path });

    /// <summary>Stores the profile; throws <see cref="InvalidOperationException"/> for one that is refused.</summary>
    public void SetLanguages(UserLanguages languages)
    {
        var valid = UserLanguages.Validate(languages.Native, languages.Others);
        Update(s => s with { Languages = valid });
    }
}
