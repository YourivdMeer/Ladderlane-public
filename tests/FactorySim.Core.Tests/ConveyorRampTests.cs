namespace FactorySim.Core.Tests;

/// <summary>Plan 40, step 4b: the ramp of a belt, 100 % per ramp time, with a sign for the direction.</summary>
public class ConveyorRampTests
{
    [Theory]
    [InlineData(0.0, 1.0, 0.0)]
    [InlineData(0.8, -0.2, -1.0)]
    [InlineData(1.0, 0.0, 0.0)]
    public void A_ramp_time_of_zero_or_less_goes_straight_to_the_target(double current, double target, double rampTime)
    {
        Assert.Equal(target, ConveyorRamp.Step(current, target, rampTime, 0.01));
    }

    [Fact]
    public void Speeding_up_takes_the_ramp_time_for_the_whole_range_and_stops_at_the_target()
    {
        Assert.Equal(0.5, ConveyorRamp.Step(0.0, 1.0, 2.0, 1.0), 9);
        Assert.Equal(1.0, ConveyorRamp.Step(0.5, 1.0, 2.0, 1.0), 9);
        Assert.Equal(1.0, ConveyorRamp.Step(1.0, 1.0, 2.0, 1.0), 9);
        Assert.Equal(1.0, ConveyorRamp.Step(0.9, 1.0, 2.0, 5.0), 9);
    }

    [Fact]
    public void Slowing_down_goes_at_the_same_rate()
    {
        Assert.Equal(0.5, ConveyorRamp.Step(1.0, 0.0, 2.0, 1.0), 9);
        Assert.Equal(0.0, ConveyorRamp.Step(0.2, 0.0, 2.0, 1.0), 9);
    }

    [Fact]
    public void Changing_direction_passes_through_zero()
    {
        // 100 % per 2 s is 0,5 per second: −0,4 reaches 0 after 0,8 s and +0,4 after 1,6 s.
        double speed = -0.4;
        speed = ConveyorRamp.Step(speed, 0.4, 2.0, 0.8);
        Assert.Equal(0.0, speed, 9);
        speed = ConveyorRamp.Step(speed, 0.4, 2.0, 0.8);
        Assert.Equal(0.4, speed, 9);
    }

    [Fact]
    public void A_step_of_no_time_changes_nothing()
    {
        Assert.Equal(0.3, ConveyorRamp.Step(0.3, 1.0, 2.0, 0.0));
        Assert.Equal(0.3, ConveyorRamp.Step(0.3, 1.0, 2.0, -1.0));
    }
}
