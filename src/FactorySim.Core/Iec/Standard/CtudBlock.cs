namespace FactorySim.Core.Iec;

/// <summary>
/// <c>CTUD</c>, the up and down counter (plan 79). A rising edge of <c>CU</c> adds one to <c>CV</c> and a rising edge of <c>CD</c> subtracts one; both edges in the same
/// scan cancel. <c>CV</c> stops at the ends of <c>INT</c> and does not wrap. <c>RESET</c> holds <c>CV</c> at 0 and wins over <c>LOAD</c>, which holds it at <c>PV</c>;
/// both win over a count. <c>QU</c> is TRUE while <c>CV</c> is at least <c>PV</c>, <c>QD</c> while <c>CV</c> is 0 or less.
/// </summary>
internal sealed class CtudBlock : StandardBlock
{
    private const int Cu = 0, Cd = 1, Reset = 2, Load = 3, Pv = 4, Qu = 5, Qd = 6, Cv = 7, LastCu = 8, LastCd = 9;

    internal CtudBlock()
        : base(
            "CTUD",
            Input("CU", IecType.Bool),
            Input("CD", IecType.Bool),
            Input("RESET", IecType.Bool),
            Input("LOAD", IecType.Bool),
            Input("PV", IecType.Int),
            Output("QU", IecType.Bool),
            Output("QD", IecType.Bool),
            Output("CV", IecType.Int),
            State("lastCU", IecType.Bool),
            State("lastCD", IecType.Bool))
    {
    }

    internal override void Run(PlcValue[] cells, int first, long tick)
    {
        bool up = Bool(cells, first + Cu);
        bool down = Bool(cells, first + Cd);
        bool riseUp = up && !Bool(cells, first + LastCu);
        bool riseDown = down && !Bool(cells, first + LastCd);
        Set(cells, first + LastCu, up);
        Set(cells, first + LastCd, down);

        long value = cells[first + Cv].I;
        if (Bool(cells, first + Reset))
        {
            value = 0;
        }
        else if (Bool(cells, first + Load))
        {
            value = cells[first + Pv].I;
        }
        else if (riseUp && !riseDown && value < short.MaxValue)
        {
            value++;
        }
        else if (riseDown && !riseUp && value > short.MinValue)
        {
            value--;
        }

        Set(cells, first + Cv, value);
        Set(cells, first + Qu, value >= cells[first + Pv].I);
        Set(cells, first + Qd, value <= 0);
    }
}
