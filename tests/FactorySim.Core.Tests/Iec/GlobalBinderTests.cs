using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 56, follow-up: global variables are checked like local ones, so a tree with an unknown type never binds silently.</summary>
public class GlobalBinderTests
{
    private static BindResult BindText(string globals, string program)
    {
        string source = globals + "\nPROGRAM P\n" + program + "\nEND_PROGRAM";
        StParseResult<StUnit> parsed = StParser.ParseUnit(source);
        Assert.Empty(parsed.Diagnostics);
        return IecBinder.Bind(parsed.Value);
    }

    private static List<string> Codes(BindResult result) => result.Diagnostics.Select(d => d.Code).ToList();

    [Theory]
    [InlineData("VAR_GLOBAL g : STRING; END_VAR", IecCodes.NotPlanned)]
    [InlineData("VAR_GLOBAL g : ARRAY[0..2] OF STRING; END_VAR", IecCodes.NotPlanned)]
    [InlineData("VAR_GLOBAL g : TON; END_VAR", IecCodes.NotYetSupported)]        // plan 79: TON is built in, but an instance in a list of global variables is not supported (as for a block of the project)
    [InlineData("VAR_GLOBAL g : RTC; END_VAR", IecCodes.StandardBlockLater)]
    [InlineData("VAR_GLOBAL g : NoSuchType; END_VAR", IecCodes.UnknownType)]
    public void A_global_of_a_type_that_is_not_supported_is_an_error_where_it_is_declared(string global, string code)
    {
        BindResult result = BindText(global, "VAR b : BOOL; END_VAR\nb := g;");
        Assert.Equal(1, result.Diagnostics.Count(d => d.Code == code));
        Assert.True(result.HasErrors);
    }

    [Fact]
    public void Writing_to_a_global_of_a_type_that_is_not_supported_is_an_error_too()
    {
        BindResult result = BindText("VAR_GLOBAL g : STRING; END_VAR", "g := 1;");
        Assert.True(result.HasErrors);
    }

    [Fact]
    public void A_constant_global_with_a_start_value_is_worked_out_like_a_local_constant()
    {
        BindResult result = BindText("VAR_GLOBAL CONSTANT cMax : INT := 10; END_VAR", "VAR n : INT; END_VAR\nn := cMax * 2;");
        Assert.Empty(result.Diagnostics);
        var assignment = Assert.IsType<BoundAssignment>(Assert.Single(result.Programs).Body[0]);
        Assert.Equal(20L, Assert.IsType<BoundConstant>(assignment.Value).Value);
    }

    [Fact]
    public void A_start_value_of_a_global_is_checked_and_kept()
    {
        BindResult result = BindText("VAR_GLOBAL nStart : INT := 7; END_VAR", "nStart := nStart + 1;");
        Assert.Empty(result.Diagnostics);
        Assert.Equal(7L, Assert.Single(result.Programs).Slots[0].Initial);
        Assert.Contains(IecCodes.LiteralOutOfRange, Codes(BindText("VAR_GLOBAL s : SINT := 300; END_VAR", "s := 1;")));
        Assert.Contains(IecCodes.NotConstant, Codes(BindText("VAR_GLOBAL CONSTANT c : INT; END_VAR", "")));
    }

    [Fact(Skip = "Known gap, see Afwijkingen in the design of C1: the checker of global start values does not see the globals before it.")]
    public void A_start_value_of_a_global_may_use_an_earlier_constant()
    {
        BindResult result = BindText("VAR_GLOBAL CONSTANT cMax : INT := 10; END_VAR VAR_GLOBAL nLimit : INT := cMax; END_VAR", "nLimit := 1;");
        Assert.Empty(result.Diagnostics);
    }
}
