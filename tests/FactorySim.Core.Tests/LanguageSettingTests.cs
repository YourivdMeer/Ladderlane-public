using FactorySim.Core.Settings;

namespace FactorySim.Core.Tests;

/// <summary>Plan 36: the chosen language is remembered with the other settings.</summary>
public class LanguageSettingTests
{
    [Fact]
    public void The_language_survives_a_round_trip()
    {
        var settings = new AppSettings { Language = "en" };

        Assert.Equal("en", AppSettings.FromPairs(settings.ToPairs()).Language);
    }

    [Fact]
    public void Without_a_choice_no_language_is_written()
    {
        var settings = new AppSettings();

        Assert.Null(AppSettings.FromPairs(settings.ToPairs()).Language);
        Assert.DoesNotContain("ui.language", settings.ToPairs().Keys);
    }

    [Fact]
    public void Another_language_is_a_change_of_the_settings()
    {
        var dutch = new AppSettings { Language = "nl" };

        Assert.False(dutch.SameAs(dutch with { Language = "en" }));
        Assert.True(dutch.SameAs(dutch with { Language = "nl" }));
    }
}
