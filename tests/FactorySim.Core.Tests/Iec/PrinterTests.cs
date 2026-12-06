using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 55: the printer. A program is parsed, printed and parsed again; the two trees must be the same.</summary>
public class PrinterTests
{
    private static string AcceptanceProgram() =>
        File.ReadAllText(Path.Combine(ParserTests.RepoRoot(), "codesys", "acceptatie", "PLC_PRG.st"));

    private static StUnit Parse(string source)
    {
        StParseResult<StUnit> result = StParser.ParseUnit(source, "PLC_PRG");
        Assert.Empty(result.Diagnostics);
        return result.Value;
    }

    private static void AssertRoundTrip(string source)
    {
        StUnit first = Parse(source);
        string printed = StPrinter.Print(first);
        StParseResult<StUnit> second = StParser.ParseUnit(printed, "PLC_PRG");
        Assert.True(second.Diagnostics.Count == 0, "The printed ST has messages:\n" + printed);
        string? difference = AstCompare.Difference(first, second.Value, "unit");
        Assert.True(difference is null, $"{difference}\n--- printed ---\n{printed}");
        Assert.Equal(printed, StPrinter.Print(second.Value));
    }

    private static string Expression(string text)
    {
        StUnit unit = Parse("VAR x : INT; END_VAR\nx := " + text + ";");
        var assignment = (AssignmentStatement)((Pou)unit.Pous[0]).Body[0];
        return StPrinter.Print(assignment.Value);
    }

    [Fact]
    public void The_acceptance_program_round_trips()
    {
        AssertRoundTrip(AcceptanceProgram());
    }

    [Fact]
    public void Every_kind_of_statement_round_trips()
    {
        AssertRoundTrip(
            "PROGRAM PLC_PRG\nVAR\n a, b : INT := 3;\n nCount : UDINT;\n tOn : TON;\n tLimit : TIME := T#1h30m;\n r : REAL := 1.5E3;\nEND_VAR\n"
            + "VAR_GLOBAL CONSTANT\n kMax : INT := 16#FF;\nEND_VAR\n"
            + "a := b + 1; ;\n"
            + "IF a > 0 AND NOT (b = 2) THEN a := 1; ELSIF a < 0 THEN a := 2; ELSE a := 3; END_IF\n"
            + "CASE a OF 1: b := 1; 2, 3: b := 2; 4..6: b := 3; -1: b := 4; ELSE b := 5; END_CASE\n"
            + "FOR a := 1 TO 10 BY 2 DO b := b + a; IF b > 20 THEN EXIT; END_IF END_FOR\n"
            + "WHILE a < 5 DO a := a + 1; END_WHILE\n"
            + "REPEAT a := a - 1; UNTIL a = 0 END_REPEAT\n"
            + "tOn(IN := TRUE, PT := T#3s); b := LIMIT(0, a, 100); IF tOn.Q THEN RETURN; END_IF\n");
    }

    [Theory]
    [InlineData("a - (b - c)")]
    [InlineData("a - b - c")]
    [InlineData("a + (b + c)")]
    [InlineData("(a + b) * c")]
    [InlineData("a + b * c")]
    [InlineData("2 ** 3 ** 2")]
    [InlineData("2 ** (3 ** 2)")]
    [InlineData("-2 ** 2")]
    [InlineData("(-2) ** 2")]
    [InlineData("2 ** -1")]
    [InlineData("a OR b AND c")]
    [InlineData("(a OR b) AND c")]
    [InlineData("a AND (b XOR c)")]
    [InlineData("NOT a = b")]
    [InlineData("NOT (a = b)")]
    [InlineData("a = (b = c)")]
    [InlineData("a - -b")]
    [InlineData("-(-a)")]
    [InlineData("NOT NOT a")]
    [InlineData("a MOD (b MOD c)")]
    [InlineData("f(a + 1, (b OR c) AND d)")]
    public void An_expression_is_printed_so_that_it_means_the_same(string text)
    {
        string printed = Expression(text);
        Assert.Equal(printed, Expression(printed));
        StUnit first = Parse("VAR x : INT; END_VAR\nx := " + text + ";");
        StUnit second = Parse("VAR x : INT; END_VAR\nx := " + printed + ";");
        Assert.True(AstCompare.Same(first, second), $"{text} printed as {printed}");
    }

