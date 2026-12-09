using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 76: function blocks in the binder: instances, what can be used from outside, the call and its messages, recursion.</summary>
public class FunctionBlockBinderTests
{
    private const string Counter =
        "FUNCTION_BLOCK Counter\n"
        + "VAR_INPUT nStep : INT := 1; END_VAR\n"
        + "VAR_OUTPUT nValue : INT; END_VAR\n"
        + "VAR nTotal : INT; END_VAR\n"
        + "nTotal := nTotal + nStep;\n"
        + "nValue := nTotal;\n"
        + "END_FUNCTION_BLOCK\n";

    private const string Inc = "FUNCTION_BLOCK Inc\nVAR_IN_OUT n : INT; END_VAR\nn := n + 1;\nEND_FUNCTION_BLOCK\n";

    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool),
        new("IO", "oLamp", IecType.Bool),
    };

    private static BindResult Bind(string source, params ExternalSymbol[] externals)
    {
        StParseResult<StUnit> parsed = StParser.ParseUnit(source);
        Assert.Empty(parsed.Diagnostics);
        return IecBinder.Bind(parsed.Value, externals);
    }

    /// <summary>A program with the given declaration and body, after the given blocks.</summary>
    private static BindResult BindProgram(string blocks, string declarations, string body, params ExternalSymbol[] externals) =>
        Bind(blocks + "PROGRAM P\nVAR " + declarations + " END_VAR\n" + body + "\nEND_PROGRAM", externals);

    private static List<string> Codes(BindResult result) => result.Diagnostics.Select(d => d.Code).ToList();

    // ---- the block and its instances ----

    [Fact]
    public void A_program_with_a_block_and_an_instance_binds_without_a_message()
    {
        BindResult result = BindProgram(Counter, "a : Counter; nX : INT;", "a(nStep := 2); nX := a.nValue;");
        Assert.Empty(result.Diagnostics);
        Assert.False(result.HasErrors);
        Assert.Equal("P", Assert.Single(result.Programs).Name);
        Assert.Equal("Counter", Assert.Single(result.FunctionBlocks).Name);
    }

    [Fact]
    public void An_instance_lays_out_its_place_and_a_copy_of_the_variables_of_the_block_behind_it()
    {
        BindResult result = BindProgram(Counter, "a : Counter; nX : INT;", "a(); nX := a.nValue;", Io);
        BoundProgram program = Assert.Single(result.Programs);
        Assert.Equal(new[] { "IO.iStart", "IO.oLamp", "a", "a.nStep", "a.nValue", "a.nTotal", "nX" }, program.Slots.Select(s => s.FullName));
        Assert.Equal(Enumerable.Range(0, program.Slots.Count), program.Slots.Select(s => s.Index));

        VariableSlot place = program.Slots[2];
        Assert.Equal(IecTypeKind.FunctionBlock, place.Type.Kind);
        Assert.Equal("Counter", place.Type.Name);
        Assert.Null(place.Instance);

        VariableSlot step = program.Slots[3];
        Assert.Equal("a", step.Instance);
        Assert.Equal(VarKind.Input, step.Kind);
        Assert.Equal(1L, step.Initial);                    // the start value of the block
        Assert.Null(step.Origin);                          // a variable of the block has no place in the declaration of the program
        Assert.Equal(VarKind.Output, program.Slots[4].Kind);
        Assert.Equal(VarKind.Local, program.Slots[5].Kind);
        Assert.True(program.Slots[3].IsPublicMember);
        Assert.True(program.Slots[4].IsPublicMember);
        Assert.False(program.Slots[5].IsPublicMember);
        Assert.False(program.Slots[6].IsPublicMember);     // a variable of the program itself is no member
    }

    [Fact]
    public void The_block_is_bound_once_and_has_its_own_slots_after_the_external_ones()
    {
        BindResult result = BindProgram(Counter, "a : Counter; b : Counter;", "a(); b();", Io);
        BoundFunctionBlock block = Assert.Single(result.FunctionBlocks);
        Assert.Equal(2, block.ExternalCount);
        Assert.Equal(new[] { "IO.iStart", "IO.oLamp", "nStep", "nValue", "nTotal" }, block.Slots.Select(s => s.FullName));
        Assert.Equal(2, result.Programs[0].Slots.Count(s => s.Type.IsBlock));
    }

    [Fact]
    public void An_instance_inside_a_block_is_laid_out_inside_the_instance_of_the_outer_block()
    {
        string pair =
            Counter
            + "FUNCTION_BLOCK Pair\nVAR_OUTPUT nFirst : INT; END_VAR\nVAR c : Counter; END_VAR\nc(); nFirst := c.nValue;\nEND_FUNCTION_BLOCK\n";
        BindResult result = BindProgram(pair, "p : Pair;", "p();");
        BoundProgram program = Assert.Single(result.Programs);
        Assert.Empty(result.Diagnostics);
        Assert.Equal(new[] { "p", "p.nFirst", "p.c", "p.c.nStep", "p.c.nValue", "p.c.nTotal" }, program.Slots.Select(s => s.FullName));
        Assert.Equal("p", program.Slots[1].Instance);
        Assert.Equal("p", program.Slots[2].Instance);      // the place of the inner instance is a variable of the outer one
        Assert.Equal("p.c", program.Slots[3].Instance);
    }

    [Fact]
    public void A_message_in_a_block_is_given_once_however_many_instances_there_are()
    {
        string broken = "FUNCTION_BLOCK Broken\nVAR_OUTPUT n : INT; END_VAR\nn := nMissing;\nEND_FUNCTION_BLOCK\n";
        BindResult result = BindProgram(broken, "a : Broken; b : Broken;", "a(); b();");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.UnknownNameNoSuggestion, message.Code);
        Assert.Equal("nMissing", message.Args[0]);
    }

    [Fact]
    public void The_name_of_the_type_does_not_depend_on_case_and_an_instance_name_can_not_be_used_twice()
    {
        Assert.Empty(BindProgram(Counter, "a : counter;", "a();").Diagnostics);
        BindResult twice = BindProgram(Counter, "a : Counter; a : Counter;", "a();");
        Assert.Contains(IecCodes.DuplicateName, Codes(twice));
    }

    [Fact]
    public void Two_blocks_with_one_name_are_reported_at_the_second()
    {
        BindResult result = Bind(Counter + Counter + "PROGRAM P\nVAR a : Counter; END_VAR\na();\nEND_PROGRAM");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.DuplicateName, message.Code);
        Assert.Equal(8, message.Origin.Line);              // the second block starts behind the seven lines of the first
    }

    [Fact]
    public void A_type_that_is_no_block_is_still_unknown()
    {
        BindResult result = BindProgram(Counter, "x : Nope;", "x := 1;");
        Assert.Equal(new[] { IecCodes.UnknownType }, Codes(result));
    }

    // ---- what can be used from outside ----

    [Fact]
    public void The_outputs_of_an_instance_can_be_read_and_its_inputs_read_and_written_from_outside()
    {
        BindResult result = BindProgram(Counter, "a : Counter; nX : INT;", "a.nStep := 3; nX := a.nValue + a.nStep; a();");
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void A_variable_of_the_inside_of_an_instance_is_private_to_the_block()
    {
        BindResult result = BindProgram(Counter, "a : Counter; nX : INT;", "nX := a.nTotal; a();");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.BlockMemberPrivate, message.Code);
        Assert.Equal("a.nTotal", message.Args[0]);
        Assert.Equal("Counter", message.Args[1]);
        Assert.True(result.HasErrors);
    }

    [Fact]
    public void An_instance_inside_an_instance_is_private_to_the_outer_block_with_everything_in_it()
    {
        string pair = Counter + "FUNCTION_BLOCK Pair\nVAR_OUTPUT nFirst : INT; END_VAR\nVAR c : Counter; END_VAR\nc(); nFirst := c.nValue;\nEND_FUNCTION_BLOCK\n";
        BindResult result = BindProgram(pair, "p : Pair; nX : INT;", "nX := p.c.nValue; p.c(); p();");
        Assert.Equal(new[] { IecCodes.BlockMemberPrivate, IecCodes.BlockMemberPrivate }, Codes(result));
        Assert.Equal("p.c.nValue", result.Diagnostics[0].Args[0]);
        Assert.Equal("Pair", result.Diagnostics[0].Args[1]);
    }

    [Fact]
    public void An_output_of_an_instance_cannot_be_written_from_outside()
    {
        BindResult result = BindProgram(Counter, "a : Counter;", "a.nValue := 1; a();");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.BlockOutputWritten, message.Code);
        Assert.Equal("a.nValue", message.Args[0]);
    }

    [Fact]
    public void A_member_that_does_not_exist_gets_the_usual_message_with_a_suggestion_of_a_public_member()
    {
        BindResult result = BindProgram(Counter, "a : Counter; nX : INT;", "nX := a.nValu; a();");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.UnknownName, message.Code);
        Assert.Equal("a.nValu", message.Args[0]);
        Assert.Equal("a.nValue", message.Args[1]);

        // the private nTotal is not offered
        BindResult other = BindProgram(Counter, "a : Counter; nX : INT;", "nX := a.nTotl; a();");
        Assert.NotEqual("a.nTotal", Assert.Single(other.Diagnostics).Args.ElementAtOrDefault(1));
    }

    [Fact]
    public void An_instance_is_no_value()
    {
        foreach (string body in new[] { "nX := a;", "nX := a();", "a := 5;", "nX := a + 1;" })
        {
            BindResult result = BindProgram(Counter, "a : Counter; nX : INT;", body + " a();");
            Assert.Contains(IecCodes.BlockIsNoValue, Codes(result));
            Assert.Equal("a", result.Diagnostics.First(d => d.Code == IecCodes.BlockIsNoValue).Args[0]);
        }
    }

    // ---- the call ----

    [Fact]
    public void A_call_is_checked_against_the_parameters_of_the_block()
    {
        IecDiagnostic unknown = Assert.Single(BindProgram(Counter, "a : Counter;", "a(nStepp := 1);").Diagnostics);
        Assert.Equal(IecCodes.BlockNoSuchParameter, unknown.Code);
        Assert.Equal("Counter", unknown.Args[0]);
        Assert.Equal("nStepp", unknown.Args[1]);
        Assert.Equal("nStep, nValue", unknown.Args[2]);

        Assert.Equal(new[] { IecCodes.BlockArgumentUnnamed }, Codes(BindProgram(Counter, "a : Counter;", "a(1);")));
        Assert.Equal(new[] { IecCodes.BlockArgumentTwice }, Codes(BindProgram(Counter, "a : Counter;", "a(nStep := 1, nStep := 2);")));
        Assert.Equal(new[] { IecCodes.BlockNoSuchParameter }, Codes(BindProgram(Counter, "a : Counter;", "a(nTotal := 1);")));
    }

    [Fact]
    public void An_input_is_given_with_the_assignment_sign_and_an_output_with_the_arrow()
    {
        BindResult output = BindProgram(Counter, "a : Counter;", "a(nValue := 1);");
        IecDiagnostic outputMessage = Assert.Single(output.Diagnostics);
        Assert.Equal(IecCodes.BlockArgumentOperator, outputMessage.Code);
        Assert.Equal("nValue", outputMessage.Args[0]);
        Assert.Equal("=>", outputMessage.Args[1]);

        BindResult input = BindProgram(Counter, "a : Counter; nX : INT;", "a(nStep => nX);");
        IecDiagnostic inputMessage = Assert.Single(input.Diagnostics);
        Assert.Equal(IecCodes.BlockArgumentOperator, inputMessage.Code);
        Assert.Equal(":=", inputMessage.Args[1]);
    }

    [Fact]
    public void The_target_of_an_arrow_must_be_a_variable_the_program_may_change()
    {
        Assert.Equal(new[] { IecCodes.BlockArgumentNotVariable }, Codes(BindProgram(Counter, "a : Counter;", "a(nValue => 5);")));
        BindResult variable = BindProgram(Counter, "a : Counter; nC : INT;", "a(nValue => nC);");
        Assert.Empty(variable.Diagnostics);
        BindResult scene = BindProgram(Counter, "a : Counter;", "a(nValue => IO.nIn);", new ExternalSymbol("IO", "nIn", IecType.Int, IsInput: true));
        Assert.Equal(new[] { IecCodes.InputWritten }, Codes(scene));
    }

    [Fact]
    public void A_variable_that_is_a_constant_cannot_receive_an_output()
    {
        BindResult result = Bind(Counter + "PROGRAM P\nVAR a : Counter; END_VAR\nVAR CONSTANT cMax : INT := 5; END_VAR\na(nValue => cMax);\nEND_PROGRAM");
        Assert.Equal(new[] { IecCodes.ConstantWritten }, Codes(result));
    }

    [Fact]
    public void A_VAR_IN_OUT_gets_a_variable_of_the_same_type_in_every_call()
    {
        Assert.Empty(BindProgram(Inc, "i : Inc; nVar : INT;", "i(n := nVar);").Diagnostics);

        IecDiagnostic missing = Assert.Single(BindProgram(Inc, "i : Inc;", "i();").Diagnostics);
        Assert.Equal(IecCodes.InOutMissing, missing.Code);
        Assert.Equal("n", missing.Args[0]);
        Assert.Equal("Inc", missing.Args[1]);

        Assert.Equal(new[] { IecCodes.BlockArgumentNotVariable }, Codes(BindProgram(Inc, "i : Inc;", "i(n := 5);")));
        Assert.Equal(new[] { IecCodes.BlockArgumentNotVariable }, Codes(BindProgram(Inc, "i : Inc; nVar : INT;", "i(n := nVar + 1);")));

        IecDiagnostic type = Assert.Single(BindProgram(Inc, "i : Inc; bFlag : BOOL;", "i(n := bFlag);").Diagnostics);
        Assert.Equal(IecCodes.InOutTypeMismatch, type.Code);
        Assert.Equal(new object?[] { "n", "INT", "bFlag", "BOOL" }, type.Args.ToArray());

        // a wider type does not do either: the block would change a variable of another size
        Assert.Equal(new[] { IecCodes.InOutTypeMismatch }, Codes(BindProgram(Inc, "i : Inc; nVar : DINT;", "i(n := nVar);")));
    }

    [Fact]
    public void A_value_that_does_not_fit_the_input_gets_the_message_of_any_assignment()
    {
        BindResult result = BindProgram(Counter, "a : Counter; bFlag : BOOL;", "a(nStep := bFlag);");
        Assert.Equal(new[] { IecCodes.NotConvertible }, Codes(result));

        BindResult narrowing = BindProgram(Counter, "a : Counter; nBig : DINT;", "a(nStep := nBig);");
        IecDiagnostic message = Assert.Single(narrowing.Diagnostics);
        Assert.Equal(IecCodes.ImplicitNarrowing, message.Code);
        Assert.Equal(IecSeverity.Warning, message.Severity);
    }

    [Fact]
    public void A_block_that_is_called_from_a_block_that_is_called_is_checked_the_same_way()
    {
        string twice = Counter + "FUNCTION_BLOCK Twice\nVAR c : Counter; END_VAR\nc(nStep := TRUE);\nc(nStepp := 1);\nEND_FUNCTION_BLOCK\n";
        BindResult result = BindProgram(twice, "t : Twice;", "t();");
        Assert.Equal(new[] { IecCodes.NotConvertible, IecCodes.BlockNoSuchParameter }, Codes(result));
    }

    // ---- inside the block ----

    [Fact]
    public void A_constant_of_a_block_cannot_be_written_and_the_inputs_of_the_block_can()
    {
        string constant = "FUNCTION_BLOCK K\nVAR_INPUT nIn : INT; END_VAR\nVAR CONSTANT cMax : INT := 5; END_VAR\nnIn := cMax;\ncMax := 6;\nEND_FUNCTION_BLOCK\n";
        BindResult result = BindProgram(constant, "k1 : K; k2 : K;", "k1(); k2();");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.ConstantWritten, message.Code);
        Assert.Equal("cMax", message.Args[0]);
    }

    [Fact]
    public void The_interface_of_a_block_is_not_reported_as_unused_but_a_variable_that_is_left_over_is()
    {
        string block = "FUNCTION_BLOCK Idle\nVAR_INPUT nIn : INT; END_VAR\nVAR_OUTPUT nOut : INT; END_VAR\nVAR_IN_OUT nBoth : INT; END_VAR\nVAR nLeft : INT; END_VAR\nEND_FUNCTION_BLOCK\n";
        BindResult result = BindProgram(block, "a : Idle; b : Idle; nV : INT;", "a(nBoth := nV); b(nBoth := nV);");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.UnusedVariable, message.Code);
        Assert.Equal("nLeft", message.Args[0]);
        Assert.Equal(IecSeverity.Warning, message.Severity);
    }

    [Fact]
    public void An_instance_that_is_never_used_is_reported_like_any_other_variable()
    {
        BindResult result = BindProgram(Counter, "a : Counter;", "");
        Assert.Equal(new[] { IecCodes.UnusedVariable }, Codes(result));
        Assert.Equal("a", result.Diagnostics[0].Args[0]);
    }

    [Fact]
    public void A_function_block_is_not_a_parameter_nor_a_temporary_variable_of_another_block()
    {
        string asInput = Counter + "FUNCTION_BLOCK Takes\nVAR_INPUT c : Counter; END_VAR\nEND_FUNCTION_BLOCK\n";
        Assert.Equal(new[] { IecCodes.NotPlanned }, Codes(BindProgram(asInput, "t : Takes;", "t();")));
        string asTemp = Counter + "FUNCTION_BLOCK Holds\nVAR_TEMP c : Counter; END_VAR\nEND_FUNCTION_BLOCK\n";
        // a variable that is not used is reported as always, the block itself only once
        Assert.Equal(new[] { IecCodes.NotPlanned, IecCodes.UnusedVariable }, Codes(BindProgram(asTemp, "h : Holds;", "h();")));
    }

    // ---- VAR_IN_OUT and VAR_TEMP in a program ----

    [Fact]
    public void VAR_IN_OUT_in_a_program_acts_as_VAR_and_says_so_and_VAR_TEMP_needs_no_message()
    {
        BindResult result = Bind("PROGRAM P\nVAR_IN_OUT n : INT; END_VAR\nVAR_TEMP t : INT; END_VAR\nt := n + 1; n := t;\nEND_PROGRAM");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.InputOutputInProgram, message.Code);
        Assert.Equal("VAR_IN_OUT", message.Args[0]);
        Assert.Equal(IecSeverity.Info, message.Severity);
        Assert.False(result.HasErrors);
        Assert.Equal("t", Assert.Single(result.Programs[0].Temps).Name);
    }

    [Fact]
    public void VAR_EXTERNAL_of_a_name_that_is_no_global_is_reported_and_one_of_a_global_of_the_text_is_that_variable()
    {
        BindResult result = Bind("PROGRAM P\nVAR_EXTERNAL n : INT; END_VAR\nEND_PROGRAM");
        Assert.Contains(IecCodes.ExternalNotGlobal, Codes(result));

        BindResult known = Bind("VAR_GLOBAL n : INT; END_VAR\nPROGRAM P\nVAR_EXTERNAL n : INT; END_VAR\nn := n + 1;\nEND_PROGRAM");
        Assert.Empty(known.Diagnostics);
    }

    // ---- standard blocks ----

    [Theory]
    [InlineData("TON")]
    [InlineData("TOF")]
    [InlineData("TP")]
    [InlineData("R_TRIG")]
    [InlineData("F_TRIG")]
    [InlineData("CTU")]
    [InlineData("CTD")]
    [InlineData("CTUD")]
    [InlineData("SR")]
    [InlineData("RS")]
    public void A_standard_block_is_declared_and_called_like_a_block_of_the_project(string name)
    {
        // Plan 79: in a program, with a block of the project around
        BindResult inProgram = BindProgram(Counter, "t : " + name + "; a : Counter;", "t(); a();");
        Assert.Empty(inProgram.Diagnostics);

        // in a block, where it is declared and called as well
        string inBlock = "FUNCTION_BLOCK Holder\nVAR t : " + name + "; END_VAR\nt();\nEND_FUNCTION_BLOCK\n";
        BindResult viaBlock = BindProgram(inBlock, "h : Holder;", "h();");
        Assert.Empty(viaBlock.Diagnostics);

        // the name of the block called as if it were a function: the instance is what is called
        BindResult direct = BindProgram(Counter, "a : Counter;", name + "(); a();");
        IecDiagnostic message = Assert.Single(direct.Diagnostics);
        Assert.Equal(IecCodes.BlockNeedsInstance, message.Code);
        Assert.Equal(name, message.Args[0]);
        Assert.True(direct.HasErrors);
    }

    // ---- recursion ----

    [Fact]
    public void A_block_that_contains_itself_is_an_error_with_the_chain()
    {
        BindResult result = Bind("FUNCTION_BLOCK A\nVAR a : A; END_VAR\na();\nEND_FUNCTION_BLOCK\nPROGRAM P\nVAR x : A; END_VAR\nx();\nEND_PROGRAM");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.Recursion, message.Code);
        Assert.Equal("A → A", message.Args[0]);
        Assert.Equal(2, message.Origin.Line);
        Assert.True(result.HasErrors);
    }

    [Fact]
    public void Recursion_through_other_blocks_names_every_block_of_the_chain()
    {
        BindResult result = Bind(
            "FUNCTION_BLOCK A\nVAR b : B; END_VAR\nb();\nEND_FUNCTION_BLOCK\n"
            + "FUNCTION_BLOCK B\nVAR c : C; END_VAR\nc();\nEND_FUNCTION_BLOCK\n"
            + "FUNCTION_BLOCK C\nVAR a : A; END_VAR\na();\nEND_FUNCTION_BLOCK\n"
            + "PROGRAM P\nVAR x : A; END_VAR\nx();\nEND_PROGRAM");
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.Recursion, message.Code);
        Assert.Equal("A → B → C → A", message.Args[0]);
        Assert.Equal(10, message.Origin.Line);              // where the chain closes: C declares an A
    }

    [Fact]
    public void A_block_that_is_used_twice_in_one_block_is_no_recursion()
    {
        string diamond =
            Counter
            + "FUNCTION_BLOCK Left\nVAR c : Counter; END_VAR\nc();\nEND_FUNCTION_BLOCK\n"
            + "FUNCTION_BLOCK Right\nVAR c : Counter; END_VAR\nc();\nEND_FUNCTION_BLOCK\n"
            + "FUNCTION_BLOCK Top\nVAR l : Left; r : Right; END_VAR\nl(); r();\nEND_FUNCTION_BLOCK\n";
        Assert.Empty(BindProgram(diamond, "t : Top;", "t();").Diagnostics);
    }

    // ---- the project entry ----

    private static PouSource Source(string name, PouKind kind, string declaration, string body)
    {
        StParseResult<IReadOnlyList<VariableBlock>> d = StParser.ParseDeclarations(declaration, name);
        StParseResult<IReadOnlyList<Statement>> b = StParser.ParseBody(body, name);
        var earlier = new List<IecDiagnostic>(d.Diagnostics);
        earlier.AddRange(b.Diagnostics);
        return new PouSource(name, kind, IecOrigin.At(1, 1, 1) with { Pou = name }, d.Value, b.Value, earlier);
    }

    [Fact]
    public void The_project_entry_binds_the_units_it_is_given_and_orders_the_messages_by_unit()
    {
        BindResult result = IecBinder.BindProject(new[]
        {
            Source("PLC_PRG", PouKind.Program, "VAR a : Counter; nX : INT; END_VAR", "a(nStepp := 1); nX := nMissingToo;"),
            Source("Counter", PouKind.FunctionBlock, "VAR_INPUT nStep : INT; END_VAR\nVAR_OUTPUT nOut : INT; END_VAR", "nOut := nMissing;"),
        });
        Assert.Equal(new[] { IecCodes.BlockNoSuchParameter, IecCodes.UnknownNameNoSuggestion, IecCodes.UnknownNameNoSuggestion }, Codes(result));
        Assert.Equal("PLC_PRG", result.Diagnostics[0].Origin.Pou);
        Assert.Equal("Counter", result.Diagnostics[2].Origin.Pou);
    }

    [Fact]
    public void A_block_with_a_syntax_error_is_not_bound_and_the_programs_that_use_it_say_nothing_about_it()
    {
        BindResult result = IecBinder.BindProject(new[]
        {
            Source("PLC_PRG", PouKind.Program, "VAR a : Broken; nX : INT; END_VAR", "a(nStep := 1);\nnX := a.nOut;\na.nStep := 2;"),
            Source("Broken", PouKind.FunctionBlock, "VAR_INPUT nStep : INT; END_VAR\nVAR_OUTPUT nOut : INT; END_VAR", "nOut := ;"),
        });
        Assert.All(result.Diagnostics, d => Assert.Equal(IecCodes.ExpressionExpected, d.Code));
        Assert.Single(result.Diagnostics);
        Assert.Single(result.Programs);
        Assert.Empty(result.FunctionBlocks);
    }

    [Fact]
    public void A_project_with_only_programs_binds_as_before()
    {
        BindResult result = IecBinder.BindProject(new[] { Source("PLC_PRG", PouKind.Program, "VAR n : INT; END_VAR", "n := n + 1;") });
        Assert.Empty(result.Diagnostics);
        Assert.Equal("PLC_PRG", Assert.Single(result.Programs).Name);
    }
}
