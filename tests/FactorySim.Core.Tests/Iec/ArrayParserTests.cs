using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 78: the syntax of arrays, indices and bits: the tree, the messages for a mistake, the printer and the labels of the live view.</summary>
public class ArrayParserTests
{
    private static IReadOnlyList<VariableBlock> Declarations(string text)
    {
        StParseResult<IReadOnlyList<VariableBlock>> result = StParser.ParseDeclarations(text);
        Assert.Empty(result.Diagnostics);
        return result.Value;
    }

    private static IReadOnlyList<Statement> Body(string text)
    {
        StParseResult<IReadOnlyList<Statement>> result = StParser.ParseBody(text);
        Assert.Empty(result.Diagnostics);
        return result.Value;
    }

    private static Expression Value(string text) => Assert.IsType<AssignmentStatement>(Assert.Single(Body("x := " + text + ";"))).Value;

    [Theory]
    [InlineData("a : ARRAY [0..9] OF INT;", 1)]
    [InlineData("a : ARRAY[1..2, 1..3] OF REAL;", 2)]
    [InlineData("a : ARRAY [0..1, 0..1, 0..1] OF BOOL;", 3)]
    [InlineData("a : ARRAY [-5..cMax] OF Point;", 1)]
    public void An_array_type_has_its_dimensions_and_the_type_of_its_elements(string declaration, int dimensions)
    {
        VariableDeclaration variable = Assert.Single(Assert.Single(Declarations("VAR\n" + declaration + "\nEND_VAR")).Variables);
        var array = Assert.IsType<ArrayType>(variable.Type);
        Assert.Equal(dimensions, array.Dimensions.Count);
        Assert.IsType<NamedType>(array.Element);
    }

    [Fact]
    public void The_start_values_of_an_array_keep_their_repeat_counts()
    {
        VariableDeclaration variable = Assert.Single(Assert.Single(Declarations("VAR\na : ARRAY [0..9] OF INT := [1, 3(0), 2 + 3];\nEND_VAR")).Variables);
        var literal = Assert.IsType<ArrayLiteral>(variable.Initial);
        Assert.Equal(3, literal.Items.Count);
        Assert.Null(literal.Items[0].Count);
        Assert.NotNull(literal.Items[1].Count);
        Assert.IsType<BinaryExpression>(literal.Items[2].Value);
    }

    [Fact]
    public void A_name_with_an_index_is_an_access_and_a_name_without_one_stays_a_name()
    {
        Assert.IsType<NameExpression>(Value("IO.nSpeed"));
        var access = Assert.IsType<AccessExpression>(Value("a[i + 1]"));
        NameSegment segment = Assert.Single(access.Segments);
        Assert.Equal("a", segment.Name);
        Assert.IsType<BinaryExpression>(Assert.Single(segment.Indices!));
        Assert.Null(access.Bit);
    }

    [Fact]
    public void Indices_and_fields_can_follow_each_other_and_a_bit_comes_last()
    {
        var access = Assert.IsType<AccessExpression>(Value("m[i, 2].v[j].w.3"));
        Assert.Equal(new[] { "m", "v", "w" }, access.Segments.Select(s => s.Name));
        Assert.Equal(2, access.Segments[0].Indices!.Count);
        Assert.Single(access.Segments[1].Indices!);
        Assert.Null(access.Segments[2].Indices);
        Assert.Equal(3, access.Bit);

        var global = Assert.IsType<AccessExpression>(Value("IO.nIn.15"));
        Assert.Equal(new[] { "IO", "nIn" }, global.Segments.Select(s => s.Name));
        Assert.Equal(15, global.Bit);
    }

    [Fact]
    public void A_real_number_after_a_name_is_not_a_bit()
    {
        // 3.5 is one real number; a name followed by a point and a whole number is a bit
        var access = Assert.IsType<AccessExpression>(Value("w.0"));
        Assert.Equal(0, access.Bit);
        Assert.IsType<BinaryExpression>(Value("w + 3.5"));
    }

    [Theory]
    [InlineData("a[1 := 2;", IecCodes.Expected)]
    [InlineData("a[] := 2;", IecCodes.ExpressionExpected)]
    [InlineData("a[1][2] := 2;", IecCodes.UnexpectedToken)]
    [InlineData("w. := 2;", IecCodes.NameExpected)]
    public void A_mistake_in_an_index_or_a_bit_is_reported_where_it_is(string text, string code)
    {
        StParseResult<IReadOnlyList<Statement>> result = StParser.ParseBody(text);
        Assert.Contains(result.Diagnostics, d => d.Code == code);
        Assert.All(result.Diagnostics, d => Assert.Equal(1, d.Origin.Line));
    }

    [Theory]
    [InlineData("a : ARRAY [0..9] INT;")]
    [InlineData("a : ARRAY 0..9 OF INT;")]
    [InlineData("a : ARRAY [0..] OF INT;")]
    [InlineData("a : ARRAY [0..9] OF ;")]
    public void A_mistake_in_an_array_type_is_reported_and_the_next_variable_still_parses(string declaration)
    {
        StParseResult<IReadOnlyList<VariableBlock>> result = StParser.ParseDeclarations("VAR\n" + declaration + "\nn : INT;\nEND_VAR");
        Assert.NotEmpty(result.Diagnostics);
        Assert.Contains(Assert.Single(result.Value).Variables, v => v.Name == "n");
    }

    [Theory]
    [InlineData("VAR\n  a : ARRAY [0..3] OF INT := [1, 2, 3(0)];\n  m : ARRAY [1..2, 1..2] OF BOOL;\nEND_VAR\na[1] := m[i, 2].x;\nw.3 := a[a[0]];\n")]
    public void The_printer_gives_arrays_indices_and_bits_back_in_a_form_that_parses_to_the_same_tree(string source)
    {
        StParseResult<StUnit> first = StParser.ParseUnit(source, "PLC_PRG");
        Assert.Empty(first.Diagnostics);
        string printed = StPrinter.Print(first.Value);
        Assert.Contains("ARRAY [0..3] OF INT := [1, 2, 3(0)]", printed, StringComparison.Ordinal);
        Assert.Contains("a[1] := m[i, 2].x;", printed, StringComparison.Ordinal);
        Assert.Contains("w.3 := a[a[0]];", printed, StringComparison.Ordinal);
        StParseResult<StUnit> second = StParser.ParseUnit(printed, "PLC_PRG");
        Assert.Empty(second.Diagnostics);
        Assert.Null(AstCompare.Difference(first.Value, second.Value, "unit"));
    }

    [Fact]
    public void The_live_labels_name_an_element_with_fixed_indices_and_a_variable_for_a_bit_but_not_an_element_with_a_worked_out_index()
    {
        var lines = StWatch.VariablesPerLine("a[2] := b[i] + c[1, -1].x;\nw.3 := TRUE;\nd[n + 1] := 1;");
        Assert.Equal(new[] { "a[2]", "i", "c[1,-1].x" }, lines[1]);
        Assert.Equal(new[] { "w" }, lines[2]);
        Assert.Equal(new[] { "n" }, lines[3]);
    }
}
