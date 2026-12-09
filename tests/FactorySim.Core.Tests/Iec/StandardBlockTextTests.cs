using FactorySim.Core.Iec;
using FactorySim.Core.Localization;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 79: every standard block has a description in both languages, as a language key (<see cref="StandardBlocks.DescriptionKey"/>). The window of plan 81 shows it;
/// until then the texts are only kept here, in the language files, in words of our own.
/// </summary>
public class StandardBlockTextTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "lang");

    private static readonly IReadOnlyList<LanguageFile> Languages = LanguageFile.LoadFolder(Folder);

    public static IEnumerable<object[]> NamesAndLanguages() =>
        StandardBlockBindTests.Names.SelectMany(n => new[] { new object[] { n, "nl" }, new object[] { n, "en" } });

    [Fact]
    public void The_key_of_a_description_is_plcblock_name_description_in_capitals()
    {
        Assert.Equal("plcblock.TON.description", StandardBlocks.DescriptionKey("TON"));
        Assert.Equal("plcblock.R_TRIG.description", StandardBlocks.DescriptionKey("r_trig"));
    }

    [Theory]
    [MemberData(nameof(NamesAndLanguages))]
    public void Every_standard_block_has_a_description_in_each_language(string name, string language)
    {
        LanguageFile file = Languages.Single(l => l.Code == language);
        Assert.True(file.Texts.TryGetValue(StandardBlocks.DescriptionKey(name), out string? text), "missing: " + StandardBlocks.DescriptionKey(name));
        Assert.False(string.IsNullOrWhiteSpace(text));
        Assert.True(text!.Length >= 40, "a description says what the block does, not only its name");
    }

    [Theory]
    [MemberData(nameof(NamesAndLanguages))]
    public void A_description_names_every_parameter_of_the_block(string name, string language)
    {
        string text = Languages.Single(l => l.Code == language).Texts[StandardBlocks.DescriptionKey(name)];
        foreach (StandardMember member in StandardBlocks.Find(name)!.Members.Where(m => m.IsInterface))
        {
            Assert.Contains(member.Name, text);
        }
    }

    [Theory]
    [MemberData(nameof(NamesAndLanguages))]
    public void A_description_does_not_name_the_state_that_the_block_keeps_for_itself(string name, string language)
    {
        string text = Languages.Single(l => l.Code == language).Texts[StandardBlocks.DescriptionKey(name)];
        foreach (StandardMember member in StandardBlocks.Find(name)!.Members.Where(m => !m.IsInterface))
        {
            Assert.DoesNotContain(member.Name, text);
        }
    }

    [Fact]
    public void The_two_languages_have_different_texts_and_each_block_its_own()
    {
        LanguageFile dutch = Languages.Single(l => l.Code == "nl");
        LanguageFile english = Languages.Single(l => l.Code == "en");
        foreach (string name in StandardBlockBindTests.Names)
        {
            string key = StandardBlocks.DescriptionKey(name);
            Assert.NotEqual(dutch.Texts[key], english.Texts[key]);
        }

        Assert.Equal(StandardBlockBindTests.Names.Length, StandardBlockBindTests.Names.Select(n => dutch.Texts[StandardBlocks.DescriptionKey(n)]).Distinct().Count());
    }

    [Fact]
    public void There_is_no_description_of_a_block_that_does_not_exist()
    {
        foreach (LanguageFile file in Languages)
        {
            var keys = file.Texts.Keys.Where(k => k.StartsWith("plcblock.", StringComparison.Ordinal) && k.EndsWith(".description", StringComparison.Ordinal)).ToList();
            Assert.Equal(StandardBlocks.All.Count, keys.Count);
            Assert.All(keys, k => Assert.True(StandardBlocks.All.Any(b => StandardBlocks.DescriptionKey(b.Name) == k), k));
        }
    }
}
