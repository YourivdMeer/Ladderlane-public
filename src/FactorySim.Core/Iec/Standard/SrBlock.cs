namespace FactorySim.Core.Iec;

/// <summary>
/// <c>SR</c>, the latch in which set wins (plan 79). <c>S1</c> makes <c>Q1</c> TRUE, <c>R</c> makes it FALSE, and <c>Q1</c> keeps its value when both are FALSE. When
/// both are TRUE, <c>Q1</c> is TRUE.
/// </summary>
internal sealed class SrBlock : StandardBlock
{
    private const int S1 = 0, R = 1, Q1 = 2;

    internal SrBlock()
        : base(
            "SR",
            Input("S1", IecType.Bool),
            Input("R", IecType.Bool),
            Output("Q1", IecType.Bool))
    {
    }

    internal override void Run(PlcValue[] cells, int first, long tick)
    {
        bool value = Bool(cells, first + S1) || (!Bool(cells, first + R) && Bool(cells, first + Q1));
        Set(cells, first + Q1, value);
    }
}
