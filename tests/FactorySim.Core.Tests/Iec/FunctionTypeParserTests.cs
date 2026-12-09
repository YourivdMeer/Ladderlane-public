using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 77: <c>FUNCTION</c> and <c>TYPE</c> (alias, enumeration, structure) in the parser and the printer.</summary>
public class FunctionTypeParserTests
{
    private const string Function =
        "FUNCTION Max3 : INT\n"
        + "VAR_INPUT a : INT; b : INT := 5; c : INT; END_VAR\n"
        + "VAR nBest : INT; END_VAR\n"
        + "nBest := a;\n"
        + "IF b > nBest THEN nBest := b; END_IF;\n"
        + "Max3 := nBest;\n"
        + "END_FUNCTION";

    private const string Types =
        "TYPE\n"
        + "  Speed : INT := 100;\n"
        + "  Color : (Red, Green := 5, Blue) := Green;\n"
        + "  Point :\n"
        + "  STRUCT\n"
        + "    x : INT;\n"
        + "    y, z : INT := 3;\n"
        + "    c : Color;\n"
        + "  END_STRUCT\n"
        + "  Line : STRUCT a : Point; b : Point; END_STRUCT;\n"
        + "END_TYPE";

    // ---- FUNCTION ----

    [Fact]
    public void A_function_is_read_with_its_return_type_its_blocks_and_its_statements()
    {
        StParseResult<StUnit> result = StParser.ParseUnit(Function, "Max3");
        Assert.Empty(result.Diagnostics);
        var function = Assert.IsType<FunctionPou>(Assert.Single(result.Value.Pous));
        Assert.Equal("Max3", function.Name);
        Assert.Equal("INT", Assert.IsType<NamedType>(function.ReturnType).Name);
        Assert.Equal(1, function.Origin.Line);
        Assert.Equal(new[] { VarKind.Input, VarKind.Local }, function.Blocks.Select(b => b.Kind));
        Assert.Equal(3, function.Body.Count);
    }

    [Fact]
    public void A_function_a_block_and_a_program_in_one_text_are_units_in_the_order_of_the_text()
    {
        StParseResult<StUnit> result = StParser.ParseUnit(
            "PROGRAM P\nVAR n : INT; END_VAR\nn := Max3(1, 2, 3);\nEND_PROGRAM\n" + Function + "\n"
            + "FUNCTION_BLOCK B\nVAR x : INT; END_VAR\nEND_FUNCTION_BLOCK\n");
        Assert.Empty(result.Diagnostics);
        Assert.Equal(3, result.Value.Pous.Count);
        Assert.IsType<Pou>(result.Value.Pous[0]);
        Assert.IsType<FunctionPou>(result.Value.Pous[1]);
        Assert.IsType<FunctionBlockPou>(result.Value.Pous[2]);
    }

    [Fact]
    public void A_function_without_a_return_type_or_a_name_is_a_syntax_error_and_the_rest_is_still_read()
    {
        StParseResult<StUnit> noType = StParser.ParseUnit("FUNCTION F\nVAR_INPUT a : INT; END_VAR\nF := a;\nEND_FUNCTION\nPROGRAM P\nEND_PROGRAM");
        Assert.Contains(noType.Diagnostics, d => d.Code == IecCodes.Expected && Equals(d.Args[0], ":"));
        Assert.Equal(2, noType.Value.Pous.Count);
        Assert.IsType<FunctionPou>(noType.Value.Pous[0]);

        StParseResult<StUnit> noName = StParser.ParseUnit("FUNCTION : INT\nEND_FUNCTION");
        Assert.Contains(noName.Diagnostics, d => d.Code == IecCodes.NameExpected);

        StParseResult<StUnit> missingType = StParser.ParseUnit("FUNCTION F :\nVAR_INPUT a : INT; END_VAR\nEND_FUNCTION");
        Assert.Contains(missingType.Diagnostics, d => d.Code == IecCodes.TypeExpected);
        Assert.IsType<FunctionPou>(Assert.Single(missingType.Value.Pous));
    }

