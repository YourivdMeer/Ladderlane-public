using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 55: the ST parser.</summary>
public class ParserTests
{
    private static IReadOnlyList<Statement> Body(string source)
    {
        StParseResult<IReadOnlyList<Statement>> result = StParser.ParseBody(source);
        Assert.Empty(result.Diagnostics);
        return result.Value;
    }

    private static Expression Expr(string source)
    {
        var assignment = Assert.IsType<AssignmentStatement>(Assert.Single(Body("x := " + source + ";")));
        return assignment.Value;
    }

    private static string Name(Expression e) => Assert.IsType<NameExpression>(e).FullName;

    private static (string Op, Expression L, Expression R) Binary(Expression e)
    {
        var b = Assert.IsType<BinaryExpression>(e);
        return (b.Operator, b.Left, b.Right);
    }

    // ---- expressions ----

    [Fact]
    public void An_assignment_has_a_name_and_a_value()
    {
        var assignment = Assert.IsType<AssignmentStatement>(Assert.Single(Body("nCount := nCount + 1;")));
        Assert.Equal("nCount", Name(assignment.Target));
        Assert.Equal("+", Binary(assignment.Value).Op);
    }

    [Fact]
    public void A_dotted_name_is_one_name_with_parts()
    {
        var name = Assert.IsType<NameExpression>(Expr("IO.iStart"));
        Assert.Equal(new[] { "IO", "iStart" }, name.Parts);
    }

    [Fact]
    public void Multiplication_goes_before_addition()
    {
        (string op, Expression l, Expression r) = Binary(Expr("a + b * c"));
        Assert.Equal("+", op);
        Assert.Equal("a", Name(l));
        Assert.Equal("*", Binary(r).Op);
    }

    [Fact]
    public void AND_goes_before_OR_and_XOR_between_them()
    {
        (string op, Expression l, Expression r) = Binary(Expr("a OR b AND c"));
        Assert.Equal("OR", op);
        Assert.Equal("a", Name(l));
        Assert.Equal("AND", Binary(r).Op);

        (string op2, _, Expression r2) = Binary(Expr("a OR b XOR c"));
        Assert.Equal("OR", op2);
        Assert.Equal("XOR", Binary(r2).Op);
    }

    [Fact]
    public void An_ampersand_is_an_AND()
    {
        Assert.Equal("AND", Binary(Expr("a & b")).Op);
    }

    [Fact]
    public void Comparison_goes_before_equality_and_both_before_AND()
    {
        (string op, Expression l, Expression r) = Binary(Expr("a < b = c > d"));
        Assert.Equal("=", op);
        Assert.Equal("<", Binary(l).Op);
        Assert.Equal(">", Binary(r).Op);
    }

    [Fact]
    public void Power_goes_before_a_minus_sign()
    {
        var unary = Assert.IsType<UnaryExpression>(Expr("-2 ** 2"));
        Assert.Equal("-", unary.Operator);
        Assert.Equal("**", Binary(unary.Operand).Op);
    }

    [Fact]
    public void NOT_goes_before_equality()
    {
        (string op, Expression l, _) = Binary(Expr("NOT a = b"));
        Assert.Equal("=", op);
        Assert.Equal("NOT", Assert.IsType<UnaryExpression>(l).Operator);
    }

    [Fact]
    public void Operators_of_the_same_level_go_from_left_to_right()
    {
        (string op, Expression l, Expression r) = Binary(Expr("a - b - c"));
        Assert.Equal("-", op);
        Assert.Equal("-", Binary(l).Op);
        Assert.Equal("c", Name(r));

        (_, Expression l2, _) = Binary(Expr("2 ** 3 ** 2"));
        Assert.Equal("**", Binary(l2).Op);
    }

    [Fact]
    public void Parentheses_change_the_order()
    {
        (string op, Expression l, _) = Binary(Expr("(a + b) * c"));
        Assert.Equal("*", op);
        Assert.Equal("+", Binary(l).Op);
    }

