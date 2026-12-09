namespace FactorySim.Core.Iec;

/// <summary>
/// <c>CTU</c>, the up counter (plan 79). Every rising edge of <c>CU</c> adds one to <c>CV</c>, which stops at the largest <c>INT</c> (32767) and does not wrap.
/// <c>RESET</c> holds <c>CV</c> at 0 and wins over a count. <c>Q</c> is TRUE while <c>CV</c> is at least <c>PV</c>.
/// </summary>
internal sealed class CtuBlock : StandardBlock
{
    private const int Cu = 0, Reset = 1, Pv = 2, Q = 3, Cv = 4, LastCu = 5;

    internal CtuBlock()
        : base(
            "CTU",
            Input("CU", IecType.Bool),
            Input("RESET", IecType.Bool),
            Input("PV", IecType.Int),
            Output("Q", IecType.Bool),
            Output("CV", IecType.Int),
            State("lastCU", IecType.Bool))
    {
    }

    internal override void Run(PlcValue[] cells, int first, long tick)
    {
        bool up = Bool(cells, first + Cu);
        bool rise = up && !Bool(cells, first + LastCu);
        Set(cells, first + LastCu, up);

        long value = cells[first + Cv].I;
        if (Bool(cells, first + Reset))
        {
            value = 0;
        }
        else if (rise && value < short.MaxValue)
        {
            value++;
        }

        Set(cells, first + Cv, value);
        Set(cells, first + Q, value >= cells[first + Pv].I);
    }
}