    [Fact]
    public void A_function_that_is_not_closed_is_reported_at_its_opening_word()
    {
        StParseResult<StUnit> result = StParser.ParseUnit("FUNCTION F : INT\nF := 1;\n");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.MissingEnd, message.Code);
        Assert.Equal(1, message.Origin.Line);
        Assert.Equal("END_FUNCTION", message.Args[2]);
    }

    // ---- TYPE in a text ----

    [Fact]
    public void A_TYPE_block_is_read_as_one_unit_with_a_declaration_per_type()
    {
        StParseResult<StUnit> result = StParser.ParseUnit(Types);
        Assert.Empty(result.Diagnostics);
        var unit = Assert.IsType<TypePou>(Assert.Single(result.Value.Pous));
        Assert.Equal("Speed", unit.Name);
        Assert.Equal(new[] { "Speed", "Color", "Point", "Line" }, unit.Declarations.Select(d => d.Name));

        TypeDeclaration speed = unit.Declarations[0];
        Assert.Equal("INT", Assert.IsType<NamedType>(speed.Spec).Name);
        Assert.NotNull(speed.Initial);

        TypeDeclaration color = unit.Declarations[1];
        EnumType colorSpec = Assert.IsType<EnumType>(color.Spec);
        Assert.Equal(new[] { "Red", "Green", "Blue" }, colorSpec.Members.Select(m => m.Name));
        Assert.Null(colorSpec.Members[0].Value);
        Assert.NotNull(colorSpec.Members[1].Value);
        Assert.NotNull(color.Initial);

        StructType point = Assert.IsType<StructType>(unit.Declarations[2].Spec);
        Assert.Equal(new[] { "x", "y", "z", "c" }, point.Fields.Select(f => f.Name));
        Assert.Equal("Color", Assert.IsType<NamedType>(point.Fields[3].Type).Name);
        Assert.NotNull(point.Fields[1].Initial);

        StructType line = Assert.IsType<StructType>(unit.Declarations[3].Spec);
        Assert.Equal(2, line.Fields.Count);
    }

    [Fact]
    public void A_TYPE_in_the_layout_of_an_export_is_read_too()
    {
        // the layout of 03_fb_types.exp: the enumeration over several lines, the structure without a semicolon after END_STRUCT
        StParseResult<StUnit> result = StParser.ParseUnit(
            "TYPE eStap :\n(\n\tTRANSPORT,\n\tDUWEN,\n\tTERUG\n);\nEND_TYPE\n"
            + "TYPE stTellers :\nSTRUCT\n\tnLaag\t\t: UINT;\t\t\t(* dozen *)\n\tnHoog\t\t: UINT;\n\trAandeel\t: REAL;\nEND_STRUCT\nEND_TYPE\n");
        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Value.Pous.Count);
        Assert.Equal(3, Assert.IsType<EnumType>(Assert.IsType<TypePou>(result.Value.Pous[0]).Declarations[0].Spec).Members.Count);
        Assert.Equal(3, Assert.IsType<StructType>(Assert.IsType<TypePou>(result.Value.Pous[1]).Declarations[0].Spec).Fields.Count);
    }

    [Fact]
    public void An_array_as_the_type_of_a_TYPE_is_an_array_type_with_its_bounds_and_element_type()
    {
        StParseResult<StUnit> result = StParser.ParseUnit("TYPE Row : ARRAY [0..3] OF INT := [1, 2, 3, 4]; END_TYPE");
        Assert.Empty(result.Diagnostics);
        var unit = Assert.IsType<TypePou>(Assert.Single(result.Value.Pous));
        var array = Assert.IsType<ArrayType>(unit.Declarations[0].Spec);
        Assert.Single(array.Dimensions);
        Assert.Equal("INT", Assert.IsType<NamedType>(array.Element).Name);
        Assert.Equal(4, Assert.IsType<ArrayLiteral>(unit.Declarations[0].Initial).Items.Count);
    }

    [Theory]
    [InlineData("TYPE\nEND_TYPE")]
    [InlineData("TYPE A : INT;")]
    [InlineData("TYPE A : ; END_TYPE")]
    [InlineData("TYPE : INT; END_TYPE")]
    [InlineData("TYPE A : (; END_TYPE")]
    [InlineData("TYPE A : (a, ; END_TYPE")]
    [InlineData("TYPE A : STRUCT x : INT; END_TYPE")]
    [InlineData("TYPE A : STRUCT x : ; y : INT; END_STRUCT END_TYPE")]
    public void A_mistake_in_a_TYPE_does_not_stop_the_reading_of_the_next_unit(string broken)
    {
        StParseResult<StUnit> result = StParser.ParseUnit(broken + "\nPROGRAM P\nVAR x : INT; END_VAR\nx := 1;\nEND_PROGRAM");
        Assert.IsType<Pou>(result.Value.Pous[^1]);
        Assert.Equal("P", result.Value.Pous[^1].Name);
    }

    [Fact]
    public void An_empty_TYPE_is_fine_and_a_missing_END_TYPE_is_reported_at_the_opening_word()
    {
        Assert.Empty(StParser.ParseUnit("TYPE\nEND_TYPE").Diagnostics);
        IecDiagnostic message = Assert.Single(StParser.ParseUnit("TYPE A : INT;\n").Diagnostics);
        Assert.Equal(IecCodes.MissingEnd, message.Code);
        Assert.Equal("END_TYPE", message.Args[2]);
    }

    // ---- the text of one data type (a POU of the project) ----

    [Theory]
    [InlineData("INT", typeof(NamedType))]
    [InlineData("INT := 100", typeof(NamedType))]
    [InlineData("Point", typeof(NamedType))]
    [InlineData("(Red, Green := 2)", typeof(EnumType))]
    [InlineData("(Red, Green) := Green", typeof(EnumType))]
    [InlineData("STRUCT\n  x : INT;\nEND_STRUCT", typeof(StructType))]
    [InlineData("STRUCT x : INT; END_STRUCT;", typeof(StructType))]
    [InlineData("ARRAY [0..3] OF INT", typeof(ArrayType))]
    public void The_text_of_a_data_type_has_no_header_and_gives_one_declaration_named_after_the_POU(string text, Type spec)
    {
        StParseResult<TypeDeclaration> result = StParser.ParseTypeSpec(text, "T");
        Assert.Empty(result.Diagnostics);
        Assert.Equal("T", result.Value.Name);
        Assert.IsType(spec, result.Value.Spec);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("STRUCT x : INT;")]
    [InlineData("(")]
    [InlineData("INT INT")]
    [InlineData("INT :=")]
    public void A_broken_data_type_text_is_reported_and_still_gives_a_declaration(string text)
    {
        StParseResult<TypeDeclaration> result = StParser.ParseTypeSpec(text, "T");
        Assert.NotEmpty(result.Diagnostics);
        Assert.NotNull(result.Value);
        Assert.Equal("T", result.Value.Name);
    }

    [Fact]
    public void The_return_type_of_a_function_is_read_from_its_text()
    {
        StParseResult<TypeNode> result = StParser.ParseTypeName("REAL", "F");
        Assert.Empty(result.Diagnostics);
        Assert.Equal("REAL", Assert.IsType<NamedType>(result.Value).Name);
        Assert.NotEmpty(StParser.ParseTypeName("", "F").Diagnostics);
        Assert.NotEmpty(StParser.ParseTypeName("INT x", "F").Diagnostics);
        Assert.NotEmpty(StParser.ParseTypeName("1", "F").Diagnostics);
    }

    // ---- start values and inline types in a VAR block ----

    [Fact]
    public void A_structure_start_value_in_a_VAR_block_is_one_unsupported_expression_and_not_a_syntax_error()
    {
        StParseResult<IReadOnlyList<VariableBlock>> result = StParser.ParseDeclarations(
            "VAR\n  p : Point := (x := 1, y := 2);\n  n : INT := 4;\nEND_VAR");
        Assert.Empty(result.Diagnostics);
        List<VariableDeclaration> variables = result.Value.SelectMany(b => b.Variables).ToList();
        Assert.Equal("structure start value", Assert.IsType<UnsupportedExpression>(variables[0].Initial).Construct);
        Assert.NotNull(variables[1].Initial);
    }

    [Fact]
    public void A_STRUCT_or_an_enumeration_inside_a_VAR_block_is_still_an_unsupported_type_with_its_old_construct()
    {
        StParseResult<IReadOnlyList<VariableBlock>> result = StParser.ParseDeclarations("VAR\n  s : STRUCT x : INT; END_STRUCT;\n  e : (a, b);\nEND_VAR");
        Assert.Empty(result.Diagnostics);
        List<VariableDeclaration> variables = result.Value.SelectMany(b => b.Variables).ToList();
        Assert.Equal("STRUCT", Assert.IsType<UnsupportedType>(variables[0].Type).Construct);
        Assert.Equal("enumeration", Assert.IsType<UnsupportedType>(variables[1].Type).Construct);
    }

    // ---- the printer ----

    [Fact]
    public void A_function_and_the_types_print_as_ST_and_read_again_to_the_same_tree()
    {
        StUnit first = StParser.ParseUnit(
            Types + "\n" + Function + "\nPROGRAM P\nVAR n : INT; p : Point; END_VAR\nn := Max3(a := 1, b := 2, c := 3) + p.x;\nEND_PROGRAM\n").Value;
        string printed = StPrinter.Print(first);
        Assert.Contains("FUNCTION Max3 : INT", printed);
        Assert.Contains("END_FUNCTION", printed);
        Assert.Contains("TYPE", printed);
        Assert.Contains("END_TYPE", printed);
        Assert.Contains("Green := 5", printed);
        StParseResult<StUnit> second = StParser.ParseUnit(printed);
        Assert.Empty(second.Diagnostics);
        Assert.True(AstCompare.Same(first, second.Value), AstCompare.Difference(first, second.Value, "unit"));
        Assert.Equal(printed, StPrinter.Print(second.Value));
    }

    [Fact]
    public void No_prefix_of_a_text_with_functions_and_types_throws_or_hangs()
    {
        string source = Types + "\n" + Function + "\nPROGRAM P\nVAR p : Point := (x := 1); END_VAR\np.x := Max3(1, 2, 3);\nEND_PROGRAM\n";
        for (int length = 0; length <= source.Length; length++)
        {
            string prefix = source[..length];
            Assert.NotNull(StParser.ParseUnit(prefix).Value);
            Assert.NotNull(StParser.ParseTypeSpec(prefix, "T").Value);
            Assert.NotNull(StParser.ParseTypeName(prefix, "F").Value);
        }
    }
}
