namespace FactorySim.Core.Iec;

/// <summary>
/// <c>TON</c>, the on-delay timer (plan 79). <c>Q</c> becomes TRUE in the first scan in which <c>IN</c> has been TRUE for <c>PT</c>; <c>ET</c> counts the whole
/// milliseconds since <c>IN</c> became TRUE and stops at <c>PT</c>. When <c>IN</c> is FALSE, <c>Q</c> is FALSE and <c>ET</c> is 0. <c>PT</c> is read in every scan, so a
/// change of <c>PT</c> while the timer runs applies at once.
/// </summary>
internal sealed class TonBlock : StandardBlock
{
    private const int In = 0, Pt = 1, Q = 2, Et = 3, LastIn = 4, StartTick = 5;

    internal TonBlock()
        : base(
            "TON",
            Input("IN", IecType.Bool),
            Input("PT", IecType.Time),
            Output("Q", IecType.Bool),
            Output("ET", IecType.Time),
            State("lastIN", IecType.Bool),
            State("startTick", IecType.Udint))
    {
    }

    internal override void Run(PlcValue[] cells, int first, long tick)
    {
        bool input = Bool(cells, first + In);
        if (!input)
        {
            Set(cells, first + Q, false);
            Set(cells, first + Et, 0L);
            Set(cells, first + LastIn, false);
            return;
        }

        if (!Bool(cells, first + LastIn))
        {
            Set(cells, first + StartTick, tick);             // the scan in which IN becomes TRUE is the start of the time
        }

        long elapsed = tick - cells[first + StartTick].I;
        long preset = cells[first + Pt].I;
        Set(cells, first + Q, Reached(elapsed, preset));
        Set(cells, first + Et, ElapsedMs(elapsed, preset));
        Set(cells, first + LastIn, true);
    }
}
