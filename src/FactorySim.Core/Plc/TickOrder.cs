using FactorySim.Core.Tags;

namespace FactorySim.Core.Plc;

/// <summary>The order of the end of a simulation tick, in one place so that the app and the tests run the same code.</summary>
public static class TickOrder
{
    /// <summary>
    /// Ends the tick: publishes the sensors and latches the outputs of the previous exchange (<see cref="TagStore.EndTick"/>);
    /// then, only when simulation time moved (<paramref name="ticked"/>) and the link is a lockstep link, one scan; then the new
    /// outputs are latched, so the parts act on them in this same tick.
    /// </summary>
    public static void EndTick(TagStore tags, IPlcLink? link, bool ticked)
    {
        tags.EndTick();
        if (ticked && link is ILockstepPlcLink lockstep)
        {
            lockstep.Scan();
            tags.LatchActuators();
        }
    }
}
