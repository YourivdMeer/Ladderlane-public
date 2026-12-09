using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 77: functions of the project, bound and run from a text.</summary>
public class FunctionRunTests
{
    private const string Max3 =
        "FUNCTION Max3 : INT\n"
        + "VAR_INPUT a : INT; b : INT := 7; c : INT; END_VAR\n"
        + "VAR m : INT; END_VAR\n"
        + "m := a;\nIF b > m THEN m := b; END_IF;\nIF c > m THEN m := c; END_IF;\nMax3 := m;\n"
        + "END_FUNCTION\n";

    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool, false, null, true),
        new("IO", "oLamp", IecType.Bool),
        new("IO", "nCount", IecType.Int),
    };

    private static BindResult Bind(string source, params ExternalSymbol[] externals)
    {
        StParseResult<StUnit> parsed = StParser.ParseUnit(source);
        Assert.Empty(parsed.Diagnostics);
        return IecBinder.Bind(parsed.Value, externals);
    }

    private static PlcProgram Compile(string source, params ExternalSymbol[] externals)
    {
        BindResult result = Bind(source, externals);
        Assert.False(result.HasErrors, string.Join("; ", result.Diagnostics.Select(m => m.Code + " " + m.Text)));
        return PlcProgram.From(result);
    }

    private static IReadOnlyList<string> Codes(string source, params ExternalSymbol[] externals) =>
        Bind(source, externals).Diagnostics.Select(d => d.Code).ToList();

    private static string Program(string declaration, string body) => "PROGRAM P\nVAR\n" + declaration + "\nEND_VAR\n" + body + "\nEND_PROGRAM\n";

    private static PlcProgram Scans(PlcProgram program, int count)
    {
        for (int i = 0; i < count; i++)
        {
            ScanResult scan = program.Scan();
            Assert.True(scan.Completed, scan.Error?.Text);
        }

        return program;
    }

    [Fact]
    public void A_function_called_with_its_values_in_order_gives_its_value()
    {
        PlcProgram program = Compile(Max3 + Program("n : INT; m : INT;", "n := Max3(4, 9, 2);\nm := Max3(1, 2, 3) + Max3(10, 0, 5);"));
        Scans(program, 1);
        Assert.Equal(9L, program.Get("n"));
        Assert.Equal(13L, program.Get("m"));
    }

    [Fact]
    public void A_function_called_with_names_takes_them_in_any_order_and_a_parameter_that_is_left_out_has_its_start_value()
    {
        PlcProgram program = Compile(Max3 + Program("n : INT; m : INT;", "n := Max3(c := 3, a := 1);\nm := Max3(c := 3, a := 1, b := 8);"));
        Scans(program, 1);
        Assert.Equal(7L, program.Get("n"));                // b was left out and is 7
        Assert.Equal(8L, program.Get("m"));
    }

    [Fact]
    public void The_names_are_not_case_sensitive_and_a_call_can_be_a_statement()
    {
        PlcProgram program = Compile(Max3 + Program("n : INT;", "n := MAX3(A := 1, B := 2, C := 5);\nmax3(1, 2, 3);"));
        Scans(program, 1);
        Assert.Equal(5L, program.Get("n"));
    }

    [Fact]
    public void A_function_keeps_nothing_between_calls()
    {
        string counter = "FUNCTION Count : INT\nVAR n : INT; END_VAR\nn := n + 1;\nCount := n;\nEND_FUNCTION\n";
        PlcProgram program = Compile(counter + Program("a : INT; b : INT;", "a := Count();\nb := Count() + Count();"));
        Scans(program, 3);
        Assert.Equal(1L, program.Get("a"));
        Assert.Equal(2L, program.Get("b"));
    }

    [Fact]
    public void A_function_that_gives_no_value_gives_the_start_value_of_its_type()
    {
        PlcProgram program = Compile(
            "TYPE Mode : (Off := 3, On := 4); END_TYPE\n"
            + "FUNCTION Nothing : INT\nEND_FUNCTION\nFUNCTION Which : Mode\nEND_FUNCTION\n"
            + Program("n : INT := 5; m : Mode := On;", "n := Nothing();\nm := Which();"));
        Scans(program, 1);
        Assert.Equal(0L, program.Get("n"));
        Assert.Equal(3L, program.Get("m"));
    }

    [Fact]
    public void A_call_inside_an_argument_and_a_function_that_calls_another_work()
    {
        string source =
            Max3
            + "FUNCTION Twice : INT\nVAR_INPUT x : INT; END_VAR\nTwice := Max3(x, x + 1, 0) * 2;\nEND_FUNCTION\n"
            + Program("n : INT;", "n := Max3(Twice(1), Max3(1, 2, 3), Twice(Twice(1)));");
        PlcProgram program = Compile(source);
        Scans(program, 1);
        Assert.Equal(10L, program.Get("n"));               // Max3(Twice(1) = 4, Max3(1, 2, 3) = 3, Twice(4) = 10)
    }

    [Fact]
    public void The_values_go_into_the_type_of_the_parameter_and_the_value_into_the_type_of_the_function()
    {
        string source =
            "FUNCTION Half : REAL\nVAR_INPUT x : REAL; END_VAR\nHalf := x / 2.0;\nEND_FUNCTION\n"
            + "FUNCTION IsBig : BOOL\nVAR_INPUT x : DINT; END_VAR\nIsBig := x > 100;\nEND_FUNCTION\n"
            + Program("r : REAL; b : BOOL; n : INT := 50; d : DINT;", "r := Half(n);\nb := IsBig(n * 3);\nd := TRUNC(Half(7.0));");
        PlcProgram program = Compile(source);
        Scans(program, 1);
        Assert.Equal(25.0, program.Get("r"));
        Assert.Equal(true, program.Get("b"));
        Assert.Equal(3L, program.Get("d"));
    }

    [Fact]
    public void A_value_that_does_not_fit_the_function_is_reported_where_the_call_is()
    {
        Assert.Contains(IecCodes.NotConvertible, Codes(Max3 + Program("b : BOOL;", "b := Max3(1, 2, 3);")));
        Assert.Contains(IecCodes.NotConvertible, Codes(Max3 + Program("n : INT;", "n := Max3(TRUE, 2, 3);")));
        Assert.Contains(IecCodes.NotConvertible, Codes("FUNCTION F : INT\nF := TRUE;\nEND_FUNCTION\n" + Program("n : INT;", "n := F();")));
        Assert.Contains(IecCodes.UnknownType, Codes("FUNCTION F : Missing\nEND_FUNCTION\n" + Program("n : INT;", "n := 1;")));
        BindResult narrowing = Bind("FUNCTION F : DINT\nF := 1;\nEND_FUNCTION\n" + Program("n : INT;", "n := F();"));
        Assert.Equal(new[] { IecCodes.ImplicitNarrowing }, narrowing.Diagnostics.Select(d => d.Code));
    }

    [Fact]
    public void A_call_with_the_wrong_values_is_reported()
    {
        Assert.Contains(IecCodes.WrongArgumentCount, Codes(Max3 + Program("n : INT;", "n := Max3(1, 2);")));
        Assert.Contains(IecCodes.WrongArgumentCount, Codes(Max3 + Program("n : INT;", "n := Max3(1, 2, 3, 4);")));
        BindResult mixed = Bind(Max3 + Program("n : INT;", "n := Max3(1, b := 2, c := 3);"));
        Assert.Equal(new[] { IecCodes.FunctionArgumentsMixed }, mixed.Diagnostics.Select(d => d.Code));
        BindResult unknown = Bind(Max3 + Program("n : INT;", "n := Max3(a := 1, z := 2, c := 3);"));
        IecDiagnostic message = Assert.Single(unknown.Diagnostics);
        Assert.Equal(IecCodes.FunctionNoSuchParameter, message.Code);
        Assert.Equal(new object?[] { "Max3", "z", "a, b, c" }, message.Args);
        Assert.Contains(IecCodes.BlockArgumentTwice, Codes(Max3 + Program("n : INT;", "n := Max3(a := 1, a := 2, c := 3);")));
        Assert.Contains(IecCodes.NotPlanned, Codes(Max3 + Program("n : INT;", "n := Max3(a := 1, c => n);")));
    }

    [Fact]
    public void The_name_of_a_function_without_a_call_is_no_value()
    {
        BindResult result = Bind(Max3 + Program("n : INT;", "n := Max3;"));
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.FunctionIsNoValue, message.Code);
        Assert.Equal("Max3", message.Args[0]);
    }

    [Fact]
    public void A_function_that_calls_itself_is_a_recursion_with_its_chain()
    {
        BindResult direct = Bind("FUNCTION F : INT\nVAR_INPUT x : INT; END_VAR\nF := F(x - 1);\nEND_FUNCTION\n" + Program("n : INT;", "n := F(3);"));
        IecDiagnostic message = Assert.Single(direct.Diagnostics, d => d.Code == IecCodes.Recursion);
        Assert.Equal("F → F", message.Args[0]);
        BindResult indirect = Bind(
            "FUNCTION A : INT\nA := B();\nEND_FUNCTION\nFUNCTION B : INT\nB := A();\nEND_FUNCTION\n" + Program("n : INT;", "n := A();"));
        Assert.Single(indirect.Diagnostics, d => d.Code == IecCodes.Recursion && d.Args[0]!.ToString() == "A → B → A");
        Assert.True(indirect.HasErrors);
    }

    [Fact]
    public void A_function_is_bound_once_and_its_messages_are_given_once_however_often_it_is_called()
    {
        BindResult result = Bind("FUNCTION F : INT\nVAR x : INT; END_VAR\nF := Missing;\nEND_FUNCTION\n" + Program("n : INT;", "n := F() + F() + F();"));
        Assert.Equal(1, result.Diagnostics.Count(d => d.Code is IecCodes.UnknownName or IecCodes.UnknownNameNoSuggestion));
        Assert.Contains(result.Diagnostics, d => d.Code == IecCodes.UnusedVariable && d.Args[0]!.ToString() == "x");
    }

    [Fact]
    public void A_function_that_nothing_calls_is_still_checked()
    {
        Assert.Contains(IecCodes.UnknownNameNoSuggestion, Codes("FUNCTION F : INT\nF := nMissing;\nEND_FUNCTION\n" + Program("n : INT;", "n := 1;")));
    }

    [Fact]
    public void An_unused_parameter_is_no_warning_but_an_unused_local_is()
    {
        BindResult result = Bind("FUNCTION F : INT\nVAR_INPUT a : INT; b : INT; END_VAR\nVAR u : INT; END_VAR\nF := a;\nEND_FUNCTION\n" + Program("n : INT;", "n := F(1, 2);"));
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.UnusedVariable, message.Code);
        Assert.Equal("u", message.Args[0]);
    }

    [Fact]
    public void A_function_can_use_the_variables_of_the_scene_and_the_enumerations_and_structures_of_the_project()
    {
        string source =
            "TYPE Lamp : (Dark, Bright); Pair : STRUCT lo : INT; hi : INT := 9; END_STRUCT END_TYPE\n"
            + "FUNCTION Pick : Lamp\nVAR p : Pair; END_VAR\np.lo := IO.nCount;\nIF IO.iStart AND p.lo < p.hi THEN Pick := Bright; ELSE Pick := Dark; END_IF;\nEND_FUNCTION\n"
            + Program("l : Lamp;", "l := Pick();\nIO.oLamp := l = Bright;");
        PlcProgram program = Compile(source, Io);
        program.Set("IO.iStart", true);
        program.Set("IO.nCount", 3L);
        Scans(program, 1);
        Assert.Equal(true, program.Get("IO.oLamp"));
        program.Set("IO.nCount", 12L);
        Scans(program, 1);
        Assert.Equal(false, program.Get("IO.oLamp"));
    }

    [Fact]
    public void A_function_can_be_called_from_the_body_of_a_function_block_and_from_a_second_instance()
    {
        string source =
            Max3
            + "FUNCTION_BLOCK Peak\nVAR_INPUT nIn : INT; END_VAR\nVAR_OUTPUT nMax : INT; END_VAR\nVAR nSeen : INT; END_VAR\n"
            + "nSeen := Max3(nSeen, nIn, nMax);\nnMax := nSeen;\nEND_FUNCTION_BLOCK\n"
            + Program("a : Peak; b : Peak; x : INT; y : INT;", "a(nIn := 4);\nb(nIn := 30);\na(nIn := 2);\nx := a.nMax;\ny := b.nMax;");
        PlcProgram program = Compile(source);
        Scans(program, 1);
        Assert.Equal(4L, program.Get("x"));                // the second call of a sees what the first left in nSeen
        Assert.Equal(30L, program.Get("y"));
    }

    [Fact]
    public void A_function_has_no_variables_that_cannot_be_given_by_a_call()
    {
        Assert.Contains(IecCodes.NotPlanned, Codes("FUNCTION F : INT\nVAR_OUTPUT o : INT; END_VAR\nF := 1;\nEND_FUNCTION\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(IecCodes.NotPlanned, Codes("FUNCTION F : INT\nVAR_IN_OUT o : INT; END_VAR\nF := 1;\nEND_FUNCTION\n" + Program("n : INT;", "n := 1;")));
        string block = "FUNCTION_BLOCK B\nVAR x : INT; END_VAR\nx := 1;\nEND_FUNCTION_BLOCK\n";
        Assert.Contains(IecCodes.NotPlanned, Codes(block + "FUNCTION F : INT\nVAR i : B; END_VAR\nF := 1;\nEND_FUNCTION\n" + Program("n : INT;", "n := 1;")));
        string point = "TYPE Point : STRUCT x : INT; END_STRUCT END_TYPE\n";
        Assert.Contains(IecCodes.NotPlanned, Codes(point + "FUNCTION F : Point\nEND_FUNCTION\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(IecCodes.NotPlanned, Codes(point + "FUNCTION F : INT\nVAR_INPUT p : Point; END_VAR\nF := 1;\nEND_FUNCTION\n" + Program("n : INT;", "n := 1;")));
    }

    [Fact]
    public void A_function_cannot_have_the_name_of_something_else_or_of_a_standard_function()
    {
        Assert.Contains(IecCodes.TypeNameReserved, Codes("FUNCTION ABS : INT\nABS := 1;\nEND_FUNCTION\n" + Program("n : INT;", "n := ABS(-2);")));
        Assert.Contains(IecCodes.TypeNameReserved, Codes("FUNCTION INT_TO_REAL : REAL\nEND_FUNCTION\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(IecCodes.TypeNameReserved, Codes("FUNCTION INT : INT\nEND_FUNCTION\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(IecCodes.DuplicateName, Codes(Max3 + Max3 + Program("n : INT;", "n := 1;")));
        Assert.Contains(
            IecCodes.DuplicateName,
            Codes(Max3 + "FUNCTION_BLOCK Max3\nVAR x : INT; END_VAR\nx := 1;\nEND_FUNCTION_BLOCK\n" + Program("n : INT;", "n := 1;")));
    }

    [Fact]
    public void A_variable_with_the_name_of_a_function_comes_before_the_function()
    {
        PlcProgram program = Compile(Max3 + Program("Max3 : INT := 5; n : INT;", "n := Max3;"));
        Scans(program, 1);
        Assert.Equal(5L, program.Get("n"));
        Assert.Contains(IecCodes.UnknownFunction, Codes(Max3 + Program("Max3 : INT := 5; n : INT;", "n := Max3(1, 2, 3);")));
    }

    [Fact]
    public void A_function_with_an_error_in_its_text_is_known_but_a_call_of_it_gets_no_messages_of_its_own()
    {
        var sources = new[]
        {
            new PouSource("Broken", PouKind.Function, IecOrigin.At(1, 1, 1), Array.Empty<VariableBlock>(), Array.Empty<Statement>(),
                new[] { new IecDiagnostic(IecCodes.UnexpectedToken, IecSeverity.Error, IecOrigin.At(2, 1, 1), new object?[] { "x" }) }) { ReturnType = new NamedType(IecOrigin.At(1, 1, 1), "INT") },
            Source("PLC_PRG", PouKind.Program, "VAR n : INT; END_VAR", "n := Broken(1);"),
        };
        BindResult result = IecBinder.BindProject(sources);
        Assert.Equal(new[] { IecCodes.UnexpectedToken }, result.Diagnostics.Select(d => d.Code));
    }

    [Fact]
    public void A_project_binds_its_functions_with_the_programs_and_blocks()
    {
        PouSource max = FunctionSource(
            "Max3", "INT", "VAR_INPUT a : INT; b : INT; c : INT; END_VAR", "IF a > b THEN Max3 := a; ELSE Max3 := b; END_IF;\nIF c > Max3 THEN Max3 := c; END_IF;");
        PouSource prg = Source("PLC_PRG", PouKind.Program, "VAR n : INT; END_VAR", "n := Max3(3, 8, 5);");
        BindResult result = IecBinder.BindProject(new[] { prg, max });
        Assert.Empty(result.Diagnostics);
        Assert.Equal("Max3", Assert.Single(result.BoundFunctions).Name);
        PlcProgram program = PlcProgram.From(result, "PLC_PRG");
        Scans(program, 1);
        Assert.Equal(8L, program.Get("n"));
    }

    private static PouSource Source(string name, PouKind kind, string declaration, string body)
    {
        StParseResult<IReadOnlyList<VariableBlock>> d = StParser.ParseDeclarations(declaration, name);
        StParseResult<IReadOnlyList<Statement>> b = StParser.ParseBody(body, name);
        Assert.Empty(d.Diagnostics);
        Assert.Empty(b.Diagnostics);
        return new PouSource(name, kind, IecOrigin.At(1, 1, 1) with { Pou = name }, d.Value, b.Value);
    }

    private static PouSource FunctionSource(string name, string returnType, string declaration, string body)
    {
        PouSource source = Source(name, PouKind.Function, declaration, body);
        return source with { ReturnType = new NamedType(IecOrigin.At(1, 1, 1), returnType) };
    }
}
