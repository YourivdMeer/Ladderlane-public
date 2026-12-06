using FactorySim.Core.Localization;
using FactorySim.Core.Scenes;

namespace FactorySim.Core.Tests;

/// <summary>Plan 36: the language files the app ships, compared with en.json and the catalogue.</summary>
public class LanguageFilesTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "lang");

    private static readonly IReadOnlyList<LanguageFile> Languages = LanguageFile.LoadFolder(Folder);

    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static LanguageFile Language(string code) => Languages.Single(language => language.Code == code);

    [Fact]
    public void Dutch_and_English_are_there_and_none_is_broken()
    {
        Assert.Contains(Languages, language => language.Code == "nl" && language.Name == "Nederlands");
        Assert.Contains(Languages, language => language.Code == "en" && language.Name == "English");
        Assert.Equal(Directory.GetFiles(Folder, "*.json").Length, Languages.Count);
    }

    [Fact]
    public void Every_language_has_exactly_the_keys_of_English()
    {
        var english = Language("en").Texts.Keys.ToHashSet();
        foreach (LanguageFile language in Languages)
        {
            var keys = language.Texts.Keys.ToHashSet();
            Assert.True(english.SetEquals(keys),
                $"{language.Code}: missing [{string.Join(", ", english.Except(keys))}], extra [{string.Join(", ", keys.Except(english))}]");
        }
    }

    [Fact]
    public void No_text_is_empty()
    {
        var empty = Languages.SelectMany(language => language.Texts
            .Where(text => string.IsNullOrWhiteSpace(text.Value)).Select(text => $"{language.Code}:{text.Key}")).ToList();
        Assert.Empty(empty);
    }

    [Theory]
    [InlineData("nl")]
    [InlineData("en")]
    public void Every_category_and_asset_of_the_catalogue_has_a_name(string code)
    {
        LanguageFile language = Language(code);
        var missing = Catalog.Categories.Select(category => AssetCatalog.CategoryKey(category.Id))
            .Concat(Catalog.Assets.Select(asset => AssetCatalog.NameKey(asset.Id)))
            .Where(key => !language.Texts.ContainsKey(key)).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void The_category_names_are_our_own()
    {
        string[] notOurs = { "Items", "Light load", "Heavy load", "Operators", "Warning devices", "Walkways" };
        var found = Languages.SelectMany(language => Catalog.Categories
            .Select(category => language.Texts[AssetCatalog.CategoryKey(category.Id)])
            .Where(name => notOurs.Contains(name, StringComparer.OrdinalIgnoreCase))).ToList();
        Assert.Empty(found);
    }

    [Fact]
    public void Placeholders_match_those_of_English()
    {
        static string Holes(string text) =>
            string.Join(",", System.Text.RegularExpressions.Regex.Matches(text, @"\{\d+[^}]*\}").Select(m => m.Value).Distinct().Order());

        LanguageFile english = Language("en");
        var wrong = Languages.SelectMany(language => language.Texts
            .Where(text => english.Texts.TryGetValue(text.Key, out string? source) && Holes(source) != Holes(text.Value))
            .Select(text => $"{language.Code}:{text.Key}")).ToList();
        Assert.Empty(wrong);
    }

    [Fact]
    public void Search_finds_assets_by_their_name_in_the_active_language()
    {
        var english = new Strings(Languages, "en");
        var dutch = new Strings(Languages, "nl");

        Assert.Contains(Catalog.Search("turntable", strings: english), asset => asset.Id == "turntable");
        Assert.Contains(Catalog.Search("draaitafel", strings: dutch), asset => asset.Id == "turntable");
        Assert.Contains(Catalog.Search("Heavy conveyors", strings: english), asset => asset.Id == "roller_conveyor_2m");
        Assert.Contains(Catalog.Search("Zware banden", strings: dutch), asset => asset.Id == "roller_conveyor_2m");
        Assert.DoesNotContain(Catalog.Search("Zware banden", strings: english), asset => asset.Id == "roller_conveyor_2m");
    }

    [Fact]
    public void The_display_name_follows_the_language()
    {
        CatalogAsset turntable = Catalog.Get("turntable");

        Assert.Equal("Turntable", AssetCatalog.DisplayName(turntable, new Strings(Languages, "en")));
        Assert.Equal("Draaitafel", AssetCatalog.DisplayName(turntable, new Strings(Languages, "nl")));
        Assert.Equal("Draaitafel", AssetCatalog.DisplayName(turntable, Strings.Empty));
    }

    [Fact]
    public void A_new_scene_is_named_in_the_language_of_the_UI()
    {
        Assert.Equal("New scene", Scene.NewName(new Strings(Languages, "en")));
        Assert.Equal(Scene.FallbackName, Scene.NewName(new Strings(Languages, "nl")));
        Assert.Equal(Scene.FallbackName, Scene.NewName(Strings.Empty));
        Assert.Equal("Nieuwe scène", Scene.FallbackName);
    }

    [Fact]
    public void The_time_scale_warning_is_in_the_language_of_the_UI()
    {
        var sim = new SimController();
        sim.SetTimeScale(4.0);
        var english = new Strings(Languages, "en");

        Assert.Equal("External PLC runs in real time: its timers do not match at ×4", sim.TimeScaleWarning(linkConnected: true, english));
        Assert.Equal("Externe PLC loopt op echte tijd: timers kloppen niet bij ×4",
            sim.TimeScaleWarning(linkConnected: true, new Strings(Languages, "nl")));
        Assert.Null(sim.TimeScaleWarning(linkConnected: false, english));
    }

    [Fact]
    public void The_Dutch_welcome_and_about_texts_are_those_of_the_core()
    {
        LanguageFile dutch = Language("nl");

        Assert.Equal(FactorySim.Core.Settings.Welcome.Title, dutch.Texts["welcome.title"]);
        Assert.Equal(FactorySim.Core.Settings.Welcome.Intro, dutch.Texts["welcome.intro"]);
        for (int i = 0; i < FactorySim.Core.Settings.Welcome.Steps.Count; i++)
        {
            Assert.Equal(FactorySim.Core.Settings.Welcome.Steps[i], dutch.Texts[$"welcome.step{i + 1}"]);
        }

        Assert.Equal(FactorySim.Core.Settings.Welcome.Outro, dutch.Texts["welcome.outro"]);
        Assert.Equal(AppInfo.NetworkNote, dutch.Texts["about.network"]);
        Assert.Equal(AppInfo.TrademarkNote, dutch.Texts["about.trademark"]);
        Assert.Equal(AppInfo.LicenceNote, dutch.Texts["about.licence"]);
    }

    [Fact]
    public void Every_key_the_code_asks_for_is_in_English()
    {
        string root = FindRepoRoot();
        var pattern = new System.Text.RegularExpressions.Regex(@"(?<![A-Za-z0-9_])(?:T|TOr|Strings\.Or)\(""([a-z][a-z0-9_.]*)""");
        var english = Language("en").Texts;
        var missing = new[] { Path.Combine(root, "src", "FactorySim.App"), Path.Combine(root, "src", "FactorySim.Core") }
            .SelectMany(folder => Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !path.Contains($"{Path.DirectorySeparatorChar}.godot{Path.DirectorySeparatorChar}"))
            .SelectMany(path => pattern.Matches(File.ReadAllText(path)).Select(match => (File: Path.GetFileName(path), Key: match.Groups[1].Value)))
            .Where(use => !english.ContainsKey(use.Key))
            .Select(use => $"{use.File}: {use.Key}")
            .Distinct()
            .ToList();
        Assert.Empty(missing);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FactorySim.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("FactorySim.sln not found above the test directory.");
    }
}
