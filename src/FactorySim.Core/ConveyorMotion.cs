namespace FactorySim.Core;

/// <summary>
/// What a belt with a speed tag really does (plan 40): the command from <see cref="ConveyorDrive.Command"/> sets a
/// target, the speed follows it with the ramp time. One per belt or bend, stepped on simulation time, so it stands
/// still in a pause and follows the time scale. The speed is a fraction of the set speed with a sign: negative is the
/// backward direction.
/// </summary>
public sealed class ConveyorMotion
{
    /// <summary>Seconds for 0 to 100 % and back; 0 follows the command at once.</summary>
    public double RampTime { get; set; }

    /// <summary>Where the speed is going: the share of the set speed with a sign.</summary>
    public double Target { get; private set; }

    /// <summary>The speed now, −1 to +1.</summary>
    public double Actual { get; private set; }

    /// <summary>The size of the speed now, 0 to 1.</summary>
    public double Fraction => Math.Abs(Actual);

    /// <summary>True while the belt moves, also while it runs down.</summary>
    public bool Running => Actual != 0.0;

    public bool Backward => Actual < 0.0;

    /// <summary>Sets the target; returns true when the speed changed (only without a ramp time).</summary>
    public bool Drive(ConveyorDirection direction, double fraction)
    {
        Target = direction switch
        {
            ConveyorDirection.Forward => Math.Clamp(fraction, 0.0, 1.0),
            ConveyorDirection.Backward => -Math.Clamp(fraction, 0.0, 1.0),
            _ => 0.0,
        };
        return Move(RampTime <= 0.0 ? Target : Actual);
    }

    /// <summary>Lets the speed follow the target for one step; returns true when it changed.</summary>
    public bool Step(double deltaSeconds) =>
        Actual != Target && Move(ConveyorRamp.Step(Actual, Target, RampTime, deltaSeconds));

    /// <summary>Stops at once, without a ramp (a reset of the scene).</summary>
    public void Halt()
    {
        Target = 0.0;
        Actual = 0.0;
    }

    private bool Move(double speed)
    {
        bool changed = speed != Actual;
        Actual = speed;
        return changed;
    }
}
