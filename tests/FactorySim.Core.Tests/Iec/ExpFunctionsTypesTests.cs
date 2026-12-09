using System.Text;
using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 77: <c>03_fb_types.exp</c> has an enumeration, a structure, a function, a function block that uses all three and a program that reads a field of a structure
/// the block gives. The text goes through the parser and the binder as one unit (the layout of the file is ordinary ST with comments around it), and
/// the array in the block is bound like any other variable (plan 78).
/// </summary>
public class ExpFunctionsTypesTests
{
    private static string Text()
    {
        string dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "FactorySim.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return File.ReadAllText(Path.Combine(dir, "testdata", "v23-exp", "03_fb_types.exp"), Encoding.Latin1);
    }

    [Fact]
    public void The_file_parses_without_a_message_and_has_the_units_in_the_order_of_the_file()
    {
        StParseResult<StUnit> parsed = StParser.ParseUnit(Text());
        Assert.Empty(parsed.Diagnostics);
        Assert.Equal(
            new[] { typeof(TypePou), typeof(TypePou), typeof(FunctionPou), typeof(FunctionBlockPou), typeof(Pou) },
            parsed.Value.Pous.Select(p => p.GetType()));
        Assert.Equal("eStap", ((TypePou)parsed.Value.Pous[0]).Declarations.Single().Name);
        Assert.Equal(3, ((EnumType)((TypePou)parsed.Value.Pous[0]).Declarations.Single().Spec).Members.Count);
        Assert.Equal(3, ((StructType)((TypePou)parsed.Value.Pous[1]).Declarations.Single().Spec).Fields.Count);
        Assert.Equal("Aandeel", parsed.Value.Pous[2].Name);
    }

    [Fact]
    public void The_binder_binds_the_array_the_functions_and_the_types_without_an_error()
    {
        StParseResult<StUnit> parsed = StParser.ParseUnit(Text());
        BindResult result = IecBinder.Bind(parsed.Value);

        Assert.DoesNotContain(result.Diagnostics, d => d.Code is IecCodes.UnknownType or IecCodes.UnknownFunction or IecCodes.StructIsNoValue or IecCodes.EnumMismatch
            or IecCodes.StructTypeMismatch or IecCodes.NotConvertible or IecCodes.Recursion or IecCodes.DuplicateName);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is IecCodes.NotYetSupported or IecCodes.NotPlanned);
        Assert.Equal("Aandeel", Assert.Single(result.BoundFunctions).Name);
        Assert.Equal("FB_Sorteerder", Assert.Single(result.FunctionBlocks).Name);
        Assert.Contains(result.FunctionBlocks[0].Slots, s => s.Name == "stTel.nHoog" && s.StructName == "stTel");
        Assert.Equal(new[] { "aLaatste", "aLaatste[0]", "aLaatste[1]", "aLaatste[2]", "aLaatste[3]" }, result.FunctionBlocks[0].Slots.Where(s => s.Name.StartsWith("aLaatste", StringComparison.Ordinal)).Select(s => s.Name));
        IecDiagnostic[] errors = result.Diagnostics.Where(d => d.Severity == IecSeverity.Error).ToArray();
        Assert.True(errors.Length == 0, string.Join("; ", errors.Select(d => d.Code + " " + d.Text)));
    }

    [Fact]
    public void The_function_the_enumeration_and_the_array_run()
    {
        // the structure is an output of the block and the program reads it through the instance; the block keeps the last four boxes in its array
        BindResult result = IecBinder.Bind(StParser.ParseUnit(Text()).Value);
        IecDiagnostic[] errors = result.Diagnostics.Where(d => d.Severity == IecSeverity.Error).ToArray();
        Assert.True(errors.Length == 0, string.Join("; ", errors.Select(d => d.Code + " " + d.Text)));

        PlcProgram program = PlcProgram.From(result, "PLC_PRG");
        program.Set("iSimRunning", true);
        program.Set("iStart", true);
        Assert.True(program.Scan().Completed);
        Assert.Equal(true, program.Get("bRun"));

        // a high box at the pusher with the pusher back: the block (an enumeration in a CASE) goes to pushing, and counts the box in its structure
        program.Set("iAtPusher", true);
        program.Set("iHighBox", true);
        program.Set("iPusherBack", true);
        Assert.True(program.Scan().Completed);
        Assert.True(program.Scan().Completed);
        Assert.Equal(true, program.Get("oPusher"));
        Assert.Equal(false, program.Get("oConveyor"));
        Assert.Equal(true, program.Get("fbSort.aLaatste[0]"));          // the high box is the newest of the last four
        Assert.Equal(false, program.Get("fbSort.aLaatste[1]"));
        program.Set("iPusherFront", true);
        Assert.True(program.Scan().Completed);
        Assert.Equal(1L, program.Get("fbSort.stTel.nHoog"));
        Assert.Equal(0L, program.Get("fbSort.stTel.nLaag"));
        Assert.Equal(100.0, program.Get("fbSort.stTel.rAandeel"));       // the function Aandeel
        Assert.Equal(1L, program.Get("wHoog"));
        Assert.Equal(false, program.Get("oPusher"));
    }
}
