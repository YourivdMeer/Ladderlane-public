using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 76: <c>FUNCTION_BLOCK</c> in the parser and the printer.</summary>
public class FunctionBlockParserTests
{
    private const string Block =
        "FUNCTION_BLOCK Delay\n"
        + "VAR_INPUT bIn : BOOL; tDelay : TIME := T#1s; END_VAR\n"
        + "VAR_OUTPUT bOut : BOOL; END_VAR\n"
        + "VAR_IN_OUT nCount : INT; END_VAR\n"
        + "VAR nStep : INT; END_VAR\n"
        + "VAR_TEMP nTemp : INT; END_VAR\n"
        + "nTemp := nStep + 1;\n"
        + "bOut := bIn;\n"
        + "END_FUNCTION_BLOCK";

    [Fact]
    public void A_function_block_is_read_with_its_blocks_and_statements()
    {
        StParseResult<StUnit> result = StParser.ParseUnit(Block, "Delay");
        Assert.Empty(result.Diagnostics);
        var block = Assert.IsType<FunctionBlockPou>(Assert.Single(result.Value.Pous));
        Assert.Equal("Delay", block.Name);
        Assert.Equal(1, block.Origin.Line);
        Assert.Equal(
            new[] { VarKind.Input, VarKind.Output, VarKind.InOut, VarKind.Local, VarKind.Temp },
            block.Blocks.Select(b => b.Kind));
        Assert.Equal(2, block.Body.Count);
    }

    [Fact]
    public void A_block_and_a_program_in_one_text_are_two_units_in_the_order_of_the_text()
    {
        StParseResult<StUnit> result = StParser.ParseUnit(
            Block + "\nPROGRAM P\nVAR d : Delay; END_VAR\nd(bIn := TRUE);\nEND_PROGRAM\n");
        Assert.Empty(result.Diagnostics);
        Assert.IsType<FunctionBlockPou>(result.Value.Pous[0]);
        var program = Assert.IsType<Pou>(result.Value.Pous[1]);
        Assert.Equal("P", program.Name);
        Assert.Equal(2, result.Value.Pous.Count);
        Assert.Contains(program.Blocks.SelectMany(b => b.Variables), v => v.Name == "d" && v.Type is NamedType { Name: "Delay" });
    }

    [Fact]
    public void A_program_before_a_block_ends_where_the_block_starts()
    {
        StParseResult<StUnit> result = StParser.ParseUnit("PROGRAM P\nVAR x : INT; END_VAR\nx := 1;\n" + Block);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Value.Pous.Count);
        Assert.Single(Assert.IsType<Pou>(result.Value.Pous[0]).Body);
        Assert.IsType<FunctionBlockPou>(result.Value.Pous[1]);
    }

    [Fact]
    public void A_block_that_is_not_closed_is_reported_at_its_opening_word()
    {
        StParseResult<StUnit> result = StParser.ParseUnit("FUNCTION_BLOCK Open\nVAR x : INT; END_VAR\nx := 1;\n");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.MissingEnd, message.Code);
        Assert.Equal(1, message.Origin.Line);
        Assert.Equal("END_FUNCTION_BLOCK", message.Args[2]);
    }

    [Fact]
    public void A_block_without_a_name_is_a_syntax_error()
    {
        StParseResult<StUnit> result = StParser.ParseUnit("FUNCTION_BLOCK\nVAR x : INT; END_VAR\nEND_FUNCTION_BLOCK");
        Assert.Contains(result.Diagnostics, d => d.Code == IecCodes.NameExpected);
    }

    [Fact]
    public void The_two_parts_of_a_block_can_be_read_apart_like_the_two_panes_of_the_window()
    {
        Assert.Empty(StParser.ParseDeclarations("VAR_INPUT bIn : BOOL; END_VAR\nVAR_IN_OUT n : INT; END_VAR\nVAR_TEMP t : INT; END_VAR", "Delay").Diagnostics);
        Assert.Empty(StParser.ParseBody("IF bIn THEN n := n + 1; END_IF;\nRETURN;", "Delay").Diagnostics);
    }

    [Fact]
    public void A_block_prints_as_ST_and_reads_again_to_the_same_tree()
    {
        StUnit first = StParser.ParseUnit(Block + "\nPROGRAM P\nVAR d : Delay; END_VAR\nd(bIn := TRUE, nCount := 1);\nEND_PROGRAM\n").Value;
        string printed = StPrinter.Print(first);
        Assert.Contains("FUNCTION_BLOCK Delay", printed);
        Assert.Contains("END_FUNCTION_BLOCK", printed);
        StParseResult<StUnit> second = StParser.ParseUnit(printed);
        Assert.Empty(second.Diagnostics);
        Assert.True(AstCompare.Same(first, second.Value), AstCompare.Difference(first, second.Value, "unit"));
        Assert.Equal(printed, StPrinter.Print(second.Value));
    }
}
