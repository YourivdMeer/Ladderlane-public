namespace FactorySim.Core.Iec;

/// <summary>
/// The time of the PLC: the number of ticks it has seen. Milliseconds = ticks x 1000 / 120 with whole numbers, so <c>T#3S</c> is
/// over after exactly 360 ticks and nothing adds up rounding errors.
/// </summary>
public sealed class PlcClock
{
    /// <summary>The ticks per second of the simulation.</summary>
    public const int TicksPerSecond = 120;

    public long Ticks { get; private set; }

    public long Milliseconds => Ticks * 1000 / TicksPerSecond;

    public void Advance(long ticks = 1) => Ticks += ticks;

    public void Reset() => Ticks = 0;
}
