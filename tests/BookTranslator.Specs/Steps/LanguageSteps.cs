using System.Text.Json.Serialization;
using BookTranslator.Core;
using BookTranslator.Core.Books;
using BookTranslator.Core.Languages;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class LanguageSteps(TempFolder temp, RunContext context)
{
    /// <summary>
    /// The two settings the scenarios need. <c>AppSettings</c> is in the App project, which the specs do not reference.
    /// </summary>
    private sealed record SettingsProbe
    {
        public string? ProjectsRoot { get; init; }

        [JsonConverter(typeof(UserLanguagesJsonConverter))]
        public UserLanguages Languages { get; init; } = UserLanguages.Empty;
    }

    private SettingsProbe? _settings;
    private string? _refusal;

    private string SettingsFile => temp.File("settings.json");

    /// <summary>A cell such as <c>"English C1"</c>.</summary>
    internal static IReadOnlyList<KnownLanguage> Others(ListArg others) => others.Items
        .Select(item => item.Split(' '))
        .Select(parts => new KnownLanguage(parts[0], Enum.Parse<CefrLevel>(parts[1])))
        .ToList();

    private static IEnumerable<string> Texts(UserLanguages languages) =>
        languages.Others.Select(o => $"{o.Language} {o.Level}");

    [Given("the user's native language is {}")]
    public void GivenNative(TextArg language) => context.Reader = context.Reader with { Native = language.Value };

    [Given("the user's other languages are {}")]
    public void GivenOthers(ListArg others) => context.Reader = context.Reader with { Others = Others(others) };

    [Then("reading {} is {word}")]
    public void ThenReading(TextArg language, string answer) =>
        context.Reader.Reads(language.Value!).Should().Be(answer == "yes");

    [When("the profile with the native language {} and the other languages {} is saved")]
    public void WhenSaved(TextArg native, ListArg others)
    {
        try { context.Reader = UserLanguages.Validate(native.Value, Others(others)); }
        catch (InvalidOperationException ex) { _refusal = ex.Message; }
    }

    [Then("the saved native language is {}")]
    public void ThenNative(TextArg language)
    {
        _refusal.Should().BeNull();
        context.Reader.Native.Should().Be(language.Value);
    }

    [Then("the saved other languages are {}")]
    public void ThenOthers(ListArg others) => Texts(context.Reader).Should().Equal(others.Items);

    [Then("the profile is refused with {}")]
    public void ThenRefused(TextArg reason) => _refusal.Should().Be(reason.Value);

    // JSON in a table cell is written with single quotes
    [Given("the settings file {}")]
    public void GivenSettings(TextArg json)
    {
        File.WriteAllText(SettingsFile, json.Value!.Replace('\'', '"'));
        _settings = Json.Read<SettingsProbe>(SettingsFile);
    }

    [When("the settings are written and read again")]
    public void WhenRewritten()
    {
        Json.Write(SettingsFile, _settings! with { Languages = context.Reader });
        _settings = Json.Read<SettingsProbe>(SettingsFile);
    }

    [Then("the settings have an empty profile")]
    public void ThenEmptyProfile()
    {
        _settings!.Languages.Native.Should().BeNull();
        _settings.Languages.Others.Should().BeEmpty();
    }

    [Then("the settings have the projects root {}")]
    public void ThenProjectsRoot(TextArg root) => _settings!.ProjectsRoot.Should().Be(root.Value);

    [Then("the settings have the native language {} and the other languages {}")]
    public void ThenStored(TextArg native, ListArg others)
    {
        _settings!.Languages.Native.Should().Be(native.Value);
        Texts(_settings.Languages).Should().Equal(others.Items);
    }

    [Then("the language selector lists {}")]
    public void ThenSelector(ListArg names) =>
        LanguageOrder.For(context.Reader, LanguageCodes.Names).Should().Equal(names.Items);

    [Then("level {} is described as {}")]
    public void ThenLevelText(TextArg level, TextArg text) =>
        CefrLevels.Describe(Enum.Parse<CefrLevel>(level.Value!)).Should().Be(text.Value);
}
