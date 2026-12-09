namespace FactorySim.Core.Iec;

/// <summary>
/// <c>F_TRIG</c>, the falling-edge detector (plan 79). <c>Q</c> is TRUE for one scan: the one in which <c>CLK</c> is FALSE and was TRUE in the scan before. Before
/// the first scan <c>CLK</c> counts as FALSE, so a <c>CLK</c> that is FALSE in the first scan is no edge.
/// </summary>
internal sealed class FTrigBlock : StandardBlock
{
    private const int Clk = 0, Q = 1, LastClk = 2;

    internal FTrigBlock()
        : base(
            "F_TRIG",
            Input("CLK", IecType.Bool),
            Output("Q", IecType.Bool),
            State("lastCLK", IecType.Bool))
    {
    }

    internal override void Run(PlcValue[] cells, int first, long tick)
    {
        bool clock = Bool(cells, first + Clk);
        Set(cells, first + Q, !clock && Bool(cells, first + LastClk));
        Set(cells, first + LastClk, clock);
    }
}
