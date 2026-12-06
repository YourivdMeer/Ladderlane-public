namespace FactorySim.Core.Plc;

/// <summary>
/// A link that has no thread of its own: the simulation scans it, once per tick, right after the tick's sensors were published
/// (see <see cref="TickOrder.EndTick"/>). The built-in PLC is such a link.
/// </summary>
public interface ILockstepPlcLink : IPlcLink
{
    /// <summary>One scan: the sensors of the tick that just ended go in, the outputs come out into the actuator inbox. Does nothing unless the link is started.</summary>
    void Scan();

    /// <summary>The scene was reset: a cold start. A link in RUN stays in RUN.</summary>
    void ColdStart();
}
