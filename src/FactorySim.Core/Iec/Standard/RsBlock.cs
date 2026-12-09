namespace FactorySim.Core.Iec;

/// <summary>
/// <c>RS</c>, the latch in which reset wins (plan 79). <c>S</c> makes <c>Q1</c> TRUE, <c>R1</c> makes it FALSE, and <c>Q1</c> keeps its value when both are FALSE. When
/// both are TRUE, <c>Q1</c> is FALSE.
/// </summary>
internal sealed class RsBlock : StandardBlock
{
    private const int S = 0, R1 = 1, Q1 = 2;

    internal RsBlock()
        : base(
            "RS",
            Input("S", IecType.Bool),
            Input("R1", IecType.Bool),
            Output("Q1", IecType.Bool))
    {
    }

    internal override void Run(PlcValue[] cells, int first, long tick)
    {
        bool value = !Bool(cells, first + R1) && (Bool(cells, first + S) || Bool(cells, first + Q1));
        Set(cells, first + Q1, value);
    }
}
