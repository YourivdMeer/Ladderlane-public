namespace FactorySim.Core.Tests;

/// <summary>Plan 40: a belt with a run command and a speed as a number, like a frequency drive.</summary>
public class ConveyorSpeedTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Without_a_number_it_is_the_same_as_the_two_bits(bool forward, bool reverse)
    {
        (ConveyorDirection direction, bool conflict) = ConveyorDrive.Direction(forward, reverse);

        var command = ConveyorDrive.Command(forward, reverse, null);

        Assert.Equal(direction, command.Direction);
        Assert.Equal(conflict, command.Conflict);
        Assert.Equal(1.0, command.Fraction);
    }

    [Fact]
    public void The_run_command_off_stands_still_at_full_speed()
    {
        var command = ConveyorDrive.Command(false, false, 100);

        Assert.Equal(ConveyorDirection.Stopped, command.Direction);
        Assert.False(command.Conflict);
    }

    [Theory]
    [InlineData(0, ConveyorDirection.Stopped, 0.0)]
    [InlineData(50, ConveyorDirection.Forward, 0.5)]
    [InlineData(100, ConveyorDirection.Forward, 1.0)]
    [InlineData(150, ConveyorDirection.Forward, 1.0)]
    [InlineData(-20, ConveyorDirection.Stopped, 0.0)]
    public void Forward_runs_at_the_number_clamped_to_0_to_100(int percent, ConveyorDirection expected, double fraction)
    {
        var command = ConveyorDrive.Command(true, false, percent);

        Assert.Equal(expected, command.Direction);
        Assert.Equal(fraction, command.Fraction, 6);
        Assert.False(command.Conflict);
    }

    [Fact]
    public void Reverse_runs_backwards_at_the_number()
    {
        var command = ConveyorDrive.Command(false, true, 30);

        Assert.Equal(ConveyorDirection.Backward, command.Direction);
        Assert.Equal(0.3, command.Fraction, 6);
        Assert.False(command.Conflict);
    }

    [Fact]
    public void Both_bits_on_is_a_conflict_whatever_the_number()
    {
        var command = ConveyorDrive.Command(true, true, 50);

        Assert.Equal(ConveyorDirection.Stopped, command.Direction);
        Assert.True(command.Conflict);

        Assert.True(ConveyorDrive.Command(true, true, 0).Conflict);
    }

    [Fact]
    public void The_top_of_the_range_is_100_percent()
    {
        Assert.Equal(100, ConveyorDrive.MaxSpeedPercent);
    }
}
