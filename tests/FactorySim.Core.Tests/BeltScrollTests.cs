namespace FactorySim.Core.Tests;

/// <summary>Plan 45, step 1: the rule that scrolls a belt texture and turns rollers, shared by straight and curved belts.</summary>
public class BeltScrollTests
{
    [Fact]
    public void The_texture_shifts_against_the_travel_direction_so_stripes_travel_with_the_items()
    {
        // 0.6 m/s over a 0.25 m period for 0.1 s is 0.24 of a repeat; shifting backwards wraps to 0.76.
        Assert.Equal(0.76, BeltScroll.Advance(0.0, 0.6, 0.25, 0.1), 9);
    }

    [Fact]
    public void After_one_second_it_has_shifted_2_point_4_periods()
    {
        Assert.Equal(0.6, BeltScroll.Advance(0.0, 0.6, 0.25, 1.0), 9);
    }

    [Fact]
    public void A_negative_speed_shifts_the_other_way()
    {
        Assert.Equal(0.24, BeltScroll.Advance(0.0, -0.6, 0.25, 0.1), 9);
    }

    [Theory]
    [InlineData(0.9, 0.6, 5.0)]
    [InlineData(0.1, -0.6, 7.3)]
    [InlineData(0.0, 0.0, 1.0)]
    [InlineData(0.5, 3.0, 0.016)]
    public void The_offset_stays_in_zero_to_one(double offset, double speed, double delta)
    {
        double result = BeltScroll.Advance(offset, speed, 0.25, delta);
        Assert.InRange(result, 0.0, 0.9999999999);
    }

    [Fact]
    public void A_belt_that_stands_still_does_not_move()
    {
        Assert.Equal(0.3, BeltScroll.Advance(0.3, 0.0, 0.25, 0.5), 9);
    }

    [Fact]
    public void Rollers_turn_by_speed_over_radius_with_a_minus_sign_like_the_straight_belt()
    {
        Assert.Equal(-0.6 / 0.06 * 0.1, RollerSpin.Angle(0.6, 0.06, 0.1), 9);
        Assert.Equal(0.6 / 0.06 * 0.1, RollerSpin.Angle(-0.6, 0.06, 0.1), 9);
    }

    [Fact]
    public void A_roller_without_a_radius_does_not_turn()
    {
        Assert.Equal(0.0, RollerSpin.Angle(0.6, 0.0, 0.1));
    }
}
