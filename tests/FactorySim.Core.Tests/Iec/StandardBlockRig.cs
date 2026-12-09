using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 79: helpers for the tests of the standard blocks. A program is compiled from a declaration and a body, its inputs are plain variables, and it is scanned tick by tick.</summary>
internal static class StandardBlockRig
{
    /// <summary>One tick of the PLC clock is 1/120 s: <c>T#3S</c> is 360 ticks.</summary>
    public const int TicksPerSecond = PlcClock.TicksPerSecond;

    public static PlcProgram Compile(string declarations, string body, IReadOnlyList<ExternalSymbol>? externals = null)
    {
        StParseResult<IReadOnlyList<VariableBlock>> d = StParser.ParseDeclarations(declarations, "PLC_PRG");
        StParseResult<IReadOnlyList<Statement>> b = StParser.ParseBody(body, "PLC_PRG");
        Assert.Empty(d.Diagnostics);
        Assert.Empty(b.Diagnostics);
        BindResult result = IecBinder.BindPou("PLC_PRG", d.Value, b.Value, externals);
        Assert.False(result.HasErrors, string.Join("; ", result.Diagnostics.Select(m => m.Code + " " + m.Text)));
        return PlcProgram.From(result);
    }

    /// <summary>A program with one instance <c>t</c> of the block, called every scan with the inputs <c>bA</c>, <c>bB</c>, … and a preset <c>tPt</c>/<c>nPv</c> as the block needs them.</summary>
    public static PlcProgram Instance(string block, string call, string extraVariables = "") =>
        Compile("VAR\n  t : " + block + ";\n  bA : BOOL;\n  bB : BOOL;\n  bC : BOOL;\n  bD : BOOL;\n  tPt : TIME := T#3S;\n  nPv : INT := 3;\n" + extraVariables + "END_VAR", call);

    public static void Scans(this PlcProgram program, int count)
    {
        for (int i = 0; i < count; i++)
        {
            ScanResult result = program.Scan();
            Assert.True(result.Completed, result.Error?.Text);
        }
    }

    public static bool Bool(this PlcProgram program, string name) => (bool)program.Get(name)!;

    public static long Number(this PlcProgram program, string name) => Convert.ToInt64(program.Get(name));

    public static void Put(this PlcProgram program, string name, bool value) => program.Set(name, value);

    public static void Put(this PlcProgram program, string name, long value) => program.Set(name, value);
}
