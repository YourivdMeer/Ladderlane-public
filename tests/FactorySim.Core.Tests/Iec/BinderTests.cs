using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 56: the binder (names, types, constants, slots) and its messages.</summary>
public class BinderTests
{
    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool),
        new("IO", "iStop", IecType.Bool),
        new("IO", "oConveyor", IecType.Bool),
        new("IO", "nWeight", IecType.Int),
    };

    private static BindResult Bind(string declarations, string body, params ExternalSymbol[] externals)
    {
        StParseResult<IReadOnlyList<VariableBlock>> d = StParser.ParseDeclarations(declarations, "PLC_PRG");
        StParseResult<IReadOnlyList<Statement>> b = StParser.ParseBody(body, "PLC_PRG");
        Assert.Empty(d.Diagnostics);
        Assert.Empty(b.Diagnostics);
        return IecBinder.BindPou("PLC_PRG", d.Value, b.Value, externals);
    }

    private static BindResult BindText(string source, params ExternalSymbol[] externals)
    {
        StParseResult<StUnit> parsed = StParser.ParseUnit(source);
        return IecBinder.Bind(parsed.Value, externals);
    }

    private static List<string> Codes(BindResult result) => result.Diagnostics.Select(d => d.Code).ToList();

    private static IecDiagnostic Single(BindResult result, string code) => Assert.Single(result.Diagnostics, d => d.Code == code);

    private static BoundProgram Program(BindResult result) => Assert.Single(result.Programs);

    // ---- names and slots ----

    [Fact]
    public void A_correct_program_binds_without_a_message()
    {
        BindResult result = Bind("VAR bRun : BOOL; nCount : INT; END_VAR", "IF IO.iStart THEN bRun := TRUE; END_IF; IO.oConveyor := bRun; nCount := nCount + 1;", Io);
        Assert.Empty(result.Diagnostics);
        Assert.False(result.HasErrors);
        Assert.Equal(3, Program(result).Body.Count);
    }

    [Fact]
    public void Names_are_found_without_regard_to_case_and_with_or_without_the_list_name()
    {
        BindResult result = Bind("VAR bRun : BOOL; END_VAR", "brun := io.ISTART; IO.oConveyor := BRUN; bRun := iStop;", Io);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void External_symbols_come_first_in_the_slots_and_every_name_becomes_a_slot()
    {
        BindResult result = Bind("VAR bRun : BOOL; nCount : INT; END_VAR", "bRun := IO.iStart; nCount := IO.nWeight;", Io);
        BoundProgram program = Program(result);
        Assert.Equal(4, program.ExternalCount);
        Assert.Equal(new[] { "IO.iStart", "IO.iStop", "IO.oConveyor", "IO.nWeight", "bRun", "nCount" }, program.Slots.Select(s => s.FullName));
        Assert.Equal(Enumerable.Range(0, 6), program.Slots.Select(s => s.Index));
        var assignment = Assert.IsType<BoundAssignment>(program.Body[0]);
        Assert.Equal(4, assignment.Target.Index);
        Assert.Equal(0, Assert.IsType<BoundVariable>(assignment.Value).Slot.Index);
    }

    [Fact]
    public void An_unknown_name_gets_a_suggestion_on_edit_distance()
    {
        BindResult result = Bind("VAR bRun : BOOL; END_VAR", "bRun := IO.iStrat;", Io);
        IecDiagnostic message = Single(result, IecCodes.UnknownName);
        Assert.Equal(IecSeverity.Error, message.Severity);
        Assert.Equal("IO.iStrat", message.Args[0]);
        Assert.Equal("IO.iStart", message.Args[1]);
        Assert.Equal(1, message.Origin.Line);
        Assert.True(result.HasErrors);
    }

    [Fact]
    public void An_unknown_name_that_looks_like_nothing_gets_no_suggestion()
    {
        BindResult result = Bind("VAR bRun : BOOL; END_VAR", "bRun := zzzzzzzzzz;", Io);
        Assert.Equal(new[] { IecCodes.UnknownNameNoSuggestion }, Codes(result));
    }

    [Fact]
    public void A_declared_name_twice_is_an_error()
    {
        BindResult result = Bind("VAR a : INT; A : INT; END_VAR", "a := 1;");
        Assert.Contains(IecCodes.DuplicateName, Codes(result));
    }

    // ---- types and conversions ----

    [Theory]
    [InlineData("INT", "DINT")]
    [InlineData("SINT", "INT")]
    [InlineData("USINT", "INT")]
    [InlineData("DINT", "REAL")]
    [InlineData("REAL", "LREAL")]
    [InlineData("BYTE", "WORD")]
    public void Widening_is_silent(string from, string to)
    {
        BindResult result = Bind($"VAR a : {from}; b : {to}; END_VAR", "b := a;");
        Assert.Empty(result.Diagnostics);
    }

    [Theory]
    [InlineData("DINT", "INT", "DINT_TO_INT")]
    [InlineData("INT", "SINT", "INT_TO_SINT")]
    [InlineData("REAL", "INT", "REAL_TO_INT")]
    [InlineData("LREAL", "REAL", "LREAL_TO_REAL")]
    [InlineData("INT", "UINT", "INT_TO_UINT")]
    [InlineData("UDINT", "DINT", "UDINT_TO_DINT")]
    [InlineData("INT", "BYTE", "INT_TO_BYTE")]
    public void Narrowing_and_changing_the_sign_give_a_warning_with_the_name_of_the_conversion_function(string from, string to, string function)
    {
        BindResult result = Bind($"VAR a : {from}; b : {to}; END_VAR", "b := a;");
        IecDiagnostic message = Single(result, IecCodes.ImplicitNarrowing);
        Assert.Equal(IecSeverity.Warning, message.Severity);
        Assert.Equal(function, message.Args[2]);
        Assert.False(result.HasErrors);
        Assert.Contains(function, message.Text);
    }

    [Fact]
    public void The_conversion_function_makes_the_warning_go_away()
    {
        BindResult result = Bind("VAR a : DINT; b : INT; END_VAR", "b := DINT_TO_INT(a);");
        Assert.Empty(result.Diagnostics);
        Assert.IsType<BoundConversion>(Assert.IsType<BoundAssignment>(Program(result).Body[0]).Value);
    }

    [Theory]
    [InlineData("BOOL", "INT")]
    [InlineData("INT", "BOOL")]
    [InlineData("TIME", "DINT")]
    [InlineData("REAL", "TIME")]
    [InlineData("BOOL", "REAL")]
    public void A_bool_or_time_does_not_go_into_a_number_and_back(string from, string to)
    {
        BindResult result = Bind($"VAR a : {from}; b : {to}; END_VAR", "b := a;");
        IecDiagnostic message = Single(result, IecCodes.NotConvertible);
        Assert.Equal(IecSeverity.Error, message.Severity);
        Assert.Equal(from + "_TO_" + to, message.Args[2]);
    }

    [Fact]
    public void The_explicit_conversions_between_bool_time_and_numbers_exist()
    {
        BindResult result = Bind(
            "VAR b : BOOL; n : INT; t : TIME; d : DINT; END_VAR",
            "n := BOOL_TO_INT(b); b := INT_TO_BOOL(n); d := TIME_TO_DINT(t); t := DINT_TO_TIME(d);");
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void A_number_that_fits_gives_no_warning_and_one_that_does_not_is_an_error()
    {
        Assert.Empty(Bind("VAR b : BYTE; s : SINT; n : INT; r : REAL; END_VAR", "b := 255; s := -128; n := 32767; r := 1; r := 2.5;").Diagnostics);
        BindResult tooBig = Bind("VAR s : SINT; END_VAR", "s := 300;");
        IecDiagnostic message = Single(tooBig, IecCodes.LiteralOutOfRange);
        Assert.Equal("300", message.Args[0]);
        Assert.Equal("SINT", message.Args[1]);
        Assert.Contains(IecCodes.LiteralOutOfRange, Codes(Bind("VAR n : INT; END_VAR", "n := INT#40000;")));
        Assert.Contains(IecCodes.LiteralOutOfRange, Codes(Bind("VAR u : UINT; END_VAR", "u := -1;")));
    }

    [Fact]
    public void A_number_cannot_be_a_bool_or_a_time_and_the_other_way_round()
    {
        Assert.Contains(IecCodes.NotConvertible, Codes(Bind("VAR b : BOOL; END_VAR", "b := 1;")));
        Assert.Contains(IecCodes.NotConvertible, Codes(Bind("VAR n : INT; END_VAR", "n := T#3s;")));
        Assert.Contains(IecCodes.NotConvertible, Codes(Bind("VAR n : INT; END_VAR", "n := TRUE;")));
    }

    [Fact]
    public void A_condition_must_be_a_bool()
    {
        BindResult result = Bind("VAR n : INT; END_VAR", "IF n THEN n := 1; END_IF; WHILE n DO n := 0; END_WHILE;");
        Assert.Equal(2, result.Diagnostics.Count(d => d.Code == IecCodes.ConditionNotBool));
        Assert.Empty(Bind("VAR n : INT; END_VAR", "IF n > 0 THEN n := 0; END_IF;").Diagnostics);
    }

    [Fact]
    public void Comparing_a_bool_with_a_number_is_a_mismatch_with_both_types()
    {
        BindResult result = Bind("VAR b : BOOL; n : INT; END_VAR", "b := b = n;");
        IecDiagnostic message = Single(result, IecCodes.OperandMismatch);
        Assert.Equal("BOOL", message.Args[0]);
        Assert.Equal("INT", message.Args[1]);
    }

    [Fact]
    public void An_operator_must_suit_its_type()
    {
        Assert.Contains(IecCodes.OperatorNotApplicable, Codes(Bind("VAR a, b : BOOL; END_VAR", "a := a + b;")));
        Assert.Contains(IecCodes.OperatorNotApplicable, Codes(Bind("VAR a, b : INT; c : INT; END_VAR", "c := NOT a;")));
        Assert.Contains(IecCodes.OperatorNotApplicable, Codes(Bind("VAR a : REAL; c : REAL; END_VAR", "c := a MOD 2;")));
        Assert.Contains(IecCodes.OperatorNotApplicable, Codes(Bind("VAR a, b : BOOL; END_VAR", "a := a < b;")));
        Assert.Empty(Bind("VAR a, b : BOOL; w : WORD; END_VAR", "a := a AND NOT b; w := w AND 16#FF; w := NOT w;").Diagnostics);
    }

    [Fact]
    public void Time_calculations_follow_the_rules_of_time()
    {
        Assert.Empty(Bind("VAR t, u : TIME; n : INT; b : BOOL; END_VAR", "t := t + u; t := t * 2; t := n * t; t := t / 2; b := t > u; t := T#1s + T#500ms;").Diagnostics);
        Assert.Contains(IecCodes.OperatorNotApplicable, Codes(Bind("VAR t, u : TIME; END_VAR", "t := t * u;")));
        Assert.Contains(IecCodes.OperandMismatch, Codes(Bind("VAR t : TIME; n : INT; END_VAR", "t := t + n;")));
    }

    // ---- constants ----

    [Fact]
    public void Constants_are_worked_out_and_a_constant_name_becomes_its_value()
    {
        BindResult result = Bind("VAR CONSTANT cMax : INT := 2 * 5 + 1; END_VAR VAR n : INT; END_VAR", "n := cMax; n := (3 + 4) * 2 MOD 5;");
        Assert.Empty(result.Diagnostics);
        var first = Assert.IsType<BoundAssignment>(Program(result).Body[0]);
        Assert.Equal(11L, Assert.IsType<BoundConstant>(first.Value).Value);
        var second = Assert.IsType<BoundAssignment>(Program(result).Body[1]);
        Assert.Equal(4L, Assert.IsType<BoundConstant>(second.Value).Value);
    }

    [Fact]
    public void A_constant_cannot_be_written_and_needs_a_fixed_value()
    {
        Assert.Contains(IecCodes.ConstantWritten, Codes(Bind("VAR CONSTANT cMax : INT := 5; END_VAR", "cMax := 6;")));
        Assert.Contains(IecCodes.NotConstant, Codes(Bind("VAR n : INT; m : INT := n; END_VAR", "m := 1;")));
        Assert.Contains(IecCodes.NotConstant, Codes(Bind("VAR CONSTANT cMax : INT; END_VAR", "")));
    }

    [Fact]
    public void A_start_value_is_checked_against_its_type_and_kept_in_the_slot()
    {
        BindResult result = Bind("VAR n : INT := 7; r : REAL := 1; t : TIME := T#2s; b : BOOL := TRUE; w : WORD; END_VAR", "n := 1; r := 1; t := t; b := b; w := w;");
        Assert.Empty(result.Diagnostics);
        Assert.Equal(new object?[] { 7L, 1.0, 2000L, true, 0L }, Program(result).Slots.Select(s => s.Initial));
        Assert.Contains(IecCodes.LiteralOutOfRange, Codes(Bind("VAR s : SINT := 300; END_VAR", "s := 1;")));
    }

    [Fact]
    public void A_division_by_a_constant_zero_is_left_for_the_running_program()
    {
        BindResult result = Bind("VAR n : DINT; END_VAR", "n := 5 / 0;");
        Assert.Empty(result.Diagnostics);
        var division = Assert.IsType<BoundBinary>(Assert.IsType<BoundAssignment>(Program(result).Body[0]).Value);
        Assert.Equal(IecType.Dint, division.Type);
    }

    // ---- warnings ----

    [Fact]
    public void A_local_variable_with_the_name_of_a_global_one_is_a_warning()
    {
        BindResult result = Bind("VAR nWeight : INT; END_VAR", "nWeight := 1;", Io);
        IecDiagnostic message = Single(result, IecCodes.ShadowsGlobal);
        Assert.Equal(IecSeverity.Warning, message.Severity);
        Assert.False(result.HasErrors);
    }

    [Fact]
    public void An_unused_local_variable_is_a_warning_but_an_unused_external_is_not()
    {
        BindResult result = Bind("VAR nUsed : INT; nIdle : INT; END_VAR", "nUsed := 1;", Io);
        IecDiagnostic message = Single(result, IecCodes.UnusedVariable);
        Assert.Equal("nIdle", message.Args[0]);
        Assert.Equal(IecSeverity.Warning, message.Severity);
    }

    [Fact]
    public void Retain_and_persistent_are_a_warning_and_the_variable_stays()
    {
        BindResult result = Bind("VAR RETAIN nTotal : UDINT; END_VAR VAR PERSISTENT nKept : INT; END_VAR", "nTotal := nTotal + 1; nKept := 1;");
        Assert.Equal(new[] { IecCodes.RetainIgnored, IecCodes.RetainIgnored }, Codes(result));
        Assert.Equal(new object[] { "RETAIN", "nTotal" }, result.Diagnostics[0].Args);
        Assert.Equal(new object[] { "PERSISTENT", "nKept" }, result.Diagnostics[1].Args);
    }

    [Fact]
    public void Input_and_output_variables_in_a_program_are_information()
    {
        BindResult result = Bind("VAR_INPUT nIn : INT; END_VAR VAR_OUTPUT nOut : INT; END_VAR", "nOut := nIn;");
        Assert.Equal(new[] { IecCodes.InputOutputInProgram, IecCodes.InputOutputInProgram }, Codes(result));
        Assert.All(result.Diagnostics, d => Assert.Equal(IecSeverity.Info, d.Severity));
        Assert.False(result.HasErrors);
    }

    [Fact]
    public void An_address_in_own_code_is_not_supported()
    {
        BindResult result = Bind("VAR bIn AT %IX0.0 : BOOL; END_VAR", "bIn := TRUE;");
        IecDiagnostic message = Single(result, IecCodes.AddressNotUsed);
        Assert.Equal(IecSeverity.Error, message.Severity);
        Assert.Equal(1, message.Origin.Line);
    }

    // ---- not supported ----

    [Theory]
    [InlineData("VAR a : ARRAY[0..3] OF ARRAY[0..1] OF INT; END_VAR", "a[0] := 1;", IecCodes.NotPlanned)]
    [InlineData("VAR s : STRUCT x : INT; END_STRUCT; END_VAR", "s := 1;", IecCodes.InlineTypeDeclaration)]
    [InlineData("VAR p : POINTER TO INT; END_VAR", "p := 1;", IecCodes.NotPlanned)]
    [InlineData("VAR p : REFERENCE TO INT; END_VAR", "p := 1;", IecCodes.NotPlanned)]
    [InlineData("VAR_EXTERNAL CONSTANT n : INT; END_VAR", "", IecCodes.NotYetSupported)]
    [InlineData("VAR s : STRING; END_VAR", "s := 1;", IecCodes.NotPlanned)]
    [InlineData("VAR s : WSTRING; END_VAR", "s := 1;", IecCodes.NotPlanned)]
    [InlineData("VAR n : LINT; END_VAR", "n := 1;", IecCodes.NotPlanned)]
    [InlineData("VAR n : ULINT; END_VAR", "n := 1;", IecCodes.NotPlanned)]
    [InlineData("VAR n : LWORD; END_VAR", "n := 1;", IecCodes.NotPlanned)]
    [InlineData("VAR n : DATE; END_VAR", "n := 1;", IecCodes.NotPlanned)]
    [InlineData("VAR n : TOD; END_VAR", "n := 1;", IecCodes.NotPlanned)]
    [InlineData("VAR n : DT; END_VAR", "n := 1;", IecCodes.NotPlanned)]
    [InlineData("VAR n : INT; p : INT; END_VAR", "p := ADR(n);", IecCodes.NotPlanned)]
    [InlineData("VAR n : INT; p : INT; END_VAR", "p := SIZEOF(n);", IecCodes.NotPlanned)]
    [InlineData("VAR a : ARRAY[0..3] OF STRING; END_VAR", "a[0] := 1;", IecCodes.NotPlanned)]
    [InlineData("VAR n : INT; p : INT; END_VAR", "p := n^;", IecCodes.NotPlanned)]
    [InlineData("VAR n : INT; END_VAR", "n := 1; CONTINUE;", IecCodes.NotYetSupported)]
    public void Each_construct_that_is_not_supported_has_its_own_message_with_a_place(string declarations, string body, string code)
    {
        StParseResult<IReadOnlyList<VariableBlock>> d = StParser.ParseDeclarations(declarations, "PLC_PRG");
        StParseResult<IReadOnlyList<Statement>> b = StParser.ParseBody(body, "PLC_PRG");
        BindResult result = IecBinder.BindPou("PLC_PRG", d.Value, b.Value);
        IecDiagnostic message = Assert.Single(result.Diagnostics, m => m.Code == code);
        Assert.Equal(IecSeverity.Error, message.Severity);
        Assert.True(message.Origin.Line >= 1 && message.Origin.Column >= 1);
        Assert.True(result.HasErrors);
        Assert.DoesNotContain(result.Diagnostics, m => m.Code is IecCodes.UnknownName or IecCodes.UnknownNameNoSuggestion or IecCodes.UnknownType);
    }

    [Theory]
    [InlineData("METHOD M : INT\nM := 1;\nEND_METHOD", IecCodes.NotPlanned)]
    [InlineData("INTERFACE I\nEND_INTERFACE", IecCodes.NotPlanned)]
    public void A_unit_the_built_in_PLC_skips_is_reported_with_its_place(string source, string code)
    {
        BindResult result = BindText(source);
        IecDiagnostic message = Assert.Single(result.Diagnostics, m => m.Code == code);
        Assert.Equal(1, message.Origin.Line);
        Assert.Empty(result.Programs);
    }

    [Fact]
    public void A_standard_function_block_binds_like_a_block_of_the_project()
    {
        // Plan 79: TON is built in, so it no longer says that it comes in a later version.
        BindResult result = Bind("VAR tonPush : TON; bPush : BOOL; END_VAR", "tonPush(IN := IO.iStart, PT := T#3s); bPush := tonPush.Q;", Io);
        Assert.Empty(result.Diagnostics);
        BoundProgram program = Assert.Single(result.Programs);
        Assert.Contains(program.Slots, s => s.FullName == "tonPush.Q");
    }

    [Theory]
    [InlineData("RTC")]
    [InlineData("SEMA")]
    public void A_standard_function_block_the_built_in_PLC_does_not_have_still_says_so(string name)
    {
        BindResult result = Bind("VAR x : " + name + "; END_VAR", "x();", Io);
        IecDiagnostic message = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.StandardBlockLater, message.Code);
        Assert.Equal(name, message.Args[0]);
        Assert.Contains("niet gepland", message.Text);
    }

    [Fact]
    public void An_unknown_type_is_reported_once_and_nothing_follows_from_it()
    {
        BindResult result = Bind("VAR fbCard : VendorAnalogIn; bRun : BOOL; END_VAR", "fbCard(xEnable := bRun, wChannel := 1); bRun := fbCard.xValid; fbCard := 5;");
        Assert.Equal(new[] { IecCodes.UnknownType }, Codes(result));
    }

    // ---- statements ----

    [Fact]
    public void Exit_outside_a_loop_is_an_error_and_inside_one_it_is_fine()
    {
        Assert.Contains(IecCodes.ExitOutsideLoop, Codes(Bind("VAR n : INT; END_VAR", "n := 1; EXIT;")));
        Assert.Empty(Bind("VAR n : INT; END_VAR", "WHILE TRUE DO IF n > 3 THEN EXIT; END_IF; n := n + 1; END_WHILE;").Diagnostics);
    }

    [Fact]
    public void A_case_works_on_whole_numbers_with_fixed_labels()
    {
        BindResult ok = Bind("VAR n : INT; b : BOOL; END_VAR", "CASE n OF 1, 3..5: b := TRUE; 7: b := FALSE; ELSE b := FALSE; END_CASE;");
        Assert.Empty(ok.Diagnostics);
        var bound = Assert.IsType<BoundCase>(Program(ok).Body[0]);
        Assert.Equal(new[] { (1L, 1L), (3L, 5L) }, bound.Branches[0].Labels.Select(l => (l.From, l.To)));
        Assert.Contains(IecCodes.CaseNotInteger, Codes(Bind("VAR r : REAL; END_VAR", "CASE r OF 1: r := 2; END_CASE;")));
        Assert.Contains(IecCodes.CaseNotInteger, Codes(Bind("VAR n, m : INT; END_VAR", "CASE n OF m: n := 2; END_CASE;")));
        Assert.Contains(IecCodes.LiteralOutOfRange, Codes(Bind("VAR n : SINT; END_VAR", "CASE n OF 300: n := 2; END_CASE;")));
    }

    [Fact]
    public void A_for_counter_must_be_an_own_whole_number_variable()
    {
        Assert.Empty(Bind("VAR i, sum : INT; END_VAR", "FOR i := 10 TO 1 BY -1 DO sum := sum + i; END_FOR;").Diagnostics);
        Assert.Contains(IecCodes.ForCounterInvalid, Codes(Bind("VAR r : REAL; END_VAR", "FOR r := 1 TO 3 DO r := r; END_FOR;")));
        Assert.Contains(IecCodes.ForCounterInvalid, Codes(Bind("VAR CONSTANT c : INT := 1; END_VAR", "FOR c := 1 TO 3 DO ; END_FOR;")));
        Assert.Contains(IecCodes.ForCounterInvalid, Codes(Bind("", "FOR IO.nWeight := 1 TO 3 DO ; END_FOR;", Io)));
    }

    [Fact]
    public void Repeat_and_while_bind_their_conditions()
    {
        BindResult result = Bind("VAR n : INT; END_VAR", "REPEAT n := n + 1; UNTIL n >= 10 END_REPEAT; WHILE n > 0 DO n := n - 1; END_WHILE;");
        Assert.Empty(result.Diagnostics);
        Assert.IsType<BoundRepeat>(Program(result).Body[0]);
        Assert.IsType<BoundWhile>(Program(result).Body[1]);
    }

    // ---- standard functions ----

    [Fact]
    public void The_standard_functions_have_their_signatures()
    {
        BindResult result = Bind(
            "VAR a, b : INT; r : REAL; w : WORD; d : DINT; bFlag : BOOL; END_VAR",
            "a := ABS(a); r := SQRT(r); a := MIN(a, b); a := MAX(a, 3); a := LIMIT(0, a, 100); a := SEL(bFlag, a, b); d := MUX(a, 1, 2, 3); "
            + "w := SHL(w, 2); w := SHR(w, 2); w := ROL(w, 1); w := ROR(w, 1); d := TRUNC(r); r := INT_TO_REAL(a); a := REAL_TO_INT(r);");
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void A_standard_function_gives_the_right_type_of_result()
    {
        BindResult result = Bind("VAR a : INT; r : REAL; d : DINT; END_VAR", "d := ABS(a); d := TRUNC(r); r := SQRT(d);");
        Assert.Empty(result.Diagnostics);
        var abs = Assert.IsType<BoundCall>(Assert.IsType<BoundConversion>(Assert.IsType<BoundAssignment>(Program(result).Body[0]).Value).Operand);
        Assert.Equal(IecType.Int, abs.Type);
        Assert.Equal(StandardFunctionKind.Abs, abs.Function.Kind);
        Assert.Equal(IecType.Dint, Assert.IsType<BoundAssignment>(Program(result).Body[1]).Value.Type);
    }

    [Fact]
    public void A_standard_function_with_the_wrong_number_of_arguments_or_the_wrong_type_is_an_error()
    {
        IecDiagnostic count = Single(Bind("VAR a : INT; END_VAR", "a := LIMIT(a, 5);"), IecCodes.WrongArgumentCount);
        Assert.Equal("LIMIT", count.Args[0]);
        Assert.Equal("3", count.Args[1]);
        Assert.Equal(2, count.Args[2]);
        Assert.Contains(IecCodes.OperatorNotApplicable, Codes(Bind("VAR b : BOOL; END_VAR", "b := ABS(b);")));
        Assert.Contains(IecCodes.OperatorNotApplicable, Codes(Bind("VAR r : REAL; END_VAR", "r := SHL(r, 1);")));
        Assert.Contains(IecCodes.ConditionNotBool, Codes(Bind("VAR a : INT; END_VAR", "a := SEL(a, 1, 2);")));
        Assert.Contains(IecCodes.OperandMismatch, Codes(Bind("VAR a : INT; b : BOOL; END_VAR", "a := MIN(a, b);")));
        Assert.Contains(IecCodes.NamedArguments, Codes(Bind("VAR a : INT; END_VAR", "a := ABS(x := a);")));
    }

    [Fact]
    public void A_call_of_something_unknown_is_an_error()
    {
        BindResult result = Bind("VAR a : INT; END_VAR", "a := FROBNICATE(a);");
        Assert.Equal(new[] { IecCodes.UnknownFunction }, Codes(result));
        Assert.Equal(new[] { IecCodes.UnknownFunction }, Codes(Bind("VAR a : INT; END_VAR", "a(1);")));
    }

    [Fact]
    public void Every_message_of_the_binder_has_its_place()
    {
        BindResult result = Bind("VAR n : INT; b : BOOL; END_VAR", "n := b;\nb := 5;\nn := unknown;");
        Assert.Equal(new[] { 1, 2, 3 }, result.Diagnostics.Select(d => d.Origin.Line));
        Assert.All(result.Diagnostics, d => Assert.True(d.Origin.Column >= 1 && d.Origin.Length >= 1));
    }
}
