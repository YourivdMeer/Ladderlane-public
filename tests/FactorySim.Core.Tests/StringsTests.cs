using FactorySim.Core.Localization;

namespace FactorySim.Core.Tests;

/// <summary>Plan 36: UI texts by key, one JSON file per language, English as the fallback.</summary>
public class StringsTests
{
    private const string English = """{ "_name": "English", "toolbar.start": "Start", "status.items": "{0} items", "only.en": "Only English" }""";
    private const string Dutch = """{ "_name": "Nederlands", "toolbar.start": "Starten", "status.items": "{0} stuks" }""";

    private static Strings Make(string active) =>
        new(new[] { LanguageFile.Parse("en", English), LanguageFile.Parse("nl", Dutch) }, active);

    [Fact]
    public void A_key_gives_the_text_of_the_active_language()
    {
        Assert.Equal("Starten", Make("nl").T("toolbar.start"));
        Assert.Equal("Start", Make("en").T("toolbar.start"));
    }

    [Fact]
    public void A_key_missing_in_the_active_language_falls_back_to_English()
    {
        Assert.Equal("Only English", Make("nl").T("only.en"));
    }

    [Fact]
    public void A_key_missing_everywhere_gives_the_key_itself()
    {
        Assert.Equal("no.such.key", Make("nl").T("no.such.key"));
    }

    [Fact]
    public void Placeholders_are_filled_in()
    {
        Assert.Equal("3 stuks", Make("nl").T("status.items", 3));
    }

    [Fact]
    public void Numbers_are_written_the_way_of_the_language()
    {
        var files = new[] { LanguageFile.Parse("en", """{ "x": "{0:0.0} s" }"""), LanguageFile.Parse("nl", """{ "x": "{0:0.0} s" }""") };

        Assert.Equal("1,5 s", new Strings(files, "nl").T("x", 1.5));
        Assert.Equal("1.5 s", new Strings(files, "en").T("x", 1.5));
    }

    [Fact]
    public void A_bad_placeholder_does_not_crash()
    {
        var strings = new Strings(new[] { LanguageFile.Parse("en", """{ "x": "a {1} b" }""") }, "en");

        Assert.Equal("a {1} b", strings.T("x", 1));
    }

    [Fact]
    public void An_unknown_active_language_falls_back_to_English()
    {
        Strings strings = Make("fr");

        Assert.Equal("en", strings.Active);
        Assert.Equal("Start", strings.T("toolbar.start"));
    }

    [Fact]
    public void The_name_of_a_language_comes_from_the_name_field()
    {
        LanguageFile file = LanguageFile.Parse("nl", Dutch);

        Assert.Equal("Nederlands", file.Name);
        Assert.False(file.Texts.ContainsKey("_name"));
    }

    [Fact]
    public void A_file_without_a_name_uses_its_code()
    {
        Assert.Equal("de", LanguageFile.Parse("de", "{}").Name);
    }

    [Fact]
    public void Languages_are_listed_by_name()
    {
        Assert.Equal(new[] { "English", "Nederlands" }, Make("nl").Languages.Select(language => language.Name));
    }

    [Fact]
    public void A_third_language_is_only_a_file_in_the_folder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "fs-lang-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, "en.json"), English);
            File.WriteAllText(Path.Combine(folder, "nl.json"), Dutch);
            File.WriteAllText(Path.Combine(folder, "de.json"), """{ "_name": "Deutsch", "toolbar.start": "Starten (de)" }""");
            File.WriteAllText(Path.Combine(folder, "notes.txt"), "not a language");

            var strings = new Strings(LanguageFile.LoadFolder(folder), "de");

            Assert.Equal(new[] { "de", "en", "nl" }, strings.Languages.Select(language => language.Code).OrderBy(code => code));
            Assert.Equal("Starten (de)", strings.T("toolbar.start"));
            Assert.Equal("Only English", strings.T("only.en"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_broken_file_is_skipped()
    {
        Assert.Null(LanguageFile.TryParse("xx", "{ not json"));
    }

    [Theory]
    [InlineData(null, "en-US", "en")]
    [InlineData(null, "nl-NL", "nl")]
    [InlineData(null, "nl-BE", "nl")]
    [InlineData(null, "fr-FR", "nl")]
    [InlineData("en", "nl-NL", "en")]
    [InlineData("fr", "en-US", "en")]
    [InlineData("", "fr-FR", "nl")]
    public void The_start_language_is_the_saved_one_then_the_one_of_Windows_then_Dutch(string? saved, string culture, string expected)
    {
        Assert.Equal(expected, Strings.StartLanguage(saved, culture, new[] { "en", "nl" }));
    }

    [Fact]
    public void Without_languages_a_key_gives_itself()
    {
        Assert.Equal("toolbar.start", Strings.Empty.T("toolbar.start"));
    }

    [Fact]
    public void A_core_text_uses_the_language_file_when_it_has_the_key()
    {
        Assert.Equal("3 items", Make("en").TOr("status.items", "{0} dingen", 3));
        Assert.Equal("3 dingen", Make("en").TOr("no.such.key", "{0} dingen", 3));
        Assert.Equal("3 dingen", Strings.Empty.TOr("status.items", "{0} dingen", 3));
    }
}