    [Fact]
    public void MOD_is_an_operator_of_the_multiplication_level()
    {
        (string op, _, _) = Binary(Expr("a + b MOD 3"));
        Assert.Equal("+", op);
    }

    [Fact]
    public void A_call_has_positional_and_named_arguments()
    {
        var call = Assert.IsType<CallExpression>(Expr("LIMIT(0, n, 100)"));
        Assert.Equal("LIMIT", call.Target.FullName);
        Assert.Equal(3, call.Arguments.Count);
        Assert.All(call.Arguments, a => Assert.Null(a.Name));

        var named = Assert.IsType<CallExpression>(Expr("f(x := 1, y => z)"));
        Assert.Equal("x", named.Arguments[0].Name);
        Assert.False(named.Arguments[0].IsOutput);
        Assert.Equal("y", named.Arguments[1].Name);
        Assert.True(named.Arguments[1].IsOutput);
    }

    [Fact]
    public void A_call_with_no_arguments_is_fine()
    {
        Assert.Empty(Assert.IsType<CallExpression>(Expr("f()")).Arguments);
    }

    [Fact]
    public void Literals_keep_their_value()
    {
        Assert.Equal(16UL, Assert.IsType<LiteralExpression>(Expr("16#10")).Token.IntegerValue);
        Assert.Equal(3000L, Assert.IsType<LiteralExpression>(Expr("T#3S")).Token.Milliseconds);
        Assert.True(Assert.IsType<LiteralExpression>(Expr("TRUE")).Token.BoolValue);
    }

    // ---- statements ----

    [Fact]
    public void A_call_as_a_statement()
    {
        var statement = Assert.IsType<CallStatement>(Assert.Single(Body("tonPush(IN := b, PT := T#3S);")));
        Assert.Equal("tonPush", statement.Call.Target.FullName);
        Assert.Equal(2, statement.Call.Arguments.Count);
    }

    [Fact]
    public void An_IF_has_branches_and_an_ELSE()
    {
        var statement = Assert.IsType<IfStatement>(Assert.Single(Body(
            "IF a THEN x := 1; ELSIF b THEN x := 2; y := 3; ELSE x := 4; END_IF")));
        Assert.Equal(2, statement.Branches.Count);
        Assert.Single(statement.Branches[0].Body);
        Assert.Equal(2, statement.Branches[1].Body.Count);
        Assert.NotNull(statement.ElseBody);
        Assert.Single(statement.ElseBody!);
    }

    [Fact]
    public void An_IF_without_ELSE_has_no_else_body_and_the_semicolon_after_END_IF_is_part_of_it()
    {
        IReadOnlyList<Statement> body = Body("IF a THEN x := 1; END_IF; y := 2;");
        Assert.Equal(2, body.Count);
        Assert.Null(Assert.IsType<IfStatement>(body[0]).ElseBody);
    }

    [Fact]
    public void A_CASE_has_lists_ranges_and_an_ELSE()
    {
        var statement = Assert.IsType<CaseStatement>(Assert.Single(Body(
            "CASE n OF 0: x := 1; 1, 2: x := 2; 3..5: x := 3; 7, 9..11: x := 4; ELSE x := 5; END_CASE")));
        Assert.Equal(4, statement.Branches.Count);
        Assert.Equal(2, statement.Branches[1].Labels.Count);
        Assert.NotNull(statement.Branches[2].Labels[0].To);
        Assert.Equal(2, statement.Branches[3].Labels.Count);
        Assert.NotNull(statement.ElseBody);
    }

    [Fact]
    public void A_CASE_label_can_be_a_name_and_a_branch_can_hold_an_IF_with_its_own_ELSE()
    {
        var statement = Assert.IsType<CaseStatement>(Assert.Single(Body(
            "CASE n OF cIdle: IF a THEN x := 1; ELSE x := 2; END_IF cBusy: x := 3; END_CASE")));
        Assert.Equal(2, statement.Branches.Count);
        Assert.Equal("cIdle", Name(statement.Branches[0].Labels[0].From));
        Assert.Null(statement.ElseBody);
        Assert.NotNull(Assert.IsType<IfStatement>(Assert.Single(statement.Branches[0].Body)).ElseBody);
    }

