namespace FactorySim.Core.Iec;

/// <summary>
/// <c>TOF</c>, the off-delay timer (plan 79). <c>Q</c> is TRUE while <c>IN</c> is TRUE and stays TRUE for <c>PT</c> after <c>IN</c> became FALSE; it becomes FALSE
/// in the first scan in which that time is over. <c>ET</c> is 0 while <c>IN</c> is TRUE, counts from the moment <c>IN</c> became FALSE up to <c>PT</c>, and then stays
/// at <c>PT</c> until <c>IN</c> is TRUE again. A timer whose <c>IN</c> is FALSE from the start does not run: <c>Q</c> is FALSE and <c>ET</c> is 0.
/// </summary>
internal sealed class TofBlock : StandardBlock
{
    private const int In = 0, Pt = 1, Q = 2, Et = 3, LastIn = 4, Running = 5, StartTick = 6;

    internal TofBlock()
        : base(
            "TOF",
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
        bool wasTrue = Bool(cells, first + LastIn);
        Set(cells, first + LastIn, input);
        if (input)
        {
            Set(cells, first + Running, false);
            Set(cells, first + Q, true);
            Set(cells, first + Et, 0L);
            return;
        }

        if (wasTrue)
        {
            Set(cells, first + Running, true);               // the scan in which IN becomes FALSE starts the delay
            Set(cells, first + StartTick, tick);
        }

        if (!Bool(cells, first + Running))
        {
            Set(cells, first + Q, false);                     // IN has never been TRUE: nothing to delay
            Set(cells, first + Et, 0L);
            return;
        }

        long elapsed = tick - cells[first + StartTick].I;
        long preset = cells[first + Pt].I;
        Set(cells, first + Q, !Reached(elapsed, preset));
        Set(cells, first + Et, ElapsedMs(elapsed, preset));
    }
}
