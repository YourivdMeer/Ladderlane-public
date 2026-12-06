namespace FactorySim.Core.Tests;

/// <summary>Plan 40: what a belt with a speed tag really does, given what the PLC asks and the ramp time.</summary>
public class ConveyorMotionTests
{
    [Fact]
    public void A_new_belt_stands_still()
    {
        var motion = new ConveyorMotion();

        Assert.Equal(0.0, motion.Actual);
        Assert.False(motion.Running);
        Assert.False(motion.Backward);
        Assert.Equal(0.0, motion.Fraction);
    }

    [Fact]
    public void Without_a_ramp_time_it_follows_the_command_at_once()
    {
        var motion = new ConveyorMotion();

        Assert.True(motion.Drive(ConveyorDirection.Forward, 0.5));
        Assert.Equal(0.5, motion.Actual);
        Assert.True(motion.Running);
        Assert.False(motion.Backward);
        Assert.Equal(0.5, motion.Fraction);

        Assert.True(motion.Drive(ConveyorDirection.Backward, 0.3));
        Assert.Equal(-0.3, motion.Actual);
        Assert.True(motion.Backward);
        Assert.Equal(0.3, motion.Fraction);

        Assert.True(motion.Drive(ConveyorDirection.Stopped, 0.0));
        Assert.False(motion.Running);
        Assert.False(motion.Drive(ConveyorDirection.Stopped, 0.0));
    }

    [Fact]
    public void With_a_ramp_time_it_runs_up_in_a_straight_line()
    {
        var motion = new ConveyorMotion { RampTime = 2.0 };

        Assert.False(motion.Drive(ConveyorDirection.Forward, 1.0));
        Assert.Equal(0.0, motion.Actual);
        Assert.True(motion.Step(1.0));
        Assert.Equal(0.5, motion.Actual, 9);
        Assert.True(motion.Step(1.0));
        Assert.Equal(1.0, motion.Actual, 9);
        Assert.False(motion.Step(1.0));
    }

    [Fact]
    public void Stopping_runs_down_and_the_belt_counts_as_running_until_it_is_still()
    {
        var motion = new ConveyorMotion { RampTime = 2.0 };
        motion.Drive(ConveyorDirection.Forward, 1.0);
        motion.Step(2.0);

        motion.Drive(ConveyorDirection.Stopped, 0.0);
        motion.Step(1.0);

        Assert.Equal(0.5, motion.Actual, 9);
        Assert.True(motion.Running);
        motion.Step(1.0);
        Assert.False(motion.Running);
    }

    [Fact]
    public void Turning_round_first_brakes_to_a_stop()
    {
        var motion = new ConveyorMotion { RampTime = 2.0 };
        motion.Drive(ConveyorDirection.Forward, 0.4);
        motion.Step(2.0);
        Assert.Equal(0.4, motion.Actual, 9);

        motion.Drive(ConveyorDirection.Backward, 0.4);
        motion.Step(0.8);
        Assert.Equal(0.0, motion.Actual, 9);
        motion.Step(0.8);
        Assert.Equal(-0.4, motion.Actual, 9);
        Assert.True(motion.Backward);
    }

    [Fact]
    public void Halt_stops_at_once_whatever_the_ramp_time()
    {
        var motion = new ConveyorMotion { RampTime = 5.0 };
        motion.Drive(ConveyorDirection.Forward, 1.0);
        motion.Step(2.0);

        motion.Halt();

        Assert.Equal(0.0, motion.Actual);
        Assert.False(motion.Running);
        Assert.False(motion.Step(1.0));
    }
}
