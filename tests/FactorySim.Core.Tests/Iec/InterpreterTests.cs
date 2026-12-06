using System.Diagnostics;
using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 57: running a bound program as a scan, with the arithmetic of a PLC, a clock in ticks and a watchdog.</summary>
public class InterpreterTests
{
    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool),
        new("IO", "iStop", IecType.Bool),
        new("IO", "iAtPusher", IecType.Bool),
        new("IO", "iHighBox", IecType.Bool),
        new("IO", "iPusherBack", IecType.Bool),
        new("IO", "iPusherFront", IecType.Bool),
        new("IO", "oConveyor", IecType.Bool),
        new("IO", "oPusher", IecType.Bool),
        new("IO", "oEmitter", IecType.Bool),
        new("IO", "oRunLamp", IecType.Bool),
    };

    private static PlcProgram Compile(string declarations, string body, PlcLimits? limits = null, params ExternalSymbol[] externals)
    {
        StParseResult<IReadOnlyList<VariableBlock>> d = StParser.ParseDeclarations(declarations, "PLC_PRG");
        StParseResult<IReadOnlyList<Statement>> b = StParser.ParseBody(body, "PLC_PRG");
        Assert.Empty(d.Diagnostics);
        Assert.Empty(b.Diagnostics);
        BindResult result = IecBinder.BindPou("PLC_PRG", d.Value, b.Value, externals);
        Assert.False(result.HasErrors, string.Join("; ", result.Diagnostics.Select(m => m.Code + " " + m.Text)));
        return PlcProgram.From(result, limits);
    }

    private static object? Run(string declarations, string body, string variable)
    {
        PlcProgram program = Compile(declarations, body);
        ScanResult scan = program.Scan();
        Assert.True(scan.Completed, scan.Error?.Text);
        return program.Get(variable);
    }

    // ---- arithmetic ----

    [Theory]
    [InlineData("SINT", "127", "x + 1", -128L)]
    [InlineData("SINT", "-128", "x - 1", 127L)]
    [InlineData("INT", "32767", "x + 1", -32768L)]
    [InlineData("USINT", "0", "x - 1", 255L)]
    [InlineData("UINT", "65535", "x + 1", 0L)]
    [InlineData("UDINT", "0", "x - 1", 4294967295L)]
    [InlineData("DINT", "2147483647", "x + 1", -2147483648L)]
    [InlineData("BYTE", "16#FF", "x + 1", 0L)]
    [InlineData("INT", "300", "x * 300", 24464L)]
    public void Whole_numbers_wrap_around_in_their_own_width(string type, string start, string expression, long expected)
    {
        Assert.Equal(expected, Run($"VAR x : {type} := {start}; y : {type}; END_VAR", $"y := {expression}; ", "y"));
    }

    [Theory]
    [InlineData("7 MOD 3", 1L)]
    [InlineData("-7 MOD 3", -1L)]
    [InlineData("7 MOD -3", 1L)]
    [InlineData("-7 MOD -3", -1L)]
    [InlineData("-7 / 2", -3L)]
    [InlineData("7 / -2", -3L)]
    [InlineData("2 + 3 * 4", 14L)]
    public void Division_and_mod_round_toward_zero_and_mod_takes_the_sign_of_the_left_side(string expression, long expected)
    {
        Assert.Equal(expected, Run("VAR n : DINT; a : DINT := 0; END_VAR", $"n := {expression} + a;", "n"));
    }

    [Fact]
    public void Values_that_are_not_constant_are_calculated_while_running()
    {
        PlcProgram program = Compile("VAR a : INT := -7; b : INT := 3; m : INT; q : INT; END_VAR", "m := a MOD b; q := a / b;");
        program.Scan();
        Assert.Equal(-1L, program.Get("m"));
        Assert.Equal(-2L, program.Get("q"));
    }

    [Fact]
    public void Reals_and_lreals_calculate_in_their_own_precision()
    {
        PlcProgram program = Compile("VAR r : REAL := 1.1; l : LREAL := 1.1; a : REAL; b : LREAL; c : REAL; END_VAR", "a := r * 3; b := l * 3; c := SQRT(16.0) + ABS(-2.5) + r - r;");
        program.Scan();
        Assert.Equal((double)(1.1f * 3f), (double)program.Get("a")!, 6);
        Assert.Equal(1.1 * 3, (double)program.Get("b")!, 12);
        Assert.Equal(6.5, (double)program.Get("c")!, 5);
    }

    [Fact]
    public void A_real_goes_into_a_whole_number_by_cutting_off_the_fraction()
    {
        PlcProgram program = Compile("VAR r : REAL := -2.7; n : INT; m : INT; d : DINT; END_VAR", "n := REAL_TO_INT(r); m := REAL_TO_INT(2.9 + r + 2.7); d := TRUNC(r);");
        program.Scan();
        Assert.Equal(-2L, program.Get("n"));
        Assert.Equal(2L, program.Get("m"));
        Assert.Equal(-2L, program.Get("d"));
    }

    [Fact]
    public void Time_is_whole_milliseconds()
    {
        PlcProgram program = Compile(
            "VAR t : TIME := T#1s500ms; u : TIME; n : DINT; b : BOOL; END_VAR",
            "u := t * 2; u := u - T#500ms; n := TIME_TO_DINT(u); b := u > t;");
        program.Scan();
        Assert.Equal(2500L, program.Get("n"));
        Assert.Equal(true, program.Get("b"));
    }

    [Fact]
    public void Bit_rows_take_and_or_xor_not_shifts_and_rotates()
    {
        PlcProgram program = Compile(
            "VAR w : WORD := 16#00F0; x : WORD := 16#8001; a, b, c, d, e, f, g : WORD; END_VAR",
            "a := w AND 16#0FF0; b := w OR 16#000F; c := w XOR 16#FFFF; d := NOT w; e := SHL(w, 4); f := ROL(x, 1); g := ROR(x, 1);");
        program.Scan();
        Assert.Equal(0x00F0L, program.Get("a"));
        Assert.Equal(0x00FFL, program.Get("b"));
        Assert.Equal(0xFF0FL, program.Get("c"));
        Assert.Equal(0xFF0FL, program.Get("d"));
        Assert.Equal(0x0F00L, program.Get("e"));
        Assert.Equal(0x0003L, program.Get("f"));
        Assert.Equal(0xC000L, program.Get("g"));
    }

    [Fact]
    public void The_standard_functions_give_their_values()
    {
        PlcProgram program = Compile(
            "VAR a : INT := -5; b : INT := 9; mn, mx, lim, sel, mux, ab : INT; flag : BOOL := TRUE; END_VAR",
            "mn := MIN(a, b, 3); mx := MAX(a, b, 3); lim := LIMIT(0, a, 100); sel := SEL(flag, 1, 2); mux := MUX(2, 10, 20, 30, 40); ab := ABS(a);");
        program.Scan();
        Assert.Equal(-5L, program.Get("mn"));
        Assert.Equal(9L, program.Get("mx"));
        Assert.Equal(0L, program.Get("lim"));
        Assert.Equal(2L, program.Get("sel"));
        Assert.Equal(30L, program.Get("mux"));
        Assert.Equal(5L, program.Get("ab"));
    }

    // ---- statements ----

    [Fact]
    public void A_for_loop_with_a_negative_step_counts_down()
    {
        Assert.Equal(10L + 8 + 6 + 4 + 2, Run("VAR i, sum : INT; END_VAR", "FOR i := 10 TO 1 BY -2 DO sum := sum + i; END_FOR;", "sum"));
    }

    [Fact]
    public void A_for_loop_up_to_the_largest_value_of_its_type_still_ends()
    {
        PlcProgram program = Compile("VAR i : INT; n : DINT; END_VAR", "FOR i := 32760 TO 32767 DO n := n + 1; END_FOR;");
        Assert.True(program.Scan().Completed);
        Assert.Equal(8L, program.Get("n"));
    }

    [Fact]
    public void Exit_leaves_only_the_innermost_loop()
    {
        PlcProgram program = Compile(
            "VAR i, j, outer, inner : INT; END_VAR",
            "FOR i := 1 TO 3 DO outer := outer + 1; FOR j := 1 TO 10 DO IF j = 3 THEN EXIT; END_IF; inner := inner + 1; END_FOR; END_FOR;");
        program.Scan();
        Assert.Equal(3L, program.Get("outer"));
        Assert.Equal(6L, program.Get("inner"));
    }

    [Fact]
    public void Case_takes_lists_ranges_and_else()
    {
        string declarations = "VAR n : INT; r : INT; END_VAR";
        string body = "CASE n OF 1, 2: r := 10; 5..8: r := 20; ELSE r := 30; END_CASE;";
        foreach ((long n, long expected) in new[] { (1L, 10L), (2L, 10L), (3L, 30L), (5L, 20L), (8L, 20L), (9L, 30L), (-1L, 30L) })
        {
            PlcProgram program = Compile(declarations, body);
            program.Set("n", n);
            program.Scan();
            Assert.Equal(expected, program.Get("r"));
        }
    }

    [Fact]
    public void Repeat_runs_at_least_once_and_while_checks_first()
    {
        PlcProgram program = Compile("VAR a, b : INT; END_VAR", "REPEAT a := a + 1; UNTIL TRUE END_REPEAT; WHILE FALSE DO b := 1; END_WHILE;");
        program.Scan();
        Assert.Equal(1L, program.Get("a"));
        Assert.Equal(0L, program.Get("b"));
    }

    [Fact]
    public void Return_ends_the_scan_at_once()
    {
        PlcProgram program = Compile("VAR a, b : INT; END_VAR", "a := 1; IF a = 1 THEN RETURN; END_IF; b := 1;");
        Assert.True(program.Scan().Completed);
        Assert.Equal(0L, program.Get("b"));
    }

    [Fact]
    public void Variables_keep_their_value_from_scan_to_scan()
    {
        PlcProgram program = Compile("VAR n : INT; END_VAR", "n := n + 1;");
        for (int i = 0; i < 5; i++)
        {
            program.Scan();
        }

        Assert.Equal(5L, program.Get("n"));
        Assert.Equal(5, program.Scans);
    }

    // ---- errors and the watchdog ----

    [Theory]
    [InlineData("VAR a, b : INT; END_VAR", "b := 1 / a;")]
    [InlineData("VAR a, b : INT; END_VAR", "b := 1 MOD a;")]
    [InlineData("VAR a, b : REAL; END_VAR", "b := 1.0 / a;")]
    public void A_division_by_zero_stops_the_PLC_with_the_program_and_the_line(string declarations, string body)
    {
        PlcProgram program = Compile(declarations, "a := a;\n" + body);
        ScanResult scan = program.Scan();
        Assert.False(scan.Completed);
        Assert.Equal(IecCodes.DivisionByZero, scan.Error!.Code);
        Assert.Equal(2, scan.Error.Origin.Line);
        Assert.Equal(new object?[] { "PLC_PRG", 2 }, scan.Error.Args);
        Assert.True(program.IsFaulted);
        Assert.Contains("PLC_PRG", scan.Error.Text);
    }

    [Fact]
    public void A_stopped_PLC_does_nothing_until_a_cold_start()
    {
        PlcProgram program = Compile("VAR a, n : INT; END_VAR", "n := n + 1; n := n / a;");
        program.Scan();
        long scansAfterFault = program.Scans;
        ScanResult again = program.Scan();
        Assert.False(again.Completed);
        Assert.Equal(scansAfterFault, program.Scans);
        Assert.Equal(1L, program.Get("n"));
        program.ColdStart();
        Assert.False(program.IsFaulted);
        Assert.Equal(0L, program.Get("n"));
    }

    [Fact]
    public void A_loop_that_does_not_end_stops_on_the_budget_of_steps_with_the_line_of_the_loop()
    {
        PlcProgram program = Compile("VAR n : DINT; END_VAR", "n := 1;\nWHILE TRUE DO\n  n := n + 1;\nEND_WHILE;", new PlcLimits(MaxSteps: 10_000, MaxMilliseconds: 10_000));
        ScanResult scan = program.Scan();
        Assert.False(scan.Completed);
        Assert.Equal(IecCodes.StepBudgetExceeded, scan.Error!.Code);
        Assert.Equal(2, scan.Error.Origin.Line);
        Assert.Equal(new object?[] { 10_000L, "PLC_PRG", 2 }, scan.Error.Args);
    }

    [Fact]
    public void A_loop_that_does_not_end_also_stops_on_the_budget_of_time()
    {
        PlcProgram program = Compile("VAR n : DINT; END_VAR", "REPEAT n := n + 1; UNTIL FALSE END_REPEAT;", new PlcLimits(MaxSteps: long.MaxValue, MaxMilliseconds: 20));
        var watch = Stopwatch.StartNew();
        ScanResult scan = program.Scan();
        watch.Stop();
        Assert.Equal(IecCodes.TimeBudgetExceeded, scan.Error!.Code);
        Assert.True(watch.ElapsedMilliseconds < 2000, "took " + watch.ElapsedMilliseconds + " ms");
    }

    [Fact]
    public void The_default_budget_is_a_million_steps_and_50_ms()
    {
        Assert.Equal(1_000_000, PlcLimits.Default.MaxSteps);
        Assert.Equal(50, PlcLimits.Default.MaxMilliseconds);
    }

    // ---- the clock ----

    [Fact]
    public void The_clock_counts_ticks_and_three_seconds_is_exactly_360_ticks()
    {
        var clock = new PlcClock();
        clock.Advance(359);
        Assert.Equal(2991, clock.Milliseconds);
        clock.Advance();
        Assert.Equal(3000, clock.Milliseconds);
        clock.Advance(120_000_000);
        Assert.Equal(1_000_003_000L, clock.Milliseconds);
        clock.Reset();
        Assert.Equal(0, clock.Ticks);
    }

    [Fact]
    public void Each_scan_moves_the_clock_on_and_a_cold_start_resets_it()
    {
        PlcProgram program = Compile("VAR n : INT; END_VAR", "n := n + 1;");
        for (int i = 0; i < 360; i++)
        {
            program.Scan();
        }

        Assert.Equal(3000, program.Clock.Milliseconds);
        program.Scan(ticks: 4);
        Assert.Equal(364, program.Clock.Ticks);
        program.ColdStart();
        Assert.Equal(0, program.Clock.Ticks);
        Assert.Equal(0L, program.Get("n"));
    }

    [Fact]
    public void A_cold_start_puts_every_variable_back_to_its_start_value()
    {
        PlcProgram program = Compile("VAR n : INT := 7; r : REAL := 1.5; t : TIME := T#2s; b : BOOL := TRUE; END_VAR", "n := 1; r := 2.5; t := T#1s; b := FALSE;");
        program.Scan();
        program.ColdStart();
        Assert.Equal(7L, program.Get("n"));
        Assert.Equal(1.5, program.Get("r"));
        Assert.Equal(2000L, program.Get("t"));
        Assert.Equal(true, program.Get("b"));
    }

    // ---- the process image ----

    private sealed class TestImage : IPlcProcessImage
    {
        public Dictionary<int, bool> Inputs { get; } = new();

        public Dictionary<int, bool> Outputs { get; } = new();

        public void ReadInputs(PlcValues values)
        {
            foreach ((int slot, bool value) in Inputs)
            {
                values.SetBool(slot, value);
            }
        }

        public void WriteOutputs(PlcValues values)
        {
            foreach (int slot in Outputs.Keys.ToList())
            {
                Outputs[slot] = values.GetBool(slot);
            }
        }
    }

    [Fact]
    public void A_scan_reads_the_inputs_before_and_writes_the_outputs_after()
    {
        PlcProgram program = Compile("VAR bRun : BOOL; END_VAR", "IF IO.iStart THEN bRun := TRUE; END_IF; IF IO.iStop THEN bRun := FALSE; END_IF; IO.oConveyor := bRun;", null, Io);
        int start = program.Slots.First(s => s.FullName == "IO.iStart").Index;
        int stop = program.Slots.First(s => s.FullName == "IO.iStop").Index;
        int conveyor = program.Slots.First(s => s.FullName == "IO.oConveyor").Index;
        var image = new TestImage();
        image.Outputs[conveyor] = false;

        image.Inputs[start] = true;
        program.Scan(image);
        Assert.True(image.Outputs[conveyor]);

        image.Inputs[start] = false;
        program.Scan(image);
        Assert.True(image.Outputs[conveyor]);

        image.Inputs[stop] = true;
        program.Scan(image);
        Assert.False(image.Outputs[conveyor]);
    }

    [Fact]
    public void A_program_with_an_error_in_the_messages_cannot_be_made_to_run()
    {
        BindResult result = IecBinder.BindPou("PLC_PRG", StParser.ParseDeclarations("VAR n : INT; END_VAR").Value, StParser.ParseBody("n := unknown;").Value);
        Assert.Throws<InvalidOperationException>(() => PlcProgram.From(result));
    }

    // ---- speed ----

    private const string SorterDeclarations =
        "VAR bRun : BOOL; nState : INT; nSorted : DINT; nBoxes : DINT; bLastEye : BOOL; END_VAR";

    private const string SorterBody = @"
