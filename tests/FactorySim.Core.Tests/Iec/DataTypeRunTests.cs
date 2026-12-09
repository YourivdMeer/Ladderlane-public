using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 77: aliases, enumerations and structures, bound and run from a text with <c>TYPE</c> blocks.</summary>
public class DataTypeRunTests
{
    private const string Colors = "TYPE Color : (Red, Green, Blue); END_TYPE\n";

    private const string Points =
        "TYPE\n"
        + "  Point : STRUCT x : INT; y : INT := 3; END_STRUCT\n"
        + "  Line : STRUCT a : Point; b : Point; nWidth : UINT := 7; END_STRUCT\n"
        + "END_TYPE\n";

    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool, false, null, true),
        new("IO", "oLamp", IecType.Bool),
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

    // ---- enumerations ----

    [Fact]
    public void An_enumeration_in_a_CASE_with_bare_member_names_picks_the_branch()
    {
        PlcProgram program = Compile(
            Colors + Program(
                "e : Color; n : INT;",
                "CASE e OF\n  Red: n := 10;\n  Green: n := 20;\n  Blue: n := 30;\nEND_CASE;\nIF n = 20 THEN e := Blue; ELSE e := Green; END_IF;"));
        Scans(program, 1);
        Assert.Equal(10L, program.Get("n"));              // Red is the first member and so the start value
        Scans(program, 1);
        Assert.Equal(20L, program.Get("n"));              // e was set to Green by the first scan
        Scans(program, 1);
        Assert.Equal(30L, program.Get("n"));
    }

    [Fact]
    public void The_start_value_of_an_enumeration_is_its_first_member_and_not_zero()
    {
        PlcProgram program = Compile("TYPE Mode : (Off := 1, On := 2); END_TYPE\n" + Program("e : Mode;", "e := e;"));
        Assert.Equal(1L, program.Get("e"));
    }

    [Fact]
    public void A_member_without_a_value_is_one_more_than_the_member_before_it()
    {
        PlcProgram program = Compile(
            "TYPE T : (A, B := 5, C, D := -2, E); END_TYPE\n" + Program("a : T; b : T := B; c : T := C; d : T := D; e : T := E;", "a := A;"));
        Assert.Equal(0L, program.Get("a"));
        Assert.Equal(5L, program.Get("b"));
        Assert.Equal(6L, program.Get("c"));
        Assert.Equal(-2L, program.Get("d"));
        Assert.Equal(-1L, program.Get("e"));
    }

    [Fact]
    public void A_member_can_be_written_with_the_type_in_front_and_an_enumeration_can_have_a_start_value_of_its_own()
    {
        PlcProgram program = Compile(
            "TYPE Color : (Red, Green, Blue) := Blue; END_TYPE\n"
            + Program("a : Color; b : Color := Color.Green; n : INT;", "IF a = Color.Blue THEN n := 1; END_IF;\nIF b <> Green THEN n := 99; END_IF;"));
        Assert.Equal(2L, program.Get("a"));               // the start value of the type
        Assert.Equal(1L, program.Get("b"));               // a start value of the variable wins
        Scans(program, 1);
        Assert.Equal(1L, program.Get("n"));
    }

    [Fact]
    public void An_enumeration_value_goes_into_a_number_but_a_number_does_not_go_into_an_enumeration()
    {
        PlcProgram program = Compile(
            "TYPE Mode : (Off := 1, On := 7); END_TYPE\n" + Program("e : Mode := On; n : INT; d : DINT; r : REAL;", "n := e;\nd := e;"));
        Scans(program, 1);
        Assert.Equal(7L, program.Get("n"));
        Assert.Equal(7L, program.Get("d"));

        Assert.Contains(IecCodes.EnumMismatch, Codes(Colors + Program("e : Color; n : INT;", "e := 1;")));
        Assert.Contains(IecCodes.EnumMismatch, Codes(Colors + Program("e : Color; n : INT;", "e := n;")));
        Assert.Contains(IecCodes.EnumMismatch, Codes(Colors + Program("e : Color; b : BOOL;", "b := e;")));
        Assert.Contains(IecCodes.EnumMismatch, Codes(Colors + "TYPE Other : (Up, Down); END_TYPE\n" + Program("e : Color; o : Other;", "e := o;")));
    }

    [Fact]
    public void Enumerations_can_be_compared_for_equality_only_and_not_with_a_number()
    {
        Assert.Empty(Codes(Colors + Program("e : Color; b : BOOL;", "b := e = Red;\nb := e <> Color.Blue;\nb := Red = Green;")));
        Assert.Equal(new[] { IecCodes.OperatorNotApplicable }, Codes(Colors + Program("e : Color; b : BOOL;", "b := e < Blue;")));
        Assert.Equal(new[] { IecCodes.OperandMismatch }, Codes(Colors + Program("e : Color; b : BOOL;", "b := e = 1;")));
        Assert.Equal(new[] { IecCodes.OperatorNotApplicable }, Codes(Colors + Program("e : Color; n : INT;", "n := e + 1;")));
    }

    [Fact]
    public void A_bare_member_name_that_two_enumerations_have_is_ambiguous_but_the_type_in_front_works()
    {
        string types = "TYPE A : (One, Two); END_TYPE\nTYPE B : (Two, Three); END_TYPE\n";
        BindResult result = Bind(types + Program("a : A; n : INT;", "IF a = Two THEN n := 1; END_IF;"));
        IecDiagnostic message = Assert.Single(result.Diagnostics, d => d.Code == IecCodes.EnumMemberAmbiguous);
        Assert.Equal("Two", message.Args[0]);
        Assert.Equal("A, B", message.Args[1]);
        Assert.Equal("A.Two", message.Args[2]);
        Assert.Empty(Codes(types + Program("a : A; n : INT;", "IF a = A.Two THEN n := 1; END_IF;\nIF a = One THEN n := 2; END_IF;")));
    }

    [Fact]
    public void A_variable_with_the_name_of_a_member_wins_over_the_member()
    {
        PlcProgram program = Compile(Colors + Program("Red : INT := 42; n : INT;", "n := Red;"));
        Scans(program, 1);
        Assert.Equal(42L, program.Get("n"));
    }

    [Fact]
    public void A_member_that_does_not_exist_and_a_member_that_is_written_to_are_reported()
    {
        BindResult missing = Bind(Colors + Program("e : Color;", "e := Color.Purple;"));
        IecDiagnostic message = Assert.Single(missing.Diagnostics, d => d.Code == IecCodes.EnumNoSuchMember);
        Assert.Equal(new object?[] { "Color", "Purple", "Red, Green, Blue" }, message.Args);
        Assert.Contains(IecCodes.ConstantWritten, Codes(Colors + Program("e : Color;", "Red := e;")));
    }

    [Fact]
    public void A_CASE_on_an_enumeration_takes_members_and_ranges_of_that_enumeration_only()
    {
        PlcProgram program = Compile(
            Colors + Program("e : Color := Blue; n : INT;", "CASE e OF\n  Red..Green: n := 1;\n  Blue: n := 2;\nEND_CASE;"));
        Scans(program, 1);
        Assert.Equal(2L, program.Get("n"));
        Assert.Contains(IecCodes.EnumMismatch, Codes(Colors + Program("e : Color; n : INT;", "CASE e OF\n  1: n := 1;\nEND_CASE;")));
        Assert.Contains(
            IecCodes.EnumMismatch,
            Codes(Colors + "TYPE Other : (Up, Down); END_TYPE\n" + Program("e : Color; n : INT;", "CASE e OF\n  Other.Up: n := 1;\nEND_CASE;")));
    }

    [Fact]
    public void The_members_of_an_enumeration_are_checked_where_it_is_declared()
    {
        Assert.Contains(IecCodes.DuplicateName, Codes("TYPE T : (A, B, A); END_TYPE\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(IecCodes.NotConstant, Codes("TYPE T : (A := 1 / 0); END_TYPE\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(IecCodes.LiteralOutOfRange, Codes("TYPE T : (A := 40000); END_TYPE\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(IecCodes.EnumMismatch, Codes("TYPE T : (A, B) := 3; END_TYPE\n" + Program("n : INT;", "n := 1;")));
    }

    // ---- aliases ----

    [Fact]
    public void An_alias_is_the_type_it_stands_for_and_can_have_a_start_value()
    {
        PlcProgram program = Compile(
            "TYPE Speed : INT := 100; Faster : Speed; END_TYPE\n"
            + Program("v : Speed; w : Faster; x : Speed := 5; n : INT; d : DINT;", "n := v;\nd := w + x;\nv := n + 1;"));
        Assert.Equal(100L, program.Get("v"));
        Assert.Equal(100L, program.Get("w"));
        Assert.Equal(5L, program.Get("x"));
        Scans(program, 1);
        Assert.Equal(100L, program.Get("n"));
        Assert.Equal(105L, program.Get("d"));
        Assert.Equal(101L, program.Get("v"));
    }

    [Fact]
    public void An_alias_of_an_enumeration_or_a_structure_is_that_enumeration_or_structure()
    {
        PlcProgram program = Compile(
            Colors + Points + "TYPE Shade : Color; Spot : Point; END_TYPE\n"
            + Program("s : Shade := Green; p : Spot; c : Color;", "c := s;\np.x := 4;"));
        Scans(program, 1);
        Assert.Equal(1L, program.Get("c"));
        Assert.Equal(4L, program.Get("p.x"));
        Assert.Equal(3L, program.Get("p.y"));
    }

    [Fact]
    public void An_alias_that_leads_back_to_itself_is_a_recursion_with_its_chain()
    {
        BindResult result = Bind("TYPE A : B; B : A; END_TYPE\n" + Program("n : INT;", "n := 1;"));
        IecDiagnostic message = Assert.Single(result.Diagnostics, d => d.Code == IecCodes.Recursion);
        Assert.Contains("A", message.Args[0]!.ToString());
        Assert.Contains("→", message.Args[0]!.ToString());
        Assert.Contains(IecCodes.Recursion, Codes("TYPE A : A; END_TYPE\n" + Program("n : INT;", "n := 1;")));
    }

    [Fact]
    public void A_type_with_an_unknown_type_is_reported_where_it_is_declared_and_a_type_may_come_after_its_user()
    {
        Assert.Equal(new[] { IecCodes.UnknownType }, Codes("TYPE A : Missing; END_TYPE\n" + Program("n : INT;", "n := 1;")));
        PlcProgram program = Compile(Program("p : Point;", "p.x := 2;") + Points);
        Scans(program, 1);
        Assert.Equal(2L, program.Get("p.x"));
    }

    [Fact]
    public void A_type_cannot_have_the_name_of_a_built_in_type_or_a_name_that_is_used_already()
    {
        Assert.Contains(IecCodes.TypeNameReserved, Codes("TYPE INT : (A, B); END_TYPE\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(IecCodes.TypeNameReserved, Codes("TYPE Time : INT; END_TYPE\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(IecCodes.DuplicateName, Codes("TYPE A : INT; A : DINT; END_TYPE\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(
            IecCodes.DuplicateName,
            Codes("TYPE A : INT; END_TYPE\nFUNCTION_BLOCK A\nVAR x : INT; END_VAR\nEND_FUNCTION_BLOCK\n" + Program("n : INT;", "n := 1;")));
    }

    // ---- structures ----

    [Fact]
    public void A_structure_keeps_its_fields_and_their_start_values_between_scans()
    {
        PlcProgram program = Compile(
            Points + Program("p : Point; q : Point;", "p.x := p.x + 1;\nq.y := q.y + p.y;"));
        Assert.Equal(3L, program.Get("p.y"));
        Scans(program, 2);
        Assert.Equal(2L, program.Get("p.x"));
        Assert.Equal(0L, program.Get("q.x"));              // a second variable has its own fields
        Assert.Equal(9L, program.Get("q.y"));
        program.ColdStart();
        Assert.Equal(0L, program.Get("p.x"));
        Assert.Equal(3L, program.Get("q.y"));
    }

    [Fact]
    public void A_structure_in_a_structure_is_reached_with_dotted_names_and_has_start_values_at_every_level()
    {
        PlcProgram program = Compile(
            Points + Program("l : Line; n : INT;", "l.a.x := 5;\nl.b.y := l.a.x + l.b.y;\nn := l.b.y;\nl.nWidth := l.nWidth + 1;"));
        Assert.Equal(3L, program.Get("l.a.y"));
        Assert.Equal(7L, program.Get("l.nWidth"));
        Scans(program, 1);
        Assert.Equal(8L, program.Get("n"));
        Assert.Equal(8L, program.Get("l.nWidth"));
    }

    [Fact]
    public void The_fields_of_a_structure_are_slots_after_the_place_of_the_structure_in_the_order_of_the_declaration()
    {
        BindResult result = Bind(Points + Program("l : Line;", "l.a.x := 1;"));
        IReadOnlyList<VariableSlot> slots = result.Programs[0].Slots;
        Assert.Equal(
            new[] { "l", "l.a", "l.a.x", "l.a.y", "l.b", "l.b.x", "l.b.y", "l.nWidth" },
            slots.Where(s => !s.IsExternal).Select(s => s.Name));
        VariableSlot place = slots.Single(s => s.Name == "l");
        Assert.NotNull(place.Origin);
        Assert.True(place.Type.IsStruct);
        Assert.Null(place.Initial);
        Assert.All(slots.Where(s => s.Name.StartsWith("l.", StringComparison.Ordinal)), s => Assert.Null(s.Origin));
        Assert.All(slots.Where(s => s.Name.StartsWith("l.", StringComparison.Ordinal)), s => Assert.Equal("l", s.StructName));
        Assert.All(slots.Where(s => s.Name.StartsWith("l.", StringComparison.Ordinal)), s => Assert.Null(s.Instance));
    }

    [Fact]
    public void A_structure_goes_into_a_structure_of_the_same_type_field_by_field()
    {
        PlcProgram program = Compile(
            Points + Program("a : Line; b : Line;", "a.a.x := 1;\na.b.y := 9;\nb := a;\na.a.x := 2;"));
        Scans(program, 1);
        Assert.Equal(1L, program.Get("b.a.x"));
        Assert.Equal(9L, program.Get("b.b.y"));
        Assert.Equal(2L, program.Get("a.a.x"));            // a copy, not a reference
    }

    [Fact]
    public void A_structure_that_goes_into_something_else_is_reported()
    {
        string both = Points + "TYPE Other : STRUCT x : INT; END_STRUCT END_TYPE\n";
        Assert.Contains(IecCodes.StructTypeMismatch, Codes(both + Program("p : Point; o : Other;", "p := o;")));
        Assert.Contains(IecCodes.StructTypeMismatch, Codes(Points + Program("p : Point;", "p := 1;")));
        Assert.Contains(IecCodes.StructTypeMismatch, Codes(Points + Program("p : Point; n : INT;", "n := 1;\np := n;")));
        IecDiagnostic noValue = Assert.Single(Bind(Points + Program("p : Point; n : INT;", "n := p;")).Diagnostics, d => d.Code == IecCodes.StructIsNoValue);
        Assert.Equal("p", noValue.Args[0]);
        Assert.Equal("p.x", noValue.Args[1]);
        Assert.Contains(IecCodes.StructIsNoValue, Codes(Points + Program("p : Point; b : BOOL;", "IF p THEN b := TRUE; END_IF;")));
        Assert.Contains(IecCodes.StructIsNoValue, Codes(Points + Program("p : Point; n : INT;", "n := ABS(p);")));
    }

    [Fact]
    public void A_field_that_does_not_exist_is_an_unknown_name()
    {
        Assert.Contains(IecCodes.UnknownName, Codes(Points + Program("p : Point;", "p.z := 1;")));
    }

    [Fact]
    public void A_structure_has_its_fields_checked_where_it_is_declared()
    {
        Assert.Contains(IecCodes.UnknownType, Codes("TYPE S : STRUCT x : Missing; END_STRUCT END_TYPE\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(IecCodes.DuplicateName, Codes("TYPE S : STRUCT x : INT; x : INT; END_STRUCT END_TYPE\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(
            IecCodes.NotYetSupported,
            Codes("TYPE S : STRUCT a : ARRAY [0..3] OF Counter; END_STRUCT END_TYPE\nFUNCTION_BLOCK Counter\nVAR n : INT; END_VAR\nEND_FUNCTION_BLOCK\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(IecCodes.InlineTypeDeclaration, Codes("TYPE S : STRUCT t : STRUCT x : INT; END_STRUCT; END_STRUCT END_TYPE\n" + Program("n : INT;", "n := 1;")));
        Assert.Contains(
            IecCodes.NotPlanned,
            Codes("TYPE S : STRUCT c : Counter; END_STRUCT END_TYPE\nFUNCTION_BLOCK Counter\nVAR n : INT; END_VAR\nEND_FUNCTION_BLOCK\n" + Program("n : INT;", "n := 1;")));
    }

    [Fact]
    public void A_structure_that_contains_itself_is_a_recursion_with_its_chain()
    {
        BindResult direct = Bind("TYPE S : STRUCT x : INT; s : S; END_STRUCT END_TYPE\n" + Program("n : INT;", "n := 1;"));
        Assert.Single(direct.Diagnostics, d => d.Code == IecCodes.Recursion && d.Args[0]!.ToString() == "S → S");
        BindResult indirect = Bind(
            "TYPE A : STRUCT b : B; END_STRUCT END_TYPE\nTYPE B : STRUCT a : A; END_STRUCT END_TYPE\n" + Program("v : A;", "v := v;"));
        Assert.Contains(indirect.Diagnostics, d => d.Code == IecCodes.Recursion && d.Args[0]!.ToString()!.Contains("→"));
    }

    [Fact]
    public void A_structure_with_an_enumeration_field_can_drive_a_CASE_and_an_enumeration_can_come_from_a_structure_field()
    {
        PlcProgram program = Compile(
            Colors + "TYPE Lamp : STRUCT eColor : Color := Green; bOn : BOOL; END_STRUCT END_TYPE\n"
            + Program("l : Lamp; n : INT;", "CASE l.eColor OF\n  Red: n := 1;\n  Green: n := 2;\n  Blue: n := 3;\nEND_CASE;\nl.eColor := Blue;"));
        Scans(program, 1);
        Assert.Equal(2L, program.Get("n"));
        Scans(program, 1);
        Assert.Equal(3L, program.Get("n"));
    }

    [Fact]
    public void An_unused_structure_is_one_warning_and_a_used_field_makes_it_used()
    {
        BindResult unused = Bind(Points + Program("p : Point; n : INT;", "n := 1;"));
        IecDiagnostic warning = Assert.Single(unused.Diagnostics, d => d.Code == IecCodes.UnusedVariable);
        Assert.Equal("p", warning.Args[0]);
        BindResult used = Bind(Points + Program("p : Point;", "p.x := 1;"));
        Assert.DoesNotContain(used.Diagnostics, d => d.Code == IecCodes.UnusedVariable);
    }

    [Fact]
    public void A_start_value_for_a_structure_and_a_STRUCT_or_enumeration_in_a_VAR_block_are_not_supported()
    {
        Assert.Equal(new[] { IecCodes.NotPlanned }, Codes(Points + Program("p : Point := (x := 1);", "p.x := 1;")));
        BindResult inlineStruct = Bind(Program("s : STRUCT x : INT; END_STRUCT;", "n := 1;"));
        IecDiagnostic message = Assert.Single(inlineStruct.Diagnostics, d => d.Code == IecCodes.InlineTypeDeclaration);
        Assert.Equal("STRUCT", message.Args[0]);
        Assert.Contains(IecCodes.InlineTypeDeclaration, Codes(Program("e : (a, b);", "n := 1;")));
    }

    [Fact]
    public void A_whole_structure_as_the_value_of_an_argument_of_a_function_block_is_not_supported_but_its_fields_are_there()
    {
        string block =
            Points + "FUNCTION_BLOCK Sink\nVAR_INPUT p : Point; END_VAR\nVAR_OUTPUT q : Point; END_VAR\nq.x := p.x + 1;\nEND_FUNCTION_BLOCK\n";
        PlcProgram program = Compile(block + Program("s : Sink; r : INT;", "s.p.x := 4;\ns();\nr := s.q.x;"));
        Scans(program, 1);
        Assert.Equal(5L, program.Get("r"));
        Assert.Contains(IecCodes.NotPlanned, Codes(block + Program("s : Sink; v : Point;", "s(p := v);")));
        Assert.Contains(IecCodes.NotPlanned, Codes(block + Program("s : Sink; v : Point;", "s(q => v);")));
    }

    [Fact]
    public void The_structure_in_the_output_of_a_function_block_can_be_read_from_outside_and_the_private_one_cannot()
    {
        string block =
            "TYPE Counts : STRUCT nLow : UINT; nHigh : UINT; END_STRUCT END_TYPE\n"
            + "FUNCTION_BLOCK Sorter\nVAR_OUTPUT stCount : Counts; END_VAR\nVAR stPrivate : Counts; END_VAR\n"
            + "stCount.nHigh := stCount.nHigh + 1;\nstPrivate.nLow := 1;\nEND_FUNCTION_BLOCK\n";
        PlcProgram program = Compile(block + Program("s : Sorter; n : UINT;", "s();\nn := s.stCount.nHigh;"));
        Scans(program, 3);
        Assert.Equal(3L, program.Get("n"));
        Assert.Contains(IecCodes.BlockMemberPrivate, Codes(block + Program("s : Sorter; n : UINT;", "n := s.stPrivate.nLow;")));
        Assert.Contains(IecCodes.BlockOutputWritten, Codes(block + Program("s : Sorter;", "s.stCount.nHigh := 1;")));
        Assert.Contains(IecCodes.BlockOutputWritten, Codes(block + Program("s : Sorter; c : Counts;", "s.stCount := c;")));
    }

    [Fact]
    public void Two_instances_of_a_block_with_a_structure_each_keep_their_own_fields()
    {
        string block = Points + "FUNCTION_BLOCK Walker\nVAR_OUTPUT pos : Point; END_VAR\npos.x := pos.x + pos.y;\nEND_FUNCTION_BLOCK\n";
        PlcProgram program = Compile(block + Program("a : Walker; b : Walker;", "a();\na();\nb();"));
        Scans(program, 1);
        Assert.Equal(6L, program.Get("a.pos.x"));
        Assert.Equal(3L, program.Get("b.pos.x"));
    }

    [Fact]
    public void A_structure_in_an_I_O_program_keeps_working_with_the_scene_variables()
    {
        PlcProgram program = Compile(
            Points + Program("p : Point;", "p.x := p.x + 1;\nIO.oLamp := p.x > 1 AND IO.iStart;"), Io);
        program.Set("IO.iStart", true);
        Scans(program, 2);
        Assert.Equal(true, program.Get("IO.oLamp"));
    }

    // ---- types seen from outside ----

    [Fact]
    public void The_place_of_a_structure_cannot_be_written_from_outside_and_its_fields_can()
    {
        PlcProgram program = Compile(Points + Program("p : Point;", "p.x := 1;"));
        int place = program.Slots.Single(s => s.Name == "p").Index;
        int field = program.Slots.Single(s => s.Name == "p.x").Index;
        Assert.False(program.CanWrite(place));
        Assert.True(program.CanWrite(field));
        Assert.True(program.Write(field, 5));
    }

    [Fact]
    public void An_enumeration_value_can_be_written_from_outside_as_a_number_and_is_shown_by_member_name()
    {
        PlcProgram program = Compile(Colors + Program("e : Color; n : INT;", "n := e;"));
        VariableSlot slot = program.Slots.Single(s => s.Name == "e");
        Assert.Equal("Red", IecLiteral.Format(slot.Type, program.ValueAt(slot.Index)));
        Assert.True(program.Write(slot.Index, 2));
        Scans(program, 1);
        Assert.Equal("Blue", IecLiteral.Format(slot.Type, program.ValueAt(slot.Index)));
        Assert.Equal(2L, program.Get("n"));
        Assert.Equal("7", IecLiteral.Format(slot.Type, PlcValue.Of(7L)));
    }

    [Fact]
    public void A_typed_in_value_for_an_enumeration_is_a_member_with_or_without_the_type_or_a_number()
    {
        PlcProgram program = Compile(Colors + Program("e : Color; n : INT;", "n := e;"));
        IecType type = program.Slots.Single(s => s.Name == "e").Type;
        Assert.Equal(1L, IecLiteral.Parse(type, "Green").Value);
        Assert.Equal(2L, IecLiteral.Parse(type, "color.blue").Value);
        Assert.Equal(5L, IecLiteral.Parse(type, "5").Value);
        IecLiteralResult bad = IecLiteral.Parse(type, "Purple");
        Assert.Equal(IecCodes.ValueInvalid, bad.Error!.Code);
        Assert.Equal("Red", IecLiteral.Example(type));
    }
}
