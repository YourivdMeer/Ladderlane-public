using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 78: <c>ARRAY [a..b] OF T</c>, bound and run from a text. An array is a place without a value with a slot for every element behind it
/// (<c>a[1]</c>, <c>m[2,1]</c>, <c>p[2].x</c>), laid out row by row; an index that is not fixed is worked out while the program runs.
/// </summary>
public class ArrayTests
{
    private const string Points = "TYPE Point : STRUCT x : INT; y : INT := 3; END_STRUCT END_TYPE\n";

    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool, false, null, true),
        new("IO", "oLamp", IecType.Bool),
        new("IO", "nPos", IecType.Int, false, null, true),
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

    // ---- layout ----

    [Fact]
    public void An_array_is_a_place_with_one_slot_per_element_named_with_its_index()
    {
        PlcProgram program = Compile(Program("a : ARRAY [1..3] OF INT;", "a[2] := 5;"));
        Scans(program, 1);
        Assert.Equal(5L, program.Get("a[2]"));
        Assert.Equal(0L, program.Get("a[1]"));
        Assert.Equal(0L, program.Get("a[3]"));

        VariableSlot place = Assert.Single(program.Slots, s => s.Name == "a");
        Assert.True(place.Type.IsPlaceholder);
        Assert.Equal(IecTypeKind.Array, place.Type.Kind);
        Assert.Equal(new[] { "a[1]", "a[2]", "a[3]" }, program.Slots.Where(s => s.StructName == "a").Select(s => s.Name));
        Assert.All(program.Slots.Where(s => s.StructName == "a"), s => Assert.Equal(IecType.Int, s.Type));
    }

    [Fact]
    public void The_bounds_may_start_below_zero_and_may_be_constants()
    {
        PlcProgram program = Compile(
            "PROGRAM P\nVAR CONSTANT\ncN : INT := 2;\nEND_VAR\nVAR\na : ARRAY [-1..1] OF INT;\nb : ARRAY [0..cN] OF BOOL;\nEND_VAR\na[-1] := 7;\na[1] := 8;\nb[2] := TRUE;\nEND_PROGRAM\n");
        Scans(program, 1);
        Assert.Equal(7L, program.Get("a[-1]"));
        Assert.Equal(8L, program.Get("a[1]"));
        Assert.Equal(true, program.Get("b[2]"));
    }

    [Fact]
    public void Start_values_fill_the_array_in_order_and_a_count_in_front_repeats_a_value()
    {
        PlcProgram program = Compile(Program("a : ARRAY [1..3] OF INT := [10, 20, 30]; z : ARRAY [0..4] OF INT := [3(0), 2(9)]; f : ARRAY [1..4] OF INT := [5, 6];", ""));
        Assert.Equal(new object[] { 10L, 20L, 30L }, new[] { program.Get("a[1]"), program.Get("a[2]"), program.Get("a[3]") });
        Assert.Equal(new object[] { 0L, 0L, 0L, 9L, 9L }, new[] { program.Get("z[0]"), program.Get("z[1]"), program.Get("z[2]"), program.Get("z[3]"), program.Get("z[4]") });
        Assert.Equal(new object[] { 5L, 6L, 0L, 0L }, new[] { program.Get("f[1]"), program.Get("f[2]"), program.Get("f[3]"), program.Get("f[4]") });
    }

    [Fact]
    public void More_start_values_than_places_is_an_error_and_a_wrong_value_is_too()
    {
        BindResult many = Bind(Program("a : ARRAY [1..2] OF INT := [1, 2, 3];", "a[1] := 1;"));
        IecDiagnostic message = Assert.Single(many.Diagnostics, d => d.Code == IecCodes.ArrayStartValues);
        Assert.Equal("a", message.Args[0]);
        Assert.Equal(3, message.Args[1]);
        Assert.Equal(2, message.Args[2]);
        Assert.Contains(IecCodes.LiteralOutOfRange, Codes(Program("a : ARRAY [1..2] OF SINT := [1, 300];", "a[1] := 1;")));
        Assert.Contains(IecCodes.NotConstant, Codes(Program("n : INT; a : ARRAY [1..2] OF INT := [1, n];", "a[1] := 1;")));
        Assert.Contains(IecCodes.NotConvertible, Codes(Program("a : ARRAY [1..2] OF INT := [1, TRUE];", "a[1] := 1;")));
    }

    [Fact]
    public void Two_and_three_dimensions_are_laid_out_row_by_row()
    {
        PlcProgram program = Compile(Program(
            "m : ARRAY [1..2, 1..3] OF INT := [1, 2, 3, 4, 5, 6]; c : ARRAY [0..1, 0..1, 0..1] OF INT := [0, 1, 2, 3, 4, 5, 6, 7];",
            "m[2, 1] := m[2, 1] + 100;"));
        Scans(program, 1);
        Assert.Equal(new object[] { 1L, 2L, 3L, 104L, 5L, 6L }, new[] { program.Get("m[1,1]"), program.Get("m[1,2]"), program.Get("m[1,3]"), program.Get("m[2,1]"), program.Get("m[2,2]"), program.Get("m[2,3]") });
        Assert.Equal(6L, program.Get("c[1,1,0]"));
        Assert.Equal(new[] { "m[1,1]", "m[1,2]", "m[1,3]", "m[2,1]", "m[2,2]", "m[2,3]" }, program.Slots.Where(s => s.StructName == "m").Select(s => s.Name));
    }

    [Fact]
    public void An_array_of_other_element_types_starts_with_the_default_of_its_type()
    {
        PlcProgram program = Compile("TYPE Color : (Red := 5, Green); END_TYPE\n" + Program("b : ARRAY [1..2] OF BOOL; r : ARRAY [1..2] OF REAL; t : ARRAY [1..2] OF TIME; e : ARRAY [1..2] OF Color;", "e[2] := Green; r[1] := 1.5; t[2] := T#2s;"));
        Scans(program, 1);
        Assert.Equal(false, program.Get("b[1]"));
        Assert.Equal(1.5, program.Get("r[1]"));
        Assert.Equal(2000L, program.Get("t[2]"));
        Assert.Equal(5L, program.Get("e[1]"));
        Assert.Equal(6L, program.Get("e[2]"));
    }

    // ---- indexing ----

    [Fact]
    public void An_index_that_is_a_variable_is_worked_out_while_the_program_runs()
    {
        PlcProgram program = Compile(Program(
            "a : ARRAY [1..4] OF INT; i : INT; nSum : INT; m : ARRAY [1..2, 1..2] OF INT;",
            "FOR i := 1 TO 4 DO a[i] := i * 10; END_FOR;\nnSum := 0;\nFOR i := 1 TO 4 DO nSum := nSum + a[i]; END_FOR;\ni := 4;\nm[i - 3, 2] := a[i];"));
        Scans(program, 1);
        Assert.Equal(new object[] { 10L, 20L, 30L, 40L }, new[] { program.Get("a[1]"), program.Get("a[2]"), program.Get("a[3]"), program.Get("a[4]") });
        Assert.Equal(100L, program.Get("nSum"));
        Assert.Equal(40L, program.Get("m[1,2]"));
        Assert.Equal(0L, program.Get("m[1,1]"));
    }

    [Fact]
    public void An_index_may_be_an_expression_with_an_element_of_another_array_and_any_whole_type()
    {
        PlcProgram program = Compile(Program(
            "a : ARRAY [0..3] OF INT := [3, 2, 1, 0]; b : ARRAY [0..3] OF INT; u : USINT := 1; w : WORD := 2;",
            "b[a[u]] := 7; b[w] := b[w] + 1; b[a[a[u]]] := 5;"));
        Scans(program, 1);
        Assert.Equal(new object[] { 0L, 5L, 8L, 0L }, new[] { program.Get("b[0]"), program.Get("b[1]"), program.Get("b[2]"), program.Get("b[3]") });
    }

    [Fact]
    public void An_index_outside_the_bounds_stops_the_PLC_with_the_array_the_index_the_program_and_the_line()
    {
        PlcProgram program = Compile(Program("a : ARRAY [1..3] OF INT; b : INT := 9; i : INT := 4;", "a[i] := 1;"));
        ScanResult scan = program.Scan();
        Assert.False(scan.Completed);
        Assert.True(program.IsFaulted);
        IecDiagnostic fault = program.Fault!;
        Assert.Equal(IecCodes.IndexOutOfRange, fault.Code);
        Assert.Equal("a[1..3]", fault.Args[0]);
        Assert.Equal(4L, fault.Args[1]);
        Assert.Equal("P", fault.Args[2]);
        Assert.Equal(5, fault.Args[3]);
        Assert.Equal(9L, program.Get("b"));          // nothing next to the array was written
        Assert.Equal(0L, program.Get("a[3]"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(4)]
    public void Every_index_just_outside_the_bounds_stops_the_PLC_and_the_ends_do_not(long index)
    {
        PlcProgram program = Compile(Program("a : ARRAY [1..3] OF INT; r : INT; i : INT;", "r := a[i];"));
        program.Set("i", index);
        Assert.False(program.Scan().Completed);
        Assert.Equal(IecCodes.IndexOutOfRange, program.Fault!.Code);
        program.Set("i", 1L);
        program.ColdStart();
        program.Set("i", 3L);
        Assert.True(program.Scan().Completed);
    }

    [Fact]
    public void The_dimension_that_is_wrong_is_the_one_that_stops_the_PLC()
    {
        PlcProgram program = Compile(Program("m : ARRAY [1..2, 5..6] OF INT; i : INT := 1; j : INT := 7; r : INT;", "r := m[i, j];"));
        Assert.False(program.Scan().Completed);
        Assert.Equal("m[1..2, 5..6]", program.Fault!.Args[0]);
        Assert.Equal(7L, program.Fault.Args[1]);
    }

    [Fact]
    public void A_fixed_index_outside_the_bounds_is_an_error_when_the_program_is_checked()
    {
        BindResult result = Bind(Program("a : ARRAY [1..3] OF INT; n : INT;", "a[4] := 1;\nn := a[0];"));
        IecDiagnostic[] messages = result.Diagnostics.Where(d => d.Code == IecCodes.IndexOutOfBounds).ToArray();
        Assert.Equal(2, messages.Length);
        Assert.Equal(new object?[] { "a", 4L, 1L, 3L }, messages[0].Args);
        Assert.Equal(5, messages[0].Origin.Line);
    }

    [Fact]
    public void An_index_that_does_not_fit_the_array_is_reported_where_it_is_written()
    {
        Assert.Contains(IecCodes.IndexNotInteger, Codes(Program("a : ARRAY [1..3] OF INT; r : REAL; n : INT;", "n := a[r];")));
        Assert.Contains(IecCodes.IndexNotInteger, Codes(Program("a : ARRAY [1..3] OF INT; b : BOOL; n : INT;", "n := a[b];")));
        Assert.Contains(IecCodes.IndexNotInteger, Codes(Program("a : ARRAY [1..3] OF INT; n : INT;", "n := a[1.5];")));
        Assert.Contains(IecCodes.NotAnArray, Codes(Program("n : INT;", "n := n[1];")));
        Assert.Contains(IecCodes.NotAnArray, Codes(Program("n : INT;", "n[1] := 2;")));
        IecDiagnostic count = Assert.Single(Bind(Program("a : ARRAY [1..3] OF INT; n : INT;", "n := a[1, 2];")).Diagnostics, d => d.Code == IecCodes.IndexCount);
        Assert.Equal(new object?[] { "a", 1, 2 }, count.Args);
        Assert.Contains(IecCodes.IndexCount, Codes(Program("m : ARRAY [1..3, 1..3] OF INT; n : INT;", "n := m[1];")));
        Assert.Contains(IecCodes.UnknownName, Codes(Program("a : ARRAY [1..3] OF INT; n : INT;", "n := b[1];")));
    }

    // ---- declaring ----

    [Fact]
    public void The_bounds_must_be_fixed_whole_numbers_with_the_first_not_above_the_last()
    {
        Assert.Contains(IecCodes.ArrayBounds, Codes(Program("n : INT; a : ARRAY [1..n] OF INT;", "n := 1;")));
        Assert.Contains(IecCodes.ArrayBounds, Codes(Program("a : ARRAY [3..1] OF INT;", "a[1] := 1;")));
        Assert.Contains(IecCodes.ArrayBounds, Codes(Program("a : ARRAY [1.5..3] OF INT;", "a[1] := 1;")));
        Assert.Empty(Bind(Program("a : ARRAY [2..2] OF INT;", "a[2] := 1;")).Diagnostics);
    }

    [Fact]
    public void An_array_that_is_too_large_is_refused_before_anything_is_made_of_it()
    {
        IecDiagnostic message = Assert.Single(Bind(Program("a : ARRAY [0..10000000] OF INT;", "a[0] := 1;")).Diagnostics, d => d.Code == IecCodes.ArrayTooLarge);
        Assert.Equal("a", message.Args[0]);
        Assert.Contains(IecCodes.ArrayTooLarge, Codes(Program("a : ARRAY [-9000000000000000000..9000000000000000000] OF BOOL;", "a[0] := TRUE;")));
        Assert.Contains(IecCodes.ArrayTooLarge, Codes(Program("a : ARRAY [0..999, 0..999, 0..999] OF BOOL;", "a[0,0,0] := TRUE;")));
        Assert.Empty(Bind(Program("a : ARRAY [0..999] OF BOOL;", "a[0] := TRUE;")).Diagnostics);
    }

    [Fact]
    public void An_array_of_arrays_and_an_array_of_function_blocks_are_not_there_yet()
    {
        Assert.Contains(IecCodes.NotPlanned, Codes(Program("a : ARRAY [1..2] OF ARRAY [1..2] OF INT;", "")));
        BindResult blocks = Bind("FUNCTION_BLOCK Counter\nVAR n : INT; END_VAR\nn := n + 1;\nEND_FUNCTION_BLOCK\n" + Program("a : ARRAY [1..2] OF Counter;", ""));
        Assert.Contains(blocks.Diagnostics, d => d.Code == IecCodes.NotYetSupported && d.Args[0]!.ToString() == "ARRAY OF function block");
        Assert.Contains(IecCodes.NotPlanned, Codes(Program("a : ARRAY [1..2] OF STRING;", "")));
        Assert.Contains(IecCodes.UnknownType, Codes(Program("a : ARRAY [1..2] OF Missing;", "")));
    }

    [Fact]
    public void The_elements_of_an_array_are_not_reported_as_unused_variables_but_the_array_is_when_it_is_not_used()
    {
        BindResult used = Bind(Program("a : ARRAY [1..3] OF INT;", "a[1] := 1;"));
        Assert.DoesNotContain(used.Diagnostics, d => d.Code == IecCodes.UnusedVariable);
        BindResult unused = Bind(Program("a : ARRAY [1..3] OF INT; n : INT;", "n := 1;"));
        IecDiagnostic message = Assert.Single(unused.Diagnostics, d => d.Code == IecCodes.UnusedVariable);
        Assert.Equal("a", message.Args[0]);
    }

    [Fact]
    public void An_array_is_no_value_and_a_whole_array_goes_only_into_an_array_of_the_same_type()
    {
        IecDiagnostic noValue = Assert.Single(Bind(Program("a : ARRAY [1..3] OF INT; n : INT;", "n := a;")).Diagnostics, d => d.Code == IecCodes.ArrayIsNoValue);
        Assert.Equal("a", noValue.Args[0]);
        Assert.Equal("a[1]", noValue.Args[1]);
        Assert.Contains(IecCodes.ArrayIsNoValue, Codes(Program("a : ARRAY [1..3] OF INT; b : BOOL;", "IF a THEN b := TRUE; END_IF;")));
        Assert.Contains(IecCodes.ArrayTypeMismatch, Codes(Program("a : ARRAY [1..3] OF INT; b : ARRAY [1..4] OF INT;", "a := b;")));
        Assert.Contains(IecCodes.ArrayTypeMismatch, Codes(Program("a : ARRAY [1..3] OF INT; b : ARRAY [1..3] OF DINT;", "a := b;")));
        Assert.Contains(IecCodes.ArrayTypeMismatch, Codes(Program("a : ARRAY [1..3] OF INT;", "a := 1;")));

        PlcProgram program = Compile(Program("a : ARRAY [1..3] OF INT := [1, 2, 3]; b : ARRAY [1..3] OF INT;", "b := a;\na[1] := 99;"));
        Scans(program, 1);
        Assert.Equal(new object[] { 1L, 2L, 3L }, new[] { program.Get("b[1]"), program.Get("b[2]"), program.Get("b[3]") });
        Assert.Equal(99L, program.Get("a[1]"));
    }

    [Fact]
    public void A_constant_array_cannot_be_written_and_its_fixed_elements_are_constants()
    {
        Assert.Contains(IecCodes.ConstantWritten, Codes("PROGRAM P\nVAR CONSTANT\ncT : ARRAY [1..3] OF INT := [1, 2, 3];\nEND_VAR\ncT[1] := 5;\nEND_PROGRAM\n"));
        PlcProgram program = Compile("PROGRAM P\nVAR CONSTANT\ncT : ARRAY [1..3] OF INT := [1, 2, 3];\nEND_VAR\nVAR\nn : INT; i : INT := 3;\nEND_VAR\nn := cT[2] + cT[i];\nEND_PROGRAM\n");
        Scans(program, 1);
        Assert.Equal(5L, program.Get("n"));
        Assert.Contains(IecCodes.NotConstant, Codes("PROGRAM P\nVAR CONSTANT\ncT : ARRAY [1..3] OF INT;\nEND_VAR\nEND_PROGRAM\n"));
    }

    // ---- structures, aliases and blocks ----

    [Fact]
    public void An_array_of_structures_has_a_place_and_its_fields_for_every_element()
    {
        PlcProgram program = Compile(Points + Program("p : ARRAY [1..2] OF Point; i : INT := 2;", "p[1].x := 4;\np[i].y := p[1].x + 1;"));
        Scans(program, 1);
        Assert.Equal(4L, program.Get("p[1].x"));
        Assert.Equal(3L, program.Get("p[1].y"));        // the start value of the field
        Assert.Equal(0L, program.Get("p[2].x"));
        Assert.Equal(5L, program.Get("p[2].y"));
        Assert.Equal(new[] { "p[1]", "p[1].x", "p[1].y", "p[2]", "p[2].x", "p[2].y" }, program.Slots.Where(s => s.StructName == "p").Select(s => s.Name));
        Assert.True(program.Slots.Single(s => s.Name == "p[1]").Type.IsStruct);
    }

    [Fact]
    public void A_structure_with_a_fixed_index_goes_as_a_whole_but_one_with_a_variable_index_does_not()
    {
        PlcProgram program = Compile(Points + Program("p : ARRAY [1..2] OF Point; q : Point;", "p[1].x := 4;\nq := p[1];\np[2] := q;"));
        Scans(program, 1);
        Assert.Equal(4L, program.Get("q.x"));
        Assert.Equal(4L, program.Get("p[2].x"));
        Assert.Contains(IecCodes.NotPlanned, Codes(Points + Program("p : ARRAY [1..2] OF Point; q : Point; i : INT;", "q := p[i];")));
        Assert.Contains(IecCodes.StructIsNoValue, Codes(Points + Program("p : ARRAY [1..2] OF Point; n : INT;", "n := p[1];")));
        Assert.Contains(IecCodes.UnknownName, Codes(Points + Program("p : ARRAY [1..2] OF Point; n : INT;", "n := p[1].z;")));
    }

    [Fact]
    public void An_array_in_a_structure_and_a_structure_with_a_start_value_for_it()
    {
        PlcProgram program = Compile(
            "TYPE T : STRUCT n : INT; v : ARRAY [1..3] OF INT := [4, 5, 6]; END_STRUCT END_TYPE\n" + Program("s : T; t : T; i : INT := 2;", "s.v[i] := 9;\nt := s;\ns.n := s.v[1];"));
        Scans(program, 1);
        Assert.Equal(new object[] { 4L, 9L, 6L }, new[] { program.Get("s.v[1]"), program.Get("s.v[2]"), program.Get("s.v[3]") });
        Assert.Equal(9L, program.Get("t.v[2]"));
        Assert.Equal(4L, program.Get("s.n"));
        Assert.Equal(new[] { "s.n", "s.v", "s.v[1]", "s.v[2]", "s.v[3]" }, program.Slots.Where(s => s.StructName == "s").Select(s => s.Name));
    }

    [Fact]
    public void An_alias_of_an_array_type_gives_its_start_values_to_every_variable()
    {
        PlcProgram program = Compile("TYPE Row : ARRAY [1..3] OF INT := [7, 8, 9]; END_TYPE\n" + Program("a : Row; b : Row;", "b[2] := 1;"));
        Scans(program, 1);
        Assert.Equal(new object[] { 7L, 8L, 9L }, new[] { program.Get("a[1]"), program.Get("a[2]"), program.Get("a[3]") });
        Assert.Equal(1L, program.Get("b[2]"));
        Assert.Equal(7L, program.Get("b[1]"));
        PlcProgram speeds = Compile("TYPE Speed : INT := 100; END_TYPE\n" + Program("s : ARRAY [1..2] OF Speed;", ""));
        Assert.Equal(100L, speeds.Get("s[2]"));
    }

    [Fact]
    public void Two_instances_of_a_function_block_each_have_an_array_of_their_own_that_the_block_indexes_with_a_variable()
    {
        PlcProgram program = Compile(
            "FUNCTION_BLOCK History\nVAR_INPUT bIn : BOOL; END_VAR\nVAR_OUTPUT aLast : ARRAY [0..3] OF BOOL; END_VAR\nVAR i : INT; END_VAR\n"
            + "FOR i := 3 TO 1 BY -1 DO aLast[i] := aLast[i - 1]; END_FOR;\naLast[0] := bIn;\nEND_FUNCTION_BLOCK\n"
            + Program("h1 : History; h2 : History; b : BOOL;", "h1(bIn := TRUE);\nh2(bIn := FALSE);\nh1(bIn := FALSE);\nb := h1.aLast[1];"));
        Scans(program, 1);
        Assert.Equal(true, program.Get("b"));
        Assert.Equal(true, program.Get("h1.aLast[1]"));
        Assert.Equal(false, program.Get("h1.aLast[0]"));
        Assert.Equal(false, program.Get("h2.aLast[1]"));
        Scans(program, 1);          // the history moves on with every call: two calls per scan
        Assert.Equal(true, program.Get("h1.aLast[1]"));
        Assert.Equal(false, program.Get("h1.aLast[2]"));
        Assert.Equal(true, program.Get("h1.aLast[3]"));
    }

    [Fact]
    public void An_array_inside_a_block_that_is_private_to_the_block_cannot_be_used_from_outside()
    {
        BindResult result = Bind(
            "FUNCTION_BLOCK Counter\nVAR a : ARRAY [1..2] OF INT; END_VAR\na[1] := a[1] + 1;\nEND_FUNCTION_BLOCK\n" + Program("c : Counter; n : INT;", "c();\nn := c.a[1];"));
        Assert.Contains(result.Diagnostics, d => d.Code == IecCodes.BlockMemberPrivate);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == IecCodes.UnusedVariable);
    }

    [Fact]
    public void An_output_array_of_an_instance_is_read_only_from_outside()
    {
        Assert.Contains(IecCodes.BlockOutputWritten, Codes(
            "FUNCTION_BLOCK B\nVAR_OUTPUT a : ARRAY [1..2] OF INT; END_VAR\na[1] := 1;\nEND_FUNCTION_BLOCK\n" + Program("c : B;", "c();\nc.a[1] := 5;")));
    }

    [Fact]
    public void A_function_with_an_array_starts_every_call_from_the_start_values_and_indexes_on_its_own_values()
    {
        PlcProgram program = Compile(
            "FUNCTION Sum3 : INT\nVAR_INPUT n : INT; END_VAR\nVAR a : ARRAY [1..3] OF INT := [1, 2, 3]; i : INT; END_VAR\n"
            + "FOR i := 1 TO 3 DO a[i] := a[i] + n; END_FOR;\nSum3 := a[1] + a[2] + a[3];\nEND_FUNCTION\n"
            + Program("r1 : INT; r2 : INT; a : ARRAY [1..3] OF INT;", "r1 := Sum3(1);\nr2 := Sum3(1);\na[Sum3(0) - 5] := 4;"));
        Scans(program, 2);
        Assert.Equal(9L, program.Get("r1"));
        Assert.Equal(9L, program.Get("r2"));
        Assert.Equal(4L, program.Get("a[1]"));
    }

    [Fact]
    public void An_element_can_receive_the_output_of_a_call_and_go_in_and_out_of_a_block()
    {
        PlcProgram program = Compile(
            "FUNCTION_BLOCK Twice\nVAR_INPUT n : INT; END_VAR\nVAR_OUTPUT r : INT; END_VAR\nVAR_IN_OUT io : INT; END_VAR\nr := n * 2;\nio := io + 1;\nEND_FUNCTION_BLOCK\n"
            + Program("t : Twice; a : ARRAY [1..3] OF INT := [10, 20, 30]; b : ARRAY [1..3] OF INT; i : INT := 2;", "t(n := a[i], r => b[i], io := a[3]);"));
        Scans(program, 1);
        Assert.Equal(40L, program.Get("b[2]"));
        Assert.Equal(31L, program.Get("a[3]"));
    }

    [Fact]
    public void An_array_in_a_global_list_in_the_text_can_be_indexed_from_a_program_and_from_a_block()
    {
        PlcProgram program = Compile(
            "VAR_GLOBAL\ngTable : ARRAY [0..2] OF INT := [5, 6, 7];\nEND_VAR\n"
            + "FUNCTION_BLOCK Reader\nVAR_INPUT i : INT; END_VAR\nVAR_OUTPUT v : INT; END_VAR\nv := gTable[i];\nEND_FUNCTION_BLOCK\n"
            + Program("r : Reader; n : INT;", "r(i := 2);\nn := r.v + gTable[0];\ngTable[1] := n;"));
        Scans(program, 1);
        Assert.Equal(12L, program.Get("n"));
        Assert.Equal(12L, program.Get("gTable[1]"));
    }

    [Fact]
    public void The_array_of_the_exp_example_runs_in_a_block_that_remembers_the_last_boxes()
    {
        PlcProgram program = Compile(
            Program("aLast : ARRAY [0..3] OF BOOL; i : INT; bHigh : BOOL;", "FOR i := 3 TO 1 BY -1 DO\n  aLast[i] := aLast[i - 1];\nEND_FOR;\naLast[0] := bHigh;"));
        program.Set("bHigh", true);
        Scans(program, 1);
        program.Set("bHigh", false);
        Scans(program, 2);
        Assert.Equal(new object[] { false, false, true, false }, new[] { program.Get("aLast[0]"), program.Get("aLast[1]"), program.Get("aLast[2]"), program.Get("aLast[3]") });
    }

    [Fact]
    public void An_index_outside_the_bounds_inside_a_block_stops_the_PLC_and_names_the_block()
    {
        PlcProgram program = Compile(
            "FUNCTION_BLOCK Table\nVAR_INPUT i : INT; END_VAR\nVAR_OUTPUT v : INT; END_VAR\nVAR t : ARRAY [0..2] OF INT := [4, 5, 6]; END_VAR\nv := t[i];\nEND_FUNCTION_BLOCK\n"
            + Program("a : Table; b : Table;", "a(i := 1);\nb(i := 3);"));
        Assert.False(program.Scan().Completed);
        IecDiagnostic fault = program.Fault!;
        Assert.Equal(IecCodes.IndexOutOfRange, fault.Code);
        Assert.Equal("t[0..2]", fault.Args[0]);
        Assert.Equal(3L, fault.Args[1]);
        Assert.Equal("Table", fault.Args[2]);
        Assert.Equal(5, fault.Args[3]);
        Assert.Equal(5L, program.Get("a.v"));          // what the first instance did before the second stopped the scan stays
    }

    [Fact]
    public void An_array_in_an_instance_in_an_instance_is_indexed_on_the_frame_of_that_instance()
    {
        PlcProgram program = Compile(
            "FUNCTION_BLOCK Inner\nVAR_INPUT i : INT; END_VAR\nVAR_OUTPUT v : INT; END_VAR\nVAR t : ARRAY [1..3] OF INT := [10, 20, 30]; END_VAR\nv := t[i];\nt[i] := t[i] + 1;\nEND_FUNCTION_BLOCK\n"
            + "FUNCTION_BLOCK Outer\nVAR_INPUT i : INT; END_VAR\nVAR_OUTPUT v : INT; END_VAR\nVAR x : Inner; y : Inner; END_VAR\nx(i := i);\ny(i := 3);\nv := x.v + y.v;\nEND_FUNCTION_BLOCK\n"
            + Program("o1 : Outer; o2 : Outer;", "o1(i := 1);\no2(i := 2);\no1(i := 1);"));
        Scans(program, 1);
        Assert.Equal(42L, program.Get("o1.v"));          // 11 + 31: the second call of o1 sees what its first call did to its own arrays
        Assert.Equal(50L, program.Get("o2.v"));
        Assert.Equal(12L, program.Get("o1.x.t[1]"));
        Assert.Equal(32L, program.Get("o1.y.t[3]"));
        Assert.Equal(21L, program.Get("o2.x.t[2]"));
        Assert.Equal(10L, program.Get("o2.x.t[1]"));
    }

    [Fact]
    public void A_VAR_TEMP_array_goes_back_to_its_start_values_every_scan()
    {
        PlcProgram program = Compile("PROGRAM P\nVAR_TEMP\nt : ARRAY [0..1] OF INT := [5, 6];\nEND_VAR\nVAR\nn : INT;\nEND_VAR\nn := t[0] + t[1];\nt[0] := 100;\nEND_PROGRAM\n");
        Scans(program, 2);
        Assert.Equal(11L, program.Get("n"));
    }

    [Fact]
    public void An_enumeration_is_no_index_and_a_bit_row_is()
    {
        string color = "TYPE Color : (Red, Green); END_TYPE\n";
        Assert.Contains(IecCodes.IndexNotInteger, Codes(color + Program("a : ARRAY [0..1] OF INT; c : Color; n : INT;", "n := a[c];")));
        PlcProgram program = Compile(Program("a : ARRAY [0..3] OF INT := [1, 2, 3, 4]; b : BYTE := 3; n : INT;", "n := a[b];"));
        Scans(program, 1);
        Assert.Equal(4L, program.Get("n"));
    }

    // ---- the I/O and the process image ----

    [Fact]
    public void An_array_does_not_disturb_the_variables_of_the_scene_or_the_values_the_window_reads()
    {
        PlcProgram program = Compile(
            Program("a : ARRAY [1..2] OF INT;", "a[1] := IO.nPos;\nIO.oLamp := IO.iStart;"), Io);
        var image = new FixedImage(program);
        image.Bools["IO.iStart"] = true;
        image.Numbers["IO.nPos"] = 42;
        Assert.True(program.Scan(image).Completed);
        Assert.Equal(true, image.OutBools["IO.oLamp"]);
        Assert.Equal(42L, program.Get("a[1]"));
        Assert.Equal(program.Slots.Count, program.Values.Count);
    }

    [Fact]
    public void A_value_can_be_written_into_an_element_from_outside_but_not_into_the_array_itself()
    {
        PlcProgram program = Compile(Program("a : ARRAY [1..2] OF INT;", "a[2] := a[2];"));
        int element = program.Slots.Single(s => s.Name == "a[2]").Index;
        int place = program.Slots.Single(s => s.Name == "a").Index;
        Assert.True(program.CanWrite(element));
        Assert.True(program.Write(element, 5L));
        Assert.False(program.CanWrite(place));
        Scans(program, 1);
        Assert.Equal(5L, program.Get("a[2]"));
    }

    private sealed class FixedImage : IPlcProcessImage
    {
        private readonly PlcProgram _program;

        public FixedImage(PlcProgram program)
        {
            _program = program;
        }

        public Dictionary<string, bool> Bools { get; } = new();

        public Dictionary<string, long> Numbers { get; } = new();

        public Dictionary<string, bool> OutBools { get; } = new();

        public void ReadInputs(PlcValues values)
        {
            foreach (VariableSlot slot in _program.Slots.Where(s => s.IsExternal))
            {
                if (Bools.TryGetValue(slot.FullName, out bool b))
                {
                    values.SetBool(slot.Index, b);
                }

                if (Numbers.TryGetValue(slot.FullName, out long n))
                {
                    values.SetInteger(slot.Index, n);
                }
            }
        }

        public void WriteOutputs(PlcValues values)
        {
            foreach (VariableSlot slot in _program.Slots.Where(s => s.IsExternal && s.Type.Kind == IecTypeKind.Bool))
            {
                OutBools[slot.FullName] = values.GetBool(slot.Index);
            }
        }
    }
}
