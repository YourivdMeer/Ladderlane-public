namespace FactorySim.Core.Iec;

/// <summary>
/// <c>R_TRIG</c>, the rising-edge detector (plan 79). <c>Q</c> is TRUE for one scan: the one in which <c>CLK</c> is TRUE and was FALSE in the scan before. Before the
/// first scan <c>CLK</c> counts as FALSE, so a <c>CLK</c> that is already TRUE in the first scan is a rising edge.
/// </summary>
internal sealed class RTrigBlock : StandardBlock
{
    private const int Clk = 0, Q = 1, LastClk = 2;

    internal RTrigBlock()
        : base(
            "R_TRIG",
            Input("CLK", IecType.Bool),
            Output("Q", IecType.Bool),
            State("lastCLK", IecType.Bool))
    {
    }

    internal override void Run(PlcValue[] cells, int first, long tick)
    {
        bool clock = Bool(cells, first + Clk);
        Set(cells, first + Q, clock && !Bool(cells, first + LastClk));
        Set(cells, first + LastClk, clock);
    }
}
