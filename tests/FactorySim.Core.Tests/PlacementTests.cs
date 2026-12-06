using FactorySim.Core.Scenes;

namespace FactorySim.Core.Tests;

/// <summary>Plan 41: the rules of placing in Grid and in Free mode.</summary>
public class PlacementTests
{
    [Theory]
    [InlineData(0.37, 0.25)]
    [InlineData(-0.13, -0.25)]
    [InlineData(0.0, 0.0)]
    [InlineData(1.9, 2.0)]
    public void Grid_snaps_to_a_quarter_metre_like_Scene_Snap(double value, double expected)
    {
        Assert.Equal(expected, Placement.Align(value, PlacementMode.Grid));
        Assert.Equal(Scene.Snap(value), Placement.Align(value, PlacementMode.Grid));
    }

    [Fact]
    public void Free_rounds_to_the_millimetre_and_never_gives_minus_zero()
    {
        Assert.Equal(0.37, Placement.Align(0.37049, PlacementMode.Free));
        Assert.Equal(-1.234, Placement.Align(-1.2344, PlacementMode.Free));
        double zero = Placement.Align(-0.0004, PlacementMode.Free);
        Assert.Equal(0.0, zero);
        Assert.False(double.IsNegative(zero));
    }

    [Theory]
    [InlineData(0.37, 0.5, 0.5)]
    [InlineData(0.37, 0.1, 0.4)]
    [InlineData(0.26, 0.1, 0.3)]
    [InlineData(0.6, 1.0, 1.0)]
    [InlineData(0.37, 1.0, 0.0)]
    [InlineData(-0.8, 0.5, -1.0)]
    public void Grid_follows_the_size_of_the_grid_and_gives_exact_numbers(double value, double grid, double expected)
    {
        // 0,37 on a grid of 0,1 must be 0,4 and not 0,4000000000000001.
        Assert.Equal(expected, Placement.Align(value, PlacementMode.Grid, grid));
    }

    [Theory]
    [InlineData(37.0, 30.0)]
    [InlineData(38.0, 45.0)]
    [InlineData(352.0, 345.0)]
    [InlineData(352.6, 0.0)]
    [InlineData(365.0, 0.0)]
    [InlineData(-10.0, 345.0)]
    public void Grid_turns_in_steps_of_15_degrees_between_0_and_360(double degrees, double expected)
    {
        Assert.Equal(expected, Placement.AlignYaw(degrees, PlacementMode.Grid));
    }

    [Theory]
    [InlineData(37.4, 37.0)]
    [InlineData(37.6, 38.0)]
    [InlineData(365.0, 5.0)]
    [InlineData(359.6, 0.0)]
    [InlineData(-10.0, 350.0)]
    [InlineData(0.0, 0.0)]
    public void Free_turns_in_whole_degrees_between_0_and_360(double degrees, double expected)
    {
        double result = Placement.AlignYaw(degrees, PlacementMode.Free);

        Assert.Equal(expected, result);
        Assert.InRange(result, 0.0, 359.999);
        Assert.False(double.IsNegative(result));
    }

    [Fact]
    public void The_fields_step_per_mode()
    {
        Assert.Equal(0.001, Placement.ValueStep);
        Assert.Equal(1.0, Placement.YawValueStep);
        Assert.Equal(0.25, Placement.ArrowStep(PlacementMode.Grid, 0.25));
        Assert.Equal(0.5, Placement.ArrowStep(PlacementMode.Grid, 0.5));
        Assert.Equal(0.01, Placement.ArrowStep(PlacementMode.Free, 0.5));
        Assert.Equal(15.0, Placement.YawArrowStep(PlacementMode.Grid));
        Assert.Equal(1.0, Placement.YawArrowStep(PlacementMode.Free));
    }

    [Theory]
    [InlineData("free", PlacementMode.Free)]
    [InlineData("grid", PlacementMode.Grid)]
    [InlineData("", PlacementMode.Grid)]
    [InlineData(null, PlacementMode.Grid)]
    [InlineData("vrij", PlacementMode.Grid)]
    [InlineData("1", PlacementMode.Grid)]
    public void Only_the_word_free_gives_free(string? text, PlacementMode expected)
    {
        Assert.Equal(expected, Placement.Parse(text));
    }

    [Fact]
    public void The_mode_goes_to_text_and_back()
    {
        Assert.Equal("free", Placement.ToText(PlacementMode.Free));
        Assert.Equal("grid", Placement.ToText(PlacementMode.Grid));
        Assert.Equal(PlacementMode.Free, Placement.Parse(Placement.ToText(PlacementMode.Free)));
    }

    [Fact]
    public void The_sizes_of_the_grid_are_four_and_a_quarter_metre_is_the_default()
    {
        Assert.Equal(new[] { 0.1, 0.25, 0.5, 1.0 }, Placement.GridSizes);
        Assert.Equal(0.25, Scene.GridStep);
    }

    [Theory]
    [InlineData("0.1", 0.1)]
    [InlineData("0.25", 0.25)]
    [InlineData("0.5", 0.5)]
    [InlineData("1", 1.0)]
    [InlineData("0.3", 0.25)]
    [InlineData("0,3", 0.25)]
    [InlineData("0,5", 0.25)]
    [InlineData("x", 0.25)]
    [InlineData("", 0.25)]
    [InlineData(null, 0.25)]
    public void Only_the_four_sizes_are_known_and_anything_else_is_a_quarter_metre(string? text, double expected)
    {
        Assert.Equal(expected, Placement.ParseGrid(text));
    }

    [Fact]
    public void A_size_of_the_grid_goes_to_text_with_a_point_and_back()
    {
        foreach (double size in Placement.GridSizes)
        {
            Assert.Equal(size, Placement.ParseGrid(Placement.GridText(size)));
        }

        Assert.Equal("0.5", Placement.GridText(0.5));
    }
}
