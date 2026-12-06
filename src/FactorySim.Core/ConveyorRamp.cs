namespace FactorySim.Core;

/// <summary>
/// The ramp of a belt with a speed tag (plan 40): the speed goes to its target in a straight line, 100 % per ramp
/// time, up and down. Speeds are fractions of the set speed with a sign for the direction, −1 to +1, so turning
/// round first brakes to a stop.
/// </summary>
public static class ConveyorRamp
{
    /// <summary>The speed after <paramref name="deltaSeconds"/>; a ramp time of 0 or less goes straight to the target.</summary>
    public static double Step(double current, double target, double rampTime, double deltaSeconds)
    {
        if (rampTime <= 0.0)
        {
            return target;
        }

        if (deltaSeconds <= 0.0)
        {
            return current;
        }

        double reach = deltaSeconds / rampTime;
        return Math.Abs(target - current) <= reach ? target : current + Math.Sign(target - current) * reach;
    }
}
