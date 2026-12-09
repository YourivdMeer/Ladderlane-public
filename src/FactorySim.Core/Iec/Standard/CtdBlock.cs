namespace FactorySim.Core.Iec;

/// <summary>
/// <c>CTD</c>, the down counter (plan 79). Every rising edge of <c>CD</c> subtracts one from <c>CV</c>, which stops at the smallest <c>INT</c> (-32768) and does not
/// wrap. <c>LOAD</c> holds <c>CV</c> at <c>PV</c> and wins over a count. <c>Q</c> is TRUE while <c>CV</c> is 0 or less.
/// </summary>
internal sealed class CtdBlock : StandardBlock
{
    private const int Cd = 0, Load = 1, Pv = 2, Q = 3, Cv = 4, LastCd = 5;

    internal CtdBlock()
        : base(
            "CTD",
            Input("CD", IecType.Bool),
            Input("LOAD", IecType.Bool),
            Input("PV", IecType.Int),
            Output("Q", IecType.Bool),
            Output("CV", IecType.Int),
            State("lastCD", IecType.Bool))
    {
    }

    internal override void Run(PlcValue[] cells, int first, long tick)
    {
        bool down = Bool(cells, first + Cd);
        bool rise = down && !Bool(cells, first + LastCd);
        Set(cells, first + LastCd, down);

        long value = cells[first + Cv].I;
        if (Bool(cells, first + Load))
        {
            value = cells[first + Pv].I;
        }
        else if (rise && value > short.MinValue)
        {
            value--;
        }

        Set(cells, first + Cv, value);
        Set(cells, first + Q, value <= 0);
    }
}