    [Fact]
    public void An_assignment_in_a_CASE_branch_is_not_taken_for_a_label()
    {
        var statement = Assert.IsType<CaseStatement>(Assert.Single(Body(
            "CASE n OF 1: x := 1; y := 2; 2: x := 3; END_CASE")));
        Assert.Equal(2, statement.Branches.Count);
        Assert.Equal(2, statement.Branches[0].Body.Count);
    }

    [Fact]
    public void A_negative_CASE_label()
    {
        var statement = Assert.IsType<CaseStatement>(Assert.Single(Body("CASE n OF -1: x := 1; END_CASE")));
        Assert.IsType<UnaryExpression>(statement.Branches[0].Labels[0].From);
    }

    [Fact]
    public void FOR_has_an_optional_BY()
    {
        var plain = Assert.IsType<ForStatement>(Assert.Single(Body("FOR i := 1 TO 10 DO s := s + i; END_FOR")));
        Assert.Null(plain.Step);
        Assert.Equal("i", plain.Counter.FullName);
        var stepped = Assert.IsType<ForStatement>(Assert.Single(Body("FOR i := 10 TO 0 BY -2 DO EXIT; END_FOR;")));
        Assert.NotNull(stepped.Step);
        Assert.IsType<ExitStatement>(Assert.Single(stepped.Body));
    }

    [Fact]
    public void WHILE_and_REPEAT()
    {
        var loop = Assert.IsType<WhileStatement>(Assert.Single(Body("WHILE a < 3 DO a := a + 1; END_WHILE")));
        Assert.Single(loop.Body);
        var repeat = Assert.IsType<RepeatStatement>(Assert.Single(Body("REPEAT a := a + 1; UNTIL a > 3 END_REPEAT")));
        Assert.Single(repeat.Body);
        Assert.Equal(">", Binary(repeat.Until).Op);
    }

    [Fact]
    public void RETURN_and_the_empty_statement()
    {
        IReadOnlyList<Statement> body = Body("RETURN; ;");
        Assert.IsType<ReturnStatement>(body[0]);
        Assert.IsType<EmptyStatement>(body[1]);
    }

    [Fact]
    public void Keywords_in_any_case()
    {
        Assert.IsType<IfStatement>(Assert.Single(Body("if a then x := 1; end_if")));
    }

    // ---- places ----

    [Fact]
    public void A_node_starts_at_its_first_token_and_runs_to_its_last_on_the_same_line()
    {
        IReadOnlyList<Statement> body = Body("a := 1;\n  b := c + 22;");
        IecOrigin origin = body[1].Origin;
        Assert.Equal(2, origin.Line);
        Assert.Equal(3, origin.Column);
        Assert.Equal("b := c + 22".Length, origin.Length);
    }

    [Fact]
    public void A_node_over_several_lines_is_just_its_first_token()
    {
        IReadOnlyList<Statement> body = Body("IF a THEN\n  x := 1;\nEND_IF");
        IecOrigin origin = body[0].Origin;
        Assert.Equal(1, origin.Line);
        Assert.Equal(1, origin.Column);
        Assert.Equal(2, origin.Length);
    }

    // ---- errors and recovery ----

    private static IReadOnlyList<IecDiagnostic> Errors(string source)
    {
        StParseResult<IReadOnlyList<Statement>> result = StParser.ParseBody(source);
        return result.Diagnostics.Where(d => d.Severity == IecSeverity.Error).ToList();
    }

    [Fact]
    public void A_missing_END_IF_is_reported_at_the_IF()
    {
        IReadOnlyList<IecDiagnostic> errors = Errors("x := 0;\nIF a THEN\n  x := 1;\n");
        IecDiagnostic error = Assert.Single(errors);
        Assert.Equal(IecCodes.MissingEnd, error.Code);
        Assert.Equal(2, error.Origin.Line);
        Assert.Equal(1, error.Origin.Column);
        Assert.Equal("IF", error.Args[0]);
        Assert.Equal(2, error.Args[1]);
        Assert.Equal("END_IF", error.Args[2]);
    }