IF IO.iStart THEN bRun := TRUE; END_IF;
IF IO.iStop THEN bRun := FALSE; nState := 0; END_IF;
IO.oEmitter := bRun;
IO.oRunLamp := bRun;
CASE nState OF
  0: IF bRun THEN nState := 1; END_IF;
  1: IF IO.iAtPusher AND NOT bLastEye THEN nBoxes := nBoxes + 1; END_IF;
     IF IO.iAtPusher THEN
       IF IO.iHighBox THEN nState := 2; ELSE nState := 4; END_IF;
     END_IF;
  2: IF IO.iPusherBack THEN nState := 3; END_IF;
  3: IF IO.iPusherFront THEN nSorted := nSorted + 1; nState := 4; END_IF;
  4: nState := 1;
END_CASE;
bLastEye := IO.iAtPusher;
IO.oConveyor := bRun AND (nState = 1 OR nState = 4);
IO.oPusher := nState = 2 OR nState = 3;
";

    [Fact]
    public void Ten_thousand_scans_of_a_sorting_program_take_less_than_two_seconds()
    {
        PlcProgram program = Compile(SorterDeclarations, SorterBody, null, Io);
        var image = new TestImage();
        image.Inputs[program.Slots.First(s => s.FullName == "IO.iStart").Index] = true;
        image.Inputs[program.Slots.First(s => s.FullName == "IO.iAtPusher").Index] = true;
        image.Inputs[program.Slots.First(s => s.FullName == "IO.iHighBox").Index] = true;
        image.Inputs[program.Slots.First(s => s.FullName == "IO.iPusherBack").Index] = true;
        image.Inputs[program.Slots.First(s => s.FullName == "IO.iPusherFront").Index] = true;
        image.Outputs[program.Slots.First(s => s.FullName == "IO.oConveyor").Index] = false;

        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 10_000; i++)
        {
            Assert.True(program.Scan(image).Completed);
        }

        watch.Stop();
        Console.WriteLine("10000 scans took " + watch.ElapsedMilliseconds + " ms");
        Assert.True(watch.ElapsedMilliseconds < 2000, "took " + watch.ElapsedMilliseconds + " ms");
        Assert.True((long)program.Get("nSorted")! > 100);
    }
}