    [Fact]
    public void Parentheses_are_only_where_they_are_needed()
    {
        Assert.Equal("a + b * c", Expression("a + (b * c)"));
        Assert.Equal("(a + b) * c", Expression("(a + b) * c"));
        Assert.Equal("a - (b - c)", Expression("a - (b - c)"));
        Assert.Equal("a - b - c", Expression("(a - b) - c"));
        Assert.Equal("a AND b", Expression("a & b"));
    }

    [Fact]
    public void Printing_is_in_a_fixed_layout()
    {
        const string expected =
            "PROGRAM PLC_PRG\n"
            + "VAR\n"
            + "    nStep : INT := 0;\n"
            + "END_VAR\n"
            + "\n"
            + "IF nStep = 0 THEN\n"
            + "    nStep := 10;\n"
            + "ELSE\n"
            + "    nStep := 0;\n"
            + "END_IF;\n"
            + "END_PROGRAM\n";
        string printed = StPrinter.Print(Parse("program PLC_PRG var nStep:INT:=0; end_var if nStep=0 then nStep:=10; else nStep:=0; end_if"));
        Assert.Equal(expected, printed);
    }

    [Fact]
    public void Two_programs_that_differ_only_in_an_ELSE_or_an_operator_are_not_the_same()
    {
        StUnit withElse = Parse("VAR x : INT; END_VAR\nIF x > 0 THEN x := 1; ELSE x := 2; END_IF");
        StUnit withoutElse = Parse("VAR x : INT; END_VAR\nIF x > 0 THEN x := 1; END_IF");
        StUnit otherOperator = Parse("VAR x : INT; END_VAR\nIF x >= 0 THEN x := 1; ELSE x := 2; END_IF");
        StUnit otherName = Parse("VAR y : INT; END_VAR\nIF y > 0 THEN y := 1; ELSE y := 2; END_IF");
        Assert.False(AstCompare.Same(withElse, withoutElse));
        Assert.False(AstCompare.Same(withElse, otherOperator));
        Assert.False(AstCompare.Same(withElse, otherName));
        Assert.True(AstCompare.Same(withElse, Parse("VAR x : INT; END_VAR\nif x > 0 then x := 1; else x := 2; end_if;")));
    }

    [Fact]
    public void Positions_do_not_count_in_the_comparison()
    {
        Assert.True(AstCompare.Same(
            Parse("VAR x : INT; END_VAR\nx := 1;"),
            Parse("\n\n   VAR   x : INT;\n END_VAR\n\n\n      x   :=   1 ;")));
    }

    [Fact]
    public void A_global_list_and_unsupported_parts_print_as_valid_ST()
    {
        string printed = StPrinter.Print(StParser.ParseUnit(
            "VAR_GLOBAL\n iStart AT %IX0.0 : BOOL;\nEND_VAR\n"
            + "FUNCTION_BLOCK FB_X\nVAR a : INT; END_VAR\nEND_FUNCTION_BLOCK\n"
            + "PROGRAM P\nVAR p : POINTER TO INT; n : INT; END_VAR\nn := 1;\nEND_PROGRAM").Value);
        StParseResult<StUnit> again = StParser.ParseUnit(printed);
        Assert.DoesNotContain(again.Diagnostics, d => d.Severity == IecSeverity.Error);
        Assert.Contains("iStart AT %IX0.0 : BOOL;", printed);
        Assert.Contains("(* not supported:", printed);
    }

    [Fact]
    public void Statements_and_declarations_can_be_printed_on_their_own()
    {
        StParseResult<IReadOnlyList<Statement>> body = StParser.ParseBody("IF a THEN b := 1; END_IF");
        Assert.Equal("IF a THEN\n    b := 1;\nEND_IF;\n", StPrinter.Print(body.Value));
        StParseResult<IReadOnlyList<VariableBlock>> blocks = StParser.ParseDeclarations("VAR RETAIN x : INT; END_VAR");
        Assert.Equal("VAR RETAIN\n    x : INT;\nEND_VAR\n", StPrinter.Print(blocks.Value));
    }
}
