namespace FactorySim.Core.Iec;

/// <summary>
/// <c>TP</c>, the pulse timer (plan 79). A rising edge of <c>IN</c> starts a pulse: <c>Q</c> is TRUE for <c>PT</c>, from the scan of the edge up to, but not
/// including, the first scan in which that time is over. A rising edge during the pulse does not extend it, and <c>IN</c> going FALSE does not shorten it. <c>ET</c> counts
/// the pulse in whole milliseconds up to <c>PT</c>; after the pulse it stays at <c>PT</c> while <c>IN</c> is TRUE and is 0 once <c>IN</c> is FALSE.
/// </summary>
internal sealed class TpBlock : StandardBlock
{
    private const int In = 0, Pt = 1, Q = 2, Et = 3, LastIn = 4, Running = 5, StartTick = 6;

    internal TpBlock()
        : base(
            "TP",
            Input("IN", IecType.Bool),
            Input("PT", IecType.Time),
            Output("Q", IecType.Bool),
            Output("ET", IecType.Time),
            State("lastIN", IecType.Bool),
            State("running", IecType.Bool),
            State("startTick", IecType.Udint))
    {
    }

    internal override void Run(PlcValue[] cells, int first, long tick)
    {
        bool input = Bool(cells, first + In);
        bool rise = input && !Bool(cells, first + LastIn);
        Set(cells, first + LastIn, input);
        long preset = cells[first + Pt].I;

        if (Bool(cells, first + Running))
        {
            // a pulse is on: an edge now does not extend it and IN going FALSE does not shorten it
            long elapsed = tick - cells[first + StartTick].I;
            if (!Reached(elapsed, preset))
            {
                Set(cells, first + Q, true);
                Set(cells, first + Et, ElapsedMs(elapsed, preset));
                return;
            }

            Set(cells, first + Running, false);
            Set(cells, first + Q, false);
            Set(cells, first + Et, input ? Math.Max(0, preset) : 0L);
            return;
        }

        if (rise)
        {
            Set(cells, first + StartTick, tick);
            if (Reached(0, preset))
            {
                Set(cells, first + Q, false);                 // a pulse of no length
                Set(cells, first + Et, Math.Max(0, preset));
                return;
            }

            Set(cells, first + Running, true);
            Set(cells, first + Q, true);
            Set(cells, first + Et, 0L);
            return;
        }

        Set(cells, first + Q, false);
        if (!input)
        {
            Set(cells, first + Et, 0L);                       // while IN stays TRUE after a pulse, ET stays at PT
        }
    }
}