    [Fact]
    public void Two_errors_on_different_lines_give_two_messages()
    {
        IReadOnlyList<IecDiagnostic> errors = Errors("x := ;\ny := 1;\nz := * 2;\nw := 3;");
        Assert.Equal(2, errors.Count);
        Assert.Equal(1, errors[0].Origin.Line);
        Assert.Equal(3, errors[1].Origin.Line);
    }

    [Fact]
    public void One_error_gives_one_message_and_the_statements_after_it_are_kept()
    {
        StParseResult<IReadOnlyList<Statement>> result = StParser.ParseBody("a := 1 +;\nb := 2;\nc := 3;");
        Assert.Single(result.Diagnostics, d => d.Severity == IecSeverity.Error);
        Assert.Contains(result.Value, s => s is AssignmentStatement a && Name(a.Target) == "c");
    }

    [Fact]
    public void A_missing_semicolon_is_reported_once_at_the_end_of_the_line_where_it_is_missing_and_parsing_goes_on()
    {
        // Plan 73: the place is just after the last token of line 1 (the "1" is column 6), not on the "b" of line 2.
        // Plan 75: its own code, and the arguments name only the semicolon, not the "b" of line 2.
        StParseResult<IReadOnlyList<Statement>> result = StParser.ParseBody("a := 1\nb := 2;");
        IecDiagnostic error = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.ClosingTokenMissing, error.Code);
        Assert.Equal(1, error.Origin.Line);
        Assert.Equal(7, error.Origin.Column);
        Assert.Equal(1, error.Origin.Length);
        Assert.Equal(new object?[] { ";" }, error.Args.ToArray());
        Assert.Equal(2, result.Value.Count);
    }

    [Theory]
    [InlineData("a := 1\nb := 2;", 1, 7)]
    [InlineData("a := 1   \nb := 2;", 1, 7)]                // spaces after the last token do not move the place
    [InlineData("a := 1 (* note *)\nb := 2;", 1, 7)]         // nor does a comment: the semicolon goes before it
    [InlineData("a := 1 b := 2;", 1, 7)]                      // on one line the place is also just after the last token
    [InlineData("a := 1", 1, 7)]                              // at the end of the text
    [InlineData("a := 1\n\n\n", 1, 7)]                        // empty lines after it do not count
    [InlineData("x := 0;\nIF a THEN\n  x := 1\nEND_IF", 3, 9)]  // before END_IF: on the statement, not on the END_IF line
    [InlineData("EXIT\nb := 2;", 1, 5)]
    [InlineData("RETURN\nb := 2;", 1, 7)]
    [InlineData("f(1)\nb := 2;", 1, 5)]                       // a call as a statement
    public void A_missing_semicolon_is_reported_just_after_the_last_token_before_it(string source, int line, int column)
    {
        IecDiagnostic error = Assert.Single(Errors(source), d => d.Code == IecCodes.ClosingTokenMissing);
        Assert.Equal(line, error.Origin.Line);
        Assert.Equal(column, error.Origin.Column);
        Assert.Equal(1, error.Origin.Length);
    }

    [Fact]
    public void A_missing_semicolon_in_a_declaration_is_reported_on_the_line_of_the_declaration()
    {
        StParseResult<IReadOnlyList<VariableBlock>> result = StParser.ParseDeclarations("VAR\n  a : INT\n  b : INT;\nEND_VAR", "PLC_PRG");
        IecDiagnostic error = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.ClosingTokenMissing, error.Code);
        Assert.Equal(IecPart.Declaration, error.Origin.Part);
        Assert.Equal("PLC_PRG", error.Origin.Pou);
        Assert.Equal(2, error.Origin.Line);
        Assert.Equal(10, error.Origin.Column);
        Assert.Equal(1, error.Origin.Length);
        Assert.Equal(2, Assert.Single(result.Value).Variables.Count);
    }

    [Fact]
    public void The_place_of_a_missing_semicolon_keeps_the_pou_and_the_part_of_the_text()
    {
        StParseResult<IReadOnlyList<Statement>> result = StParser.ParseBody("a := 1\nb := 2;", "PLC_PRG");
        IecDiagnostic error = Assert.Single(result.Diagnostics);
        Assert.Equal("PLC_PRG", error.Origin.Pou);
        Assert.Equal(IecPart.Body, error.Origin.Part);
    }

    [Theory]
    [InlineData("IF a > 1\n  x := 1;\nEND_IF", 1, 9, "THEN")]
    [InlineData("WHILE a < 3\n  x := 1;\nEND_WHILE", 1, 12, "DO")]
    [InlineData("FOR i := 1 TO 3\n  x := 1;\nEND_FOR", 1, 16, "DO")]
    [InlineData("CASE x\n  1: y := 1;\nEND_CASE", 1, 7, "OF")]
    [InlineData("a := (1 + 2\nb := 3;", 1, 12, ")")]
    [InlineData("a := f(1, 2\nb := 3;", 1, 12, ")")]
    public void A_missing_THEN_DO_OF_or_closing_bracket_is_reported_just_after_the_last_token_before_it(string source, int line, int column, string expected)
    {
        IecDiagnostic error = Errors(source).First(d => d.Code == IecCodes.ClosingTokenMissing);
        Assert.Equal(new object?[] { expected }, error.Args.ToArray());
        Assert.Equal(line, error.Origin.Line);
        Assert.Equal(column, error.Origin.Column);
        Assert.Equal(1, error.Origin.Length);
    }

    [Theory]
    [InlineData("a\nb := 1;", ":=", 2, 1)]                                 // not a closing token: stays on the token that stands there
    [InlineData("REPEAT\n  x := 1;\nEND_REPEAT", "UNTIL", 3, 1)]           // the END_REPEAT is where UNTIL should have been
    [InlineData("FOR i := 1\n  DO\nEND_FOR", "TO", 2, 3)]
    public void A_missing_token_that_is_not_a_closing_one_is_still_reported_where_the_next_token_stands(string source, string expected, int line, int column)
    {
        IecDiagnostic error = Errors(source).First(d => d.Code == IecCodes.Expected);
        Assert.Equal(expected, error.Args[0]);
        Assert.Equal(line, error.Origin.Line);
        Assert.Equal(column, error.Origin.Column);
        Assert.DoesNotContain(Errors(source), d => d.Code == IecCodes.ClosingTokenMissing);     // plan 75: only the closing tokens have their own code
    }

    [Fact]
    public void A_missing_semicolon_after_a_lexer_error_is_not_reported_at_all()
    {
        StParseResult<IReadOnlyList<Statement>> result = StParser.ParseBody("a := 1 ?\nb := 2;");
        IecDiagnostic only = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.UnknownCharacter, only.Code);
    }

    [Fact]
    public void A_statement_cannot_start_with_an_operator()
    {
        IecDiagnostic error = Assert.Single(Errors("* 3;"));
        Assert.Equal(IecCodes.UnexpectedToken, error.Code);
    }

    [Fact]
    public void A_stray_END_IF_is_reported_and_skipped()
    {
        StParseResult<IReadOnlyList<Statement>> result = StParser.ParseBody("a := 1;\nEND_IF\nb := 2;");
        Assert.Single(result.Diagnostics);
        Assert.Equal(2, result.Value.Count);
    }

    [Fact]
    public void A_lexer_error_is_not_reported_a_second_time_by_the_parser()
    {
        StParseResult<IReadOnlyList<Statement>> result = StParser.ParseBody("a := 1 ? 2;\nb := 3;");
        IecDiagnostic only = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.UnknownCharacter, only.Code);
    }

    [Fact]
    public void Parsing_every_prefix_of_the_acceptance_program_stops_and_does_not_throw()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot(), "codesys", "acceptatie", "PLC_PRG.st"));
        for (int length = 0; length <= source.Length; length++)
        {
            string prefix = source[..length];
            StParseResult<StUnit> result = StParser.ParseUnit(prefix);
            Assert.NotNull(result.Value);
            Assert.NotNull(StParser.ParseBody(prefix).Value);
            Assert.NotNull(StParser.ParseDeclarations(prefix).Value);
        }
    }

    [Fact]
    public void Odd_input_does_not_hang_or_throw()
    {
        string[] inputs =
        {
            "", ")", "(", ";;;", "END_VAR", "VAR", "VAR x", "VAR x :", "VAR x : INT", "IF", "IF THEN", "CASE", "CASE x OF",
            "CASE x OF 1:", "FOR", "FOR i :=", "WHILE", "REPEAT", "REPEAT UNTIL", ":= :=", "a := (((", "f(", "f(x :=", "a.", "a[",
            "a^", "PROGRAM", "PROGRAM x VAR", "FUNCTION", "FUNCTION f", "TYPE", "'abc", "(* open", "{ open", "x := 99999999999999999999;",
        };
        foreach (string input in inputs)
        {
            Assert.NotNull(StParser.ParseUnit(input).Value);
            Assert.NotNull(StParser.ParseBody(input).Value);
            Assert.NotNull(StParser.ParseDeclarations(input).Value);
        }
    }

    // ---- declarations and programs ----

    [Fact]
    public void A_program_with_variables_and_a_body()
    {
        StParseResult<StUnit> result = StParser.ParseUnit(
            "PROGRAM PLC_PRG\nVAR\n  bRun : BOOL;\n  nStep : INT := 10;\n  a, b : UDINT;\nEND_VAR\nbRun := TRUE;\nEND_PROGRAM");
        Assert.Empty(result.Diagnostics);
        var pou = Assert.IsType<Pou>(Assert.Single(result.Value.Pous));
        Assert.Equal("PLC_PRG", pou.Name);
        VariableBlock block = Assert.Single(pou.Blocks);
        Assert.Equal(VarKind.Local, block.Kind);
        Assert.Equal(new[] { "bRun", "nStep", "a", "b" }, block.Variables.Select(v => v.Name));
        Assert.Equal("INT", Assert.IsType<NamedType>(block.Variables[1].Type).Name);
        Assert.NotNull(block.Variables[1].Initial);
        Assert.Null(block.Variables[0].Initial);
        Assert.Single(pou.Body);
    }

    [Fact]
    public void END_PROGRAM_may_be_missing()
    {
        StParseResult<StUnit> result = StParser.ParseUnit("PROGRAM p\nVAR x : INT; END_VAR\nx := 1;\n");
        Assert.Empty(result.Diagnostics);
        Assert.Single(Assert.IsType<Pou>(Assert.Single(result.Value.Pous)).Body);
    }

    [Fact]
    public void Without_a_PROGRAM_line_the_given_name_is_used()
    {
        StParseResult<StUnit> result = StParser.ParseUnit("VAR x : INT; END_VAR\nx := 1;", "PLC_PRG");
        Assert.Empty(result.Diagnostics);
        Assert.Equal("PLC_PRG", Assert.Single(result.Value.Pous).Name);
    }

    [Theory]
    [InlineData("VAR_INPUT", VarKind.Input)]
    [InlineData("VAR_OUTPUT", VarKind.Output)]
    [InlineData("VAR_GLOBAL", VarKind.Global)]
    [InlineData("VAR_IN_OUT", VarKind.InOut)]
    [InlineData("VAR_EXTERNAL", VarKind.External)]
    [InlineData("VAR_TEMP", VarKind.Temp)]
    public void The_kinds_of_a_VAR_block(string keyword, VarKind kind)
    {
        StParseResult<IReadOnlyList<VariableBlock>> result = StParser.ParseDeclarations(keyword + "\n x : INT;\nEND_VAR");
        Assert.Empty(result.Diagnostics);
        Assert.Equal(kind, Assert.Single(result.Value).Kind);
    }

    [Fact]
    public void CONSTANT_RETAIN_and_PERSISTENT_are_read()
    {
        StParseResult<IReadOnlyList<VariableBlock>> result = StParser.ParseDeclarations(
            "VAR CONSTANT\n k : INT := 5;\nEND_VAR\nVAR RETAIN\n n : UDINT;\nEND_VAR\nVAR_GLOBAL PERSISTENT\n g : INT;\nEND_VAR\nVAR_GLOBAL CONSTANT RETAIN\n h : INT := 1;\nEND_VAR");
        Assert.Empty(result.Diagnostics);
        Assert.True(result.Value[0].IsConstant);
        Assert.True(result.Value[1].IsRetain);
        Assert.True(result.Value[2].IsPersistent);
        Assert.True(result.Value[3].IsConstant && result.Value[3].IsRetain);
    }

    [Fact]
    public void A_global_list_with_addresses()
    {
        StParseResult<StUnit> result = StParser.ParseUnit(
            "VAR_GLOBAL\n  iStart AT %IX0.0 : BOOL;\n  oLamp AT %QX0.3 : BOOL;\n  wCount AT %MW10 : WORD;\nEND_VAR");
        Assert.Empty(result.Diagnostics);
        Assert.Empty(result.Value.Pous);
        VariableBlock block = Assert.Single(result.Value.GlobalBlocks);
        Assert.Equal(new[] { "%IX0.0", "%QX0.3", "%MW10" }, block.Variables.Select(v => v.Address));
    }

    [Fact]
    public void An_instance_of_a_block_is_a_named_type_at_this_level()
    {
        StParseResult<IReadOnlyList<VariableBlock>> result = StParser.ParseDeclarations("VAR tonPush : TON; END_VAR");
        Assert.Equal("TON", Assert.IsType<NamedType>(Assert.Single(Assert.Single(result.Value).Variables).Type).Name);
    }

    [Fact]
    public void A_missing_type_or_END_VAR_is_reported()
    {
        Assert.Contains(StParser.ParseDeclarations("VAR x : ; END_VAR").Diagnostics, d => d.Code == IecCodes.TypeExpected);
        IecDiagnostic missing = Assert.Single(StParser.ParseDeclarations("VAR x : INT;\n").Diagnostics);
        Assert.Equal(IecCodes.MissingEnd, missing.Code);
        Assert.Equal("END_VAR", missing.Args[2]);
    }

    // ---- unsupported constructs ----

    [Theory]
    [InlineData("p : POINTER TO INT;", "POINTER TO")]
    [InlineData("p : REFERENCE TO INT;", "REFERENCE TO")]
    [InlineData("a : ARRAY[0..9] OF INT;", "ARRAY")]
    [InlineData("a : ARRAY[0..9] OF INT := [1, 2, 3];", "ARRAY")]
    [InlineData("s : STRUCT x : INT; y : INT; END_STRUCT;", "STRUCT")]
    [InlineData("e : (red, green, blue);", "enumeration")]
    public void An_unsupported_type_keeps_the_variable_and_its_name(string declaration, string construct)
    {
        StParseResult<IReadOnlyList<VariableBlock>> result = StParser.ParseDeclarations("VAR\n" + declaration + "\n  n : INT;\nEND_VAR");
        Assert.Empty(result.Diagnostics);
        VariableBlock block = Assert.Single(result.Value);
        Assert.Equal(2, block.Variables.Count);
        Assert.Equal(construct, Assert.IsType<UnsupportedType>(block.Variables[0].Type).Construct);
        Assert.Equal("INT", Assert.IsType<NamedType>(block.Variables[1].Type).Name);
    }

    [Fact]
    public void The_unsupported_type_is_placed_where_it_stands()
    {
        StParseResult<IReadOnlyList<VariableBlock>> result = StParser.ParseDeclarations("VAR\n    pTeller : POINTER TO WORD;\nEND_VAR");
        IecOrigin origin = Assert.Single(Assert.Single(result.Value).Variables).Type.Origin;
        Assert.Equal(2, origin.Line);
        Assert.Equal(15, origin.Column);
    }

    [Theory]
    [InlineData("STRING")]
    [InlineData("STRING(80)")]
    [InlineData("STRING[80]")]
    [InlineData("WSTRING")]
    [InlineData("LINT")]
    [InlineData("DATE")]
    public void Type_names_the_binder_rejects_are_still_named_types(string type)
    {
        StParseResult<IReadOnlyList<VariableBlock>> result = StParser.ParseDeclarations("VAR s : " + type + "; END_VAR");
        Assert.Empty(result.Diagnostics);
        Assert.IsType<NamedType>(Assert.Single(Assert.Single(result.Value).Variables).Type);
    }

    [Fact]
    public void A_pointer_array_index_and_bit_access_are_unsupported_expressions_on_both_sides()
    {
        IReadOnlyList<Statement> body = Body("pTeller^ := pTeller^ + 1;\nnGrootte := SIZEOF(wTeller);\noRunLamp := wTeller.0;\na[2] := b[i];");
        var first = Assert.IsType<AssignmentStatement>(body[0]);
        Assert.Equal("^", Assert.IsType<UnsupportedExpression>(first.Target).Construct);
        Assert.Equal(1, first.Target.Origin.Line);
        Assert.Equal("SIZEOF", Assert.IsType<CallExpression>(Assert.IsType<AssignmentStatement>(body[1]).Value).Target.FullName);
        Assert.Equal("bit access", Assert.IsType<UnsupportedExpression>(Assert.IsType<AssignmentStatement>(body[2]).Value).Construct);
        var indexed = Assert.IsType<AssignmentStatement>(body[3]);
        Assert.Equal("[]", Assert.IsType<UnsupportedExpression>(indexed.Target).Construct);
        Assert.Equal("[]", Assert.IsType<UnsupportedExpression>(indexed.Value).Construct);
    }

    [Fact]
    public void CONTINUE_is_unsupported()
    {
        var statement = Assert.IsType<UnsupportedStatement>(Assert.Single(Body("CONTINUE;")));
        Assert.Equal("CONTINUE", statement.Construct);
    }

    [Theory]
    [InlineData("FUNCTION_BLOCK FB_X\nVAR a : INT; END_VAR\na := 1;\nEND_FUNCTION_BLOCK", "FUNCTION_BLOCK", "FB_X")]
    [InlineData("FUNCTION F : INT\nVAR_INPUT x : INT; END_VAR\nF := x;\nEND_FUNCTION", "FUNCTION", "F")]
    [InlineData("TYPE T_X :\nSTRUCT a : INT; END_STRUCT\nEND_TYPE", "TYPE", "T_X")]
    public void A_unit_that_is_not_supported_is_skipped_up_to_its_end(string source, string construct, string name)
    {
        StParseResult<StUnit> result = StParser.ParseUnit(source + "\nPROGRAM P\nVAR x : INT; END_VAR\nx := 1;\nEND_PROGRAM");
        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Value.Pous.Count);
        var skipped = Assert.IsType<UnsupportedPou>(result.Value.Pous[0]);
        Assert.Equal(construct, skipped.Construct);
        Assert.Equal(name, skipped.Name);
        Assert.IsType<Pou>(result.Value.Pous[1]);
    }

    [Fact]
    public void The_acceptance_program_is_read_without_a_message()
    {
        string acceptance = File.ReadAllText(Path.Combine(RepoRoot(), "codesys", "acceptatie", "PLC_PRG.st"));
        StParseResult<StUnit> unit = StParser.ParseUnit(acceptance, "PLC_PRG");
        Assert.Empty(unit.Diagnostics);
        var pou = Assert.IsType<Pou>(Assert.Single(unit.Value.Pous));
        Assert.Equal("PLC_PRG", pou.Name);
        Assert.Contains(pou.Blocks.SelectMany(b => b.Variables), v => v.Name == "tonPush" && v.Type is NamedType { Name: "TON" });
        Assert.Contains(pou.Body, s => s is CallStatement c && c.Call.Target.FullName == "tonPush");
    }

    internal static string RepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FactorySim.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("FactorySim.sln not found above the test directory.");
    }
}
