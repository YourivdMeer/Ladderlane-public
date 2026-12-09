using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 76: a program that uses its own function blocks, run scan by scan.</summary>
public class FunctionBlockRunTests
{
    private const string Counter =
        "FUNCTION_BLOCK Counter\n"
        + "VAR_INPUT nStep : INT := 1; END_VAR\n"
        + "VAR_OUTPUT nValue : INT; END_VAR\n"
        + "VAR nTotal : INT; END_VAR\n"
        + "nTotal := nTotal + nStep;\n"
        + "nValue := nTotal;\n"
        + "END_FUNCTION_BLOCK\n";

    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool),
        new("IO", "iStop", IecType.Bool),
        new("IO", "oLamp", IecType.Bool),
    };

    private static PlcProgram Compile(string source, params ExternalSymbol[] externals)
    {
        StParseResult<StUnit> parsed = StParser.ParseUnit(source);
        Assert.Empty(parsed.Diagnostics);
        BindResult result = IecBinder.Bind(parsed.Value, externals);
        Assert.False(result.HasErrors, string.Join("; ", result.Diagnostics.Select(m => m.Code + " " + m.Text)));
        return PlcProgram.From(result);
    }

    private static PlcProgram Scans(PlcProgram program, int count)
    {
        for (int i = 0; i < count; i++)
        {
            ScanResult scan = program.Scan();
            Assert.True(scan.Completed, scan.Error?.Text);
        }

        return program;
    }

    // ---- instances ----

    [Fact]
    public void Two_instances_of_a_block_each_keep_their_own_values_between_scans()
    {
        PlcProgram program = Compile(
            Counter
            + "PROGRAM P\nVAR a : Counter; b : Counter; nA : INT; nB : INT; END_VAR\n"
            + "a(nStep := 2);\na(nStep := 2);\nb();\nnA := a.nValue;\nnB := b.nValue;\nEND_PROGRAM");
        Scans(program, 1);
        Assert.Equal(4L, program.Get("nA"));
        Assert.Equal(1L, program.Get("nB"));            // an input that is not given keeps its start value
        Scans(program, 1);
        Assert.Equal(8L, program.Get("nA"));
        Assert.Equal(2L, program.Get("nB"));
    }

    [Fact]
    public void An_instance_starts_with_the_start_values_of_its_block_and_goes_back_to_them_on_a_cold_start()
    {
        PlcProgram program = Compile(Counter + "PROGRAM P\nVAR a : Counter; END_VAR\na();\nEND_PROGRAM");
        Assert.Equal(1L, program.Get("a.nStep"));
        Scans(program, 3);
        Assert.Equal(3L, program.Get("a.nValue"));
        program.ColdStart();
        Assert.Equal(0L, program.Get("a.nValue"));
        Assert.Equal(1L, program.Get("a.nStep"));
        Scans(program, 1);
        Assert.Equal(1L, program.Get("a.nValue"));
    }

    [Fact]
    public void An_output_is_read_after_the_call_and_with_the_arrow_in_the_call()
    {
        PlcProgram program = Compile(
            Counter + "PROGRAM P\nVAR a : Counter; nA : INT; nB : INT; END_VAR\na(nStep := 3, nValue => nA);\nnB := a.nValue + 100;\nEND_PROGRAM");
        Scans(program, 2);
        Assert.Equal(6L, program.Get("nA"));
        Assert.Equal(106L, program.Get("nB"));
    }

    [Fact]
    public void The_input_of_an_instance_can_be_written_outside_the_call()
    {
        PlcProgram program = Compile(Counter + "PROGRAM P\nVAR a : Counter; END_VAR\na.nStep := 5;\na();\nEND_PROGRAM");
        Scans(program, 2);
        Assert.Equal(10L, program.Get("a.nValue"));
    }

    [Fact]
    public void A_value_that_is_wider_than_the_output_goes_into_it_the_way_an_assignment_does()
    {
        PlcProgram program = Compile(
            Counter + "PROGRAM P\nVAR a : Counter; nBig : DINT; END_VAR\na(nStep := 2, nValue => nBig);\nEND_PROGRAM");
        Scans(program, 3);
        Assert.Equal(6L, program.Get("nBig"));
    }

    [Fact]
    public void A_block_may_come_after_the_program_that_uses_it_and_its_name_does_not_depend_on_case()
    {
        PlcProgram program = Compile("PROGRAM P\nVAR a : COUNTER; END_VAR\nA(NSTEP := 4);\nEND_PROGRAM\n" + Counter);
        Scans(program, 2);
        Assert.Equal(8L, program.Get("a.nValue"));
    }

    // ---- VAR_IN_OUT, VAR_TEMP, RETURN ----

    [Fact]
    public void VAR_IN_OUT_changes_the_variable_of_the_caller()
    {
        PlcProgram program = Compile(
            "FUNCTION_BLOCK Inc\nVAR_IN_OUT n : INT; END_VAR\nVAR_INPUT nBy : INT := 1; END_VAR\nn := n + nBy;\nEND_FUNCTION_BLOCK\n"
            + "PROGRAM P\nVAR i : Inc; nVar : INT := 5; nOther : INT := 50; END_VAR\ni(n := nVar, nBy := 10);\ni(n := nOther);\nEND_PROGRAM");
        Scans(program, 1);
        Assert.Equal(15L, program.Get("nVar"));
        Assert.Equal(60L, program.Get("nOther"));            // the input nBy of the instance keeps the 10 of the call before
        Scans(program, 1);
        Assert.Equal(25L, program.Get("nVar"));
    }

    [Fact]
    public void VAR_IN_OUT_can_be_passed_on_from_one_block_to_the_next()
    {
        PlcProgram program = Compile(
            "FUNCTION_BLOCK Inc\nVAR_IN_OUT n : INT; END_VAR\nn := n + 1;\nEND_FUNCTION_BLOCK\n"
            + "FUNCTION_BLOCK Twice\nVAR_IN_OUT m : INT; END_VAR\nVAR i : Inc; END_VAR\ni(n := m);\ni(n := m);\nEND_FUNCTION_BLOCK\n"
            + "PROGRAM P\nVAR t : Twice; nVar : INT; END_VAR\nt(m := nVar);\nEND_PROGRAM");
        Scans(program, 3);
        Assert.Equal(6L, program.Get("nVar"));
    }

    [Fact]
    public void VAR_TEMP_of_a_block_starts_again_with_every_call_and_VAR_does_not()
    {
        PlcProgram program = Compile(
            "FUNCTION_BLOCK Temp\nVAR_OUTPUT nTemp : INT; nKeep : INT; END_VAR\nVAR_TEMP t : INT := 10; END_VAR\nVAR k : INT; END_VAR\n"
            + "t := t + 1;\nk := k + 1;\nnTemp := t;\nnKeep := k;\nEND_FUNCTION_BLOCK\n"
            + "PROGRAM P\nVAR x : Temp; END_VAR\nx();\nEND_PROGRAM");
        Scans(program, 3);
        Assert.Equal(11L, program.Get("x.nTemp"));
        Assert.Equal(3L, program.Get("x.nKeep"));
    }

    [Fact]
    public void VAR_TEMP_of_a_program_starts_again_with_every_scan()
    {
        PlcProgram program = Compile(
            "PROGRAM P\nVAR_TEMP t : INT := 10; END_VAR\nVAR nSeen : INT; nKeep : INT; END_VAR\nt := t + 1;\nnSeen := t;\nnKeep := nKeep + 1;\nEND_PROGRAM");
        Scans(program, 4);
        Assert.Equal(11L, program.Get("nSeen"));
        Assert.Equal(4L, program.Get("nKeep"));
    }

    [Fact]
    public void RETURN_leaves_the_block_only_and_the_program_goes_on()
    {
        PlcProgram program = Compile(
            "FUNCTION_BLOCK Early\nVAR_INPUT bStop : BOOL; END_VAR\nVAR_OUTPUT nPassed : INT; END_VAR\n"
            + "nPassed := 1;\nIF bStop THEN RETURN; END_IF;\nnPassed := 2;\nEND_FUNCTION_BLOCK\n"
            + "PROGRAM P\nVAR e : Early; nAfter : INT; END_VAR\ne(bStop := TRUE);\nnAfter := nAfter + 1;\nEND_PROGRAM");
        Scans(program, 2);
        Assert.Equal(1L, program.Get("e.nPassed"));
        Assert.Equal(2L, program.Get("nAfter"));
    }

    // ---- nesting, loops, globals ----

    [Fact]
    public void A_block_in_a_block_works_and_every_outer_instance_has_its_own_inner_one()
    {
        PlcProgram program = Compile(
            Counter
            + "FUNCTION_BLOCK Pair\nVAR_INPUT nStep : INT := 1; END_VAR\nVAR_OUTPUT nFirst : INT; nSecond : INT; END_VAR\nVAR c1 : Counter; c2 : Counter; END_VAR\n"
            + "c1(nStep := nStep);\nc2(nStep := nStep * 10);\nnFirst := c1.nValue;\nnSecond := c2.nValue;\nEND_FUNCTION_BLOCK\n"
            + "PROGRAM P\nVAR p1 : Pair; p2 : Pair; END_VAR\np1(nStep := 1);\np2(nStep := 2);\nEND_PROGRAM");
        Scans(program, 3);
        Assert.Equal(3L, program.Get("p1.nFirst"));
        Assert.Equal(30L, program.Get("p1.nSecond"));
        Assert.Equal(6L, program.Get("p2.nFirst"));
        Assert.Equal(60L, program.Get("p2.nSecond"));
        Assert.Equal(3L, program.Get("p1.c1.nTotal"));      // the inside of a nested instance has a name too
        Assert.Equal(60L, program.Get("p2.c2.nTotal"));
    }

    [Fact]
    public void Two_instances_of_a_block_with_a_loop_do_not_disturb_each_other()
    {
        PlcProgram program = Compile(
            "FUNCTION_BLOCK Summer\nVAR_INPUT nTo : INT; END_VAR\nVAR_OUTPUT nSum : INT; END_VAR\nVAR i : INT; END_VAR\n"
            + "nSum := 0;\nFOR i := 1 TO nTo DO nSum := nSum + i; END_FOR;\nEND_FUNCTION_BLOCK\n"
            + "PROGRAM P\nVAR s1 : Summer; s2 : Summer; END_VAR\ns1(nTo := 4);\ns2(nTo := 10);\nEND_PROGRAM");
        Scans(program, 2);
        Assert.Equal(10L, program.Get("s1.nSum"));
        Assert.Equal(55L, program.Get("s2.nSum"));
        Assert.Equal(5L, program.Get("s1.i"));
        Assert.Equal(11L, program.Get("s2.i"));
    }

    [Fact]
    public void A_block_reads_and_writes_the_variables_of_the_scene_by_their_own_place()
    {
        PlcProgram program = Compile(
            "FUNCTION_BLOCK Echo\nVAR_OUTPUT bSeen : BOOL; END_VAR\nVAR nLocal : INT; END_VAR\nnLocal := nLocal + 1;\nbSeen := IO.iStart AND NOT iStop;\nIO.oLamp := bSeen;\nEND_FUNCTION_BLOCK\n"
            + "PROGRAM P\nVAR e1 : Echo; e2 : Echo; END_VAR\ne1();\ne2();\nEND_PROGRAM",
            Io);
        program.Set("IO.iStart", true);
        Scans(program, 1);
        Assert.Equal(true, program.Get("e1.bSeen"));
        Assert.Equal(true, program.Get("IO.oLamp"));
        Assert.Equal(1L, program.Get("e2.nLocal"));
        program.Set("IO.iStop", true);
        Scans(program, 1);
        Assert.Equal(false, program.Get("e2.bSeen"));
        Assert.Equal(2L, program.Get("e1.nLocal"));
    }

    // ---- faults ----

    [Fact]
    public void A_division_by_zero_inside_a_block_names_the_block_and_its_line()
    {
        PlcProgram program = Compile(
            "FUNCTION_BLOCK Divide\nVAR_INPUT nBy : INT; END_VAR\nVAR_OUTPUT nOut : INT; END_VAR\nnOut := 10 / nBy;\nEND_FUNCTION_BLOCK\n"
            + "PROGRAM P\nVAR d : Divide; END_VAR\nd(nBy := 0);\nEND_PROGRAM");
        ScanResult scan = program.Scan();
        Assert.False(scan.Completed);
        Assert.Equal(IecCodes.DivisionByZero, scan.Error!.Code);
        Assert.Equal("Divide", scan.Error.Args[0]);
        Assert.Equal(4, scan.Error.Args[1]);
        Assert.True(program.IsFaulted);
    }

    [Fact]
    public void A_loop_that_does_not_end_inside_a_block_is_stopped_by_the_watchdog_and_names_the_block()
    {
        PlcProgram program = Compile(
            "FUNCTION_BLOCK Stuck\nVAR n : INT; END_VAR\nWHILE TRUE DO n := n + 1; END_WHILE;\nEND_FUNCTION_BLOCK\n"
            + "PROGRAM P\nVAR s : Stuck; END_VAR\ns();\nEND_PROGRAM");
        ScanResult scan = program.Scan();
        Assert.False(scan.Completed);
        Assert.Contains(scan.Error!.Code, new[] { IecCodes.StepBudgetExceeded, IecCodes.TimeBudgetExceeded });
        Assert.Equal("Stuck", scan.Error.Args[1]);
    }

    // ---- writing a variable from outside (the live values) ----

    [Fact]
    public void A_value_written_from_outside_into_the_inside_of_an_instance_applies_at_the_next_scan()
    {
        PlcProgram program = Compile(Counter + "PROGRAM P\nVAR a : Counter; END_VAR\na();\nEND_PROGRAM");
        Scans(program, 1);
        int slot = program.Slots.First(s => s.FullName == "a.nTotal").Index;
        Assert.True(program.CanWrite(slot));
        Assert.True(program.Write(slot, 100));
        Scans(program, 1);
        Assert.Equal(101L, program.Get("a.nValue"));
    }

    [Fact]
    public void The_place_of_an_instance_itself_holds_no_value_and_cannot_be_written()
    {
        PlcProgram program = Compile(Counter + "PROGRAM P\nVAR a : Counter; END_VAR\na();\nEND_PROGRAM");
        VariableSlot instance = program.Slots.First(s => s.FullName == "a");
        Assert.Equal(IecTypeKind.FunctionBlock, instance.Type.Kind);
        Assert.False(program.CanWrite(instance.Index));
    }
}
