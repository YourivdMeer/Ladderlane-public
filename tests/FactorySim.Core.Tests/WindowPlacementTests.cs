namespace FactorySim.Core.Tests;

public class WindowPlacementTests
{
    private static readonly PixelRect Main = new(0, 0, 1920, 1080);
    private static readonly PixelRect Second = new(1920, 0, 1920, 1080);

    [Fact]
    public void A_window_on_a_screen_stays_where_it_is()
    {
        var saved = new PixelRect(2100, 100, 600, 300);

        Assert.Equal(saved, WindowPlacement.Fit(saved, new[] { Main, Second }, Main));
    }

    [Fact]
    public void A_window_on_a_screen_that_is_gone_comes_back_centred_on_the_main_screen()
    {
        var saved = new PixelRect(2100, 100, 600, 300);

        PixelRect fitted = WindowPlacement.Fit(saved, new[] { Main }, Main);

        Assert.Equal(new PixelRect(660, 390, 600, 300), fitted);
    }

    [Fact]
    public void A_window_mostly_off_screen_comes_back_but_one_half_visible_stays()
    {
        Assert.Equal(new PixelRect(-300, 0, 600, 300), WindowPlacement.Fit(new PixelRect(-300, 0, 600, 300), new[] { Main }, Main));

        PixelRect fitted = WindowPlacement.Fit(new PixelRect(-500, 0, 600, 300), new[] { Main }, Main);

        Assert.Equal(new PixelRect(660, 390, 600, 300), fitted);
    }

    [Fact]
    public void A_window_larger_than_the_screen_is_shrunk()
    {
        PixelRect fitted = WindowPlacement.Fit(new PixelRect(5000, 0, 4000, 3000), new[] { Main }, Main);

        Assert.Equal(Main, fitted);
    }

    [Fact]
    public void Intersect_of_rectangles_that_do_not_touch_is_empty()
    {
        Assert.Equal(0, new PixelRect(0, 0, 10, 10).Intersect(new PixelRect(20, 20, 10, 10)).Area);
    }

    [Fact]
    public void The_first_time_the_programming_window_goes_to_the_other_screen()
    {
        PixelRect place = WindowPlacement.FirstPlace(new[] { Main, Second }, 0);

        Assert.Equal(1100, place.Width);
        Assert.Equal(760, place.Height);
        Assert.Equal(Second.X + (Second.Width - 1100) / 2, place.X);
        Assert.Equal(Second.Y + (Second.Height - 760) / 2, place.Y);
    }

    [Fact]
    public void The_first_time_with_the_main_window_on_the_second_screen_goes_to_the_first()
    {
        PixelRect place = WindowPlacement.FirstPlace(new[] { Main, Second }, 1);

        Assert.True(place.X >= Main.X && place.Right <= Main.Right);
    }

    [Fact]
    public void The_first_time_with_one_screen_is_the_right_half_of_that_screen()
    {
        Assert.Equal(new PixelRect(960, 0, 960, 1080), WindowPlacement.FirstPlace(new[] { Main }, 0));
    }

    [Fact]
    public void The_first_time_without_any_screen_or_with_a_bad_index_does_not_throw()
    {
        PixelRect none = WindowPlacement.FirstPlace(Array.Empty<PixelRect>(), 0);
        PixelRect bad = WindowPlacement.FirstPlace(new[] { Main }, 7);

        Assert.True(none.Width > 0 && none.Height > 0);
        Assert.Equal(new PixelRect(960, 0, 960, 1080), bad);
    }

    [Fact]
    public void The_first_place_survives_a_fit_unchanged()
    {
        PixelRect place = WindowPlacement.FirstPlace(new[] { Main, Second }, 0);

        Assert.Equal(place, WindowPlacement.Fit(place, new[] { Main, Second }, Main));
    }
}
