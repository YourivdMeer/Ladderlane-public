namespace FactorySim.Core;

/// <summary>
/// A conveyor with two outputs (plan 12): one for forward and one for reverse. Both on is an error in the
/// PLC program: the belt stops and the scene reports the conflict. With a speed as a number (plan 40) the
/// bits stay the run command, like the run bit of a frequency drive, and the number sets how fast.
/// </summary>
public static class ConveyorDrive
{
    /// <summary>The top of the range of a speed tag: 100 % is the belt's set speed in m/s.</summary>
    public const int MaxSpeedPercent = 100;

    public static (ConveyorDirection Direction, bool Conflict) Direction(bool forward, bool reverse) =>
        (forward, reverse) switch
        {
            (true, true) => (ConveyorDirection.Stopped, true),
            (true, false) => (ConveyorDirection.Forward, false),
            (false, true) => (ConveyorDirection.Backward, false),
            _ => (ConveyorDirection.Stopped, false),
        };

    /// <summary>
    /// The direction from the two bits and the share of the set speed from the number (plan 40).
    /// <paramref name="speedPercent"/> is null for a belt without a speed tag: then the fraction is 1 and the
    /// result is that of <see cref="Direction"/>. A number is clamped to 0–100; at 0 the belt stands still
    /// without a conflict. Both bits on is a conflict whatever the number.
    /// </summary>
    public static (ConveyorDirection Direction, double Fraction, bool Conflict) Command(bool forward, bool reverse, int? speedPercent)
    {
        (ConveyorDirection direction, bool conflict) = Direction(forward, reverse);
        if (speedPercent is not int percent)
        {
            return (direction, 1.0, conflict);
        }

        double fraction = Math.Clamp(percent, 0, MaxSpeedPercent) / (double)MaxSpeedPercent;
        return (fraction > 0.0 ? direction : ConveyorDirection.Stopped, fraction, conflict);
    }
}
